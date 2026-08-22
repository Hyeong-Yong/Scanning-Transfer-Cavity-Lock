/*
 * stcl.c
 *
 * STCL core algorithm. See stcl.h for an overview.
 */
#include "stcl.h"

#ifdef _USE_HW_STCL
#include "cli.h"
#include "dac.h"
#include "dac8562.h"
#include "compensation.h"

// ---------------------------------------------------------------------------
// Tunables (spec section 3.2)
//
// Real-time budget: stclOnScanComplete() runs entirely inside the ADC/DMA ISR
// (ADC_IRQn), once per 10 ms scan (see adc.c). stclFindPeaks()/stclFitPeak()'s
// worst case is a few thousand bounded int/float ops -- comfortably under
// budget today, but re-check against the 10 ms window if STCL_STRIDE or
// STCL_ROI_HALF_WIDTH are ever tightened enough to change that.
// ---------------------------------------------------------------------------
#define STCL_STRIDE               8      // about 0.96 us at 120 ns/sample
#define STCL_ROI_HALF_WIDTH       833    // about 99.96 us at 120 ns/sample
#define STCL_FIT_HALF_WIDTH       4      // 9-point fit, k = -4..+4
#define STCL_ANTI_WINDUP_LIMIT    5000.0f
#define STCL_OUTPUT_LIMIT_MV      10000.0f
#define STCL_DEFAULT_OFFSET_MV    0.0f
#define STCL_PEAKS_PER_HALF       3
#define STCL_RATIO_SANITY_LIMIT   10.0f   // reject near-zero-denominator ratio spikes

static uint16_t g_threshold = 500;          // noise-floor threshold (LSB)
static uint8_t  g_dac_mode  = STCL_DAC_MODE_EXTERNAL_8562;
static volatile bool g_bump_lock_enable = false;

static stcl_pi_gains_t  g_gains = { .cavity_kp = 1.0f, .cavity_ki = 0.01f,
                                     .laser_kp = 1.0f,  .laser_ki = 0.01f };
static stcl_reference_t g_reference = { .cavity_ref = 0.0f, .laser_ref = 0.0f };

static float g_cavity_integral = 0.0f;
static float g_laser_integral  = 0.0f;

static stcl_scan_result_t g_last_result = {0};
static bool               g_result_ready = false;
static uint32_t           g_scan_seq = 0;

#ifdef _USE_HW_CLI
static void cliStcl(cli_args_t *args);
#endif

static inline float stclClampF(float x, float lo, float hi)
{
  if (x < lo) return lo;
  if (x > hi) return hi;
  return x;
}

// ---------------------------------------------------------------------------
// 3.2 Fast peak search: stride scan for the threshold crossing, then a full-
// resolution scan of a +-ROI window around it to pin down the true local max.
// Returns the number of peaks found (0..STCL_PEAKS_PER_HALF) in time order.
// ---------------------------------------------------------------------------
static int stclFindPeaks(const uint16_t *buf, int start, int end, int *idx_out)
{
  int found = 0;
  int cursor = start;

  while (cursor < end && found < STCL_PEAKS_PER_HALF)
  {
    while (cursor < end && buf[cursor] < g_threshold)
    {
      cursor += STCL_STRIDE;
    }
    if (cursor >= end)
    {
      break;
    }

    int roi_lo = cursor - STCL_ROI_HALF_WIDTH;
    int roi_hi = cursor + STCL_ROI_HALF_WIDTH;
    if (roi_lo < start) roi_lo = start;
    if (roi_hi > end)   roi_hi = end;

    int      max_idx = roi_lo;
    uint16_t max_val = buf[roi_lo];
    for (int i = roi_lo; i < roi_hi; i++)
    {
      if (buf[i] > max_val)
      {
        max_val = buf[i];
        max_idx = i;
      }
    }

    idx_out[found++] = max_idx;
    cursor = roi_hi;
  }

  return found;
}

// ---------------------------------------------------------------------------
// 3.3 Sub-sample peak vertex via linearized inverse-Lorentzian quadratic fit.
// [lo, hi) bounds the fit window to the caller's up- or down-scan half, so it
// never pulls samples from the other scan direction across the midpoint.
// ---------------------------------------------------------------------------
static float stclFitPeak(const uint16_t *buf, int lo, int hi, int idx)
{
  if (idx < lo + STCL_FIT_HALF_WIDTH)
  {
    idx = lo + STCL_FIT_HALF_WIDTH;
  }
  if (idx > hi - 1 - STCL_FIT_HALF_WIDTH)
  {
    idx = hi - 1 - STCL_FIT_HALF_WIDTH;
  }

  float sum_z = 0.0f, sum_kz = 0.0f, sum_k2z = 0.0f;
  for (int k = -STCL_FIT_HALF_WIDTH; k <= STCL_FIT_HALF_WIDTH; k++)
  {
    float y = (float)buf[idx + k];
    if (y < 1.0f)
    {
      y = 1.0f;   // guard against div-by-zero on the inverse transform
    }
    float z = 1.0f / y;

    sum_z   += z;
    sum_kz  += (float)k * z;
    sum_k2z += (float)(k * k) * z;
  }

  float c1 = sum_kz / 60.0f;
  float c2 = (9.0f * sum_k2z - 60.0f * sum_z) / 2772.0f;

  float delta = 0.0f;
  if (c2 != 0.0f)
  {
    delta = -c1 / (2.0f * c2);
    delta = stclClampF(delta, -(float)STCL_FIT_HALF_WIDTH, (float)STCL_FIT_HALF_WIDTH);
  }

  return (float)idx + delta;
}

// ---------------------------------------------------------------------------
// DAC output dispatch (item 4: UART-selectable internal DAC vs external DAC8562)
// ---------------------------------------------------------------------------
static void stclDacWrite(uint8_t ch, int32_t millivolt)
{
  if (g_dac_mode == STCL_DAC_MODE_INTERNAL)
  {
    if (ch == STCL_CH_CAVITY) dacWriteVoltage_A(millivolt);
    else                      dacWriteVoltage_B(millivolt);
  }
  else
  {
    if (ch == STCL_CH_CAVITY) dac8562_writeVoltage_A(millivolt);
    else                      dac8562_writeVoltage_B(millivolt);
  }
}

// ---------------------------------------------------------------------------
// 3.4 Ratio / drift compensation + position-form PI feedback with anti-windup.
// ---------------------------------------------------------------------------
void stclOnScanComplete(const uint16_t *buf, uint32_t len)
{
  uint32_t half = len / 2;

  int up_idx[STCL_PEAKS_PER_HALF];
  int dn_idx[STCL_PEAKS_PER_HALF];
  int n_up = stclFindPeaks(buf, 0, (int)half, up_idx);
  int n_dn = stclFindPeaks(buf, (int)half, (int)len, dn_idx);

  stcl_scan_result_t r = {0};
  r.scan_seq = ++g_scan_seq;

  bool have_up = (n_up == STCL_PEAKS_PER_HALF);
  bool have_dn = (n_dn == STCL_PEAKS_PER_HALF);

  if (have_up)
  {
    // fit window bounded to [0, half) so it can never pull samples from the
    // down-scan half across the midpoint
    r.t_m1_up = stclFitPeak(buf, 0, (int)half, up_idx[0]);
    r.t_s_up  = stclFitPeak(buf, 0, (int)half, up_idx[1]);
    r.t_m2_up = stclFitPeak(buf, 0, (int)half, up_idx[2]);
    r.peaks_valid |= 0x07;

    if (r.t_m2_up != r.t_m1_up)
    {
      r.r_up = stclClampF((r.t_s_up - r.t_m1_up) / (r.t_m2_up - r.t_m1_up),
                           -STCL_RATIO_SANITY_LIMIT, STCL_RATIO_SANITY_LIMIT);
    }
  }

  if (have_dn)
  {
    // down-scan retraces the same resonances in reverse spatial order: M2, S, M1;
    // fit window bounded to [half, len) for the same reason as the up-scan above
    r.t_m2_dn = stclFitPeak(buf, (int)half, (int)len, dn_idx[0]);
    r.t_s_dn  = stclFitPeak(buf, (int)half, (int)len, dn_idx[1]);
    r.t_m1_dn = stclFitPeak(buf, (int)half, (int)len, dn_idx[2]);
    r.peaks_valid |= 0x38;

    if (r.t_m1_dn != r.t_m2_dn)
    {
      r.r_dn = stclClampF((r.t_s_dn - r.t_m2_dn) / (r.t_m1_dn - r.t_m2_dn),
                           -STCL_RATIO_SANITY_LIMIT, STCL_RATIO_SANITY_LIMIT);
    }
  }

  bool have_any = have_up || have_dn;

  if (have_up && have_dn)
  {
    r.r_final = (r.r_up + r.r_dn) * 0.5f;
  }
  else if (have_up)
  {
    r.r_final = r.r_up;
  }
  else if (have_dn)
  {
    r.r_final = r.r_dn;
  }

  // Cavity absolute-position reference signal: average of the up- and down-scan
  // M1 crossings when both are available (spec doesn't define this for a
  // triangle-wave scan; using the same up/down averaging spirit as R_final).
  float cavity_pos = g_reference.cavity_ref;
  if (have_up && have_dn)      cavity_pos = (r.t_m1_up + r.t_m1_dn) * 0.5f;
  else if (have_up)            cavity_pos = r.t_m1_up;
  else if (have_dn)            cavity_pos = r.t_m1_dn;

  // Sample the lock flag once: it can be toggled asynchronously by the EXTI ISR
  // (physical switch), and reading it twice could see two different values.
  bool lock_enable = g_bump_lock_enable;
  r.lock_enable = lock_enable ? 1 : 0;

  if (!lock_enable)
  {
    g_cavity_integral = 0.0f;
    g_laser_integral  = 0.0f;
    r.cavity_out_mv = STCL_DEFAULT_OFFSET_MV;
    r.laser_out_mv  = STCL_DEFAULT_OFFSET_MV;

    stclDacWrite(STCL_CH_CAVITY, (int32_t)r.cavity_out_mv);
    stclDacWrite(STCL_CH_LASER,  (int32_t)r.laser_out_mv);
  }
  else if (have_any)
  {
    float cavity_error = g_reference.cavity_ref - cavity_pos;
    g_cavity_integral = stclClampF(g_cavity_integral + cavity_error,
                                    -STCL_ANTI_WINDUP_LIMIT, STCL_ANTI_WINDUP_LIMIT);
    float cavity_ctrl = g_gains.cavity_kp * cavity_error + g_gains.cavity_ki * g_cavity_integral;
    r.cavity_out_mv = stclClampF(STCL_DEFAULT_OFFSET_MV + cavity_ctrl,
                                  -STCL_OUTPUT_LIMIT_MV, STCL_OUTPUT_LIMIT_MV);

    float laser_target = g_reference.laser_ref;
    if (compIsEnabled())
    {
      // Environmental (T/P/RH) drift of air's refractive index dispersion
      // shifts where R_final needs to sit for a physically fixed lock point;
      // see compensation.h for the model and its caveats.
      laser_target += compGetReferenceCorrection();
    }
    float laser_error = laser_target - r.r_final;
    g_laser_integral = stclClampF(g_laser_integral + laser_error,
                                   -STCL_ANTI_WINDUP_LIMIT, STCL_ANTI_WINDUP_LIMIT);
    float laser_ctrl = g_gains.laser_kp * laser_error + g_gains.laser_ki * g_laser_integral;
    r.laser_out_mv = stclClampF(STCL_DEFAULT_OFFSET_MV + laser_ctrl,
                                 -STCL_OUTPUT_LIMIT_MV, STCL_OUTPUT_LIMIT_MV);

    stclDacWrite(STCL_CH_CAVITY, (int32_t)r.cavity_out_mv);
    stclDacWrite(STCL_CH_LASER,  (int32_t)r.laser_out_mv);
  }
  else
  {
    // No peaks found this scan (e.g. cavity not yet tracking) -- hold last output,
    // don't touch the integral so a transient dropout doesn't reset the loop.
    r.cavity_out_mv = g_last_result.cavity_out_mv;
    r.laser_out_mv  = g_last_result.laser_out_mv;
  }

  g_last_result  = r;
  g_result_ready = true;
}

// ---------------------------------------------------------------------------
// Lock switch (PE4 / EXTI4): toggles g_bump_lock_enable, mirroring the Arduino
// reference's falling-edge "bump" toggle behaviour.
// ---------------------------------------------------------------------------
void HAL_GPIO_EXTI_Callback(uint16_t gpio_pin)
{
  if (gpio_pin == Lock_Switch_Pin)
  {
    g_bump_lock_enable = !g_bump_lock_enable;
  }
}

// ---------------------------------------------------------------------------
// Public API
// ---------------------------------------------------------------------------
bool stclInit(void)
{
  compInit();

#ifdef _USE_HW_CLI
  cliAdd("stcl", cliStcl);
#endif
  return true;
}

void stclStart(void)
{
  // Acquisition itself is fully hardware/interrupt driven (TIM2 -> ADC1 -> DMA1
  // circular over a ping-pong buffer -> HAL_ADC_ConvHalfCpltCallback()/
  // HAL_ADC_ConvCpltCallback() -> stclOnScanComplete()); nothing to poll here.
}

void stclSetLockEnable(bool enable)
{
  g_bump_lock_enable = enable;
}

bool stclGetLockEnable(void)
{
  return g_bump_lock_enable;
}

void stclSetPiGains(const stcl_pi_gains_t *gains)
{
  // Multi-word write vs. the single-word ADC-ISR reads in stclOnScanComplete():
  // guard against the ISR observing a torn (half-old, half-new) struct.
  __disable_irq();
  g_gains = *gains;
  __enable_irq();
}

void stclGetPiGains(stcl_pi_gains_t *gains)
{
  *gains = g_gains;
}

void stclSetReference(const stcl_reference_t *ref)
{
  // Same rationale as stclSetPiGains(): keep the ISR's read atomic.
  __disable_irq();
  g_reference = *ref;
  __enable_irq();
}

void stclGetReference(stcl_reference_t *ref)
{
  *ref = g_reference;
}

void stclSetDacMode(uint8_t mode)
{
  g_dac_mode = mode;
}

uint8_t stclGetDacMode(void)
{
  return g_dac_mode;
}

void stclSetThreshold(uint16_t threshold)
{
  g_threshold = threshold;
}

uint16_t stclGetThreshold(void)
{
  return g_threshold;
}

bool stclGetLastResult(stcl_scan_result_t *out)
{
  if (!g_result_ready)
  {
    return false;
  }

  __disable_irq();
  *out = g_last_result;
  __enable_irq();

  return true;
}

#ifdef _USE_HW_CLI
void cliStcl(cli_args_t *args)
{
  bool ret = true;

  if (args->argc == 1 && args->isStr(0, "status") == true)
  {
    stcl_scan_result_t r;
    bool has_result = stclGetLastResult(&r);

    cliPrintf("lock    : %s\n", g_bump_lock_enable ? "ON" : "OFF");
    cliPrintf("dacmode : %s\n", g_dac_mode == STCL_DAC_MODE_INTERNAL ? "internal" : "external");
    cliPrintf("gains   : cavity(Kp=%.4f Ki=%.4f) laser(Kp=%.4f Ki=%.4f)\n",
               g_gains.cavity_kp, g_gains.cavity_ki, g_gains.laser_kp, g_gains.laser_ki);
    cliPrintf("ref     : cavity=%.4f laser=%.4f\n", g_reference.cavity_ref, g_reference.laser_ref);
    if (has_result)
    {
      cliPrintf("scan #%u : R_up=%.4f R_dn=%.4f R_final=%.4f cavity_out=%.1fmV laser_out=%.1fmV peaks=0x%02X\n",
                 (unsigned)r.scan_seq, r.r_up, r.r_dn, r.r_final, r.cavity_out_mv, r.laser_out_mv, r.peaks_valid);
    }
    else
    {
      cliPrintf("scan    : no data yet\n");
    }
  }
  else if (args->argc == 2 && args->isStr(0, "lock") == true)
  {
    if (args->isStr(1, "on") == true)       stclSetLockEnable(true);
    else if (args->isStr(1, "off") == true) stclSetLockEnable(false);
    else ret = false;
  }
  else if (args->argc == 2 && args->isStr(0, "dacmode") == true)
  {
    if (args->isStr(1, "internal") == true)      stclSetDacMode(STCL_DAC_MODE_INTERNAL);
    else if (args->isStr(1, "external") == true) stclSetDacMode(STCL_DAC_MODE_EXTERNAL_8562);
    else ret = false;
  }
  else if (args->argc == 1 && args->isStr(0, "gains") == true)
  {
    cliPrintf("gains : cavity(Kp=%.4f Ki=%.4f) laser(Kp=%.4f Ki=%.4f)\n",
               g_gains.cavity_kp, g_gains.cavity_ki, g_gains.laser_kp, g_gains.laser_ki);
  }
  else if (args->argc == 5 && args->isStr(0, "gains") == true)
  {
    stcl_pi_gains_t gains;
    gains.cavity_kp = args->getFloat(1);
    gains.cavity_ki = args->getFloat(2);
    gains.laser_kp  = args->getFloat(3);
    gains.laser_ki  = args->getFloat(4);
    stclSetPiGains(&gains);
    cliPrintf("gains set : cavity(Kp=%.4f Ki=%.4f) laser(Kp=%.4f Ki=%.4f)\n",
               gains.cavity_kp, gains.cavity_ki, gains.laser_kp, gains.laser_ki);
  }
  else if (args->argc == 1 && args->isStr(0, "ref") == true)
  {
    cliPrintf("ref : cavity=%.4f laser=%.4f\n", g_reference.cavity_ref, g_reference.laser_ref);
  }
  else if (args->argc == 3 && args->isStr(0, "ref") == true)
  {
    stcl_reference_t ref;
    ref.cavity_ref = args->getFloat(1);
    ref.laser_ref  = args->getFloat(2);
    stclSetReference(&ref);
    cliPrintf("ref set : cavity=%.4f laser=%.4f\n", ref.cavity_ref, ref.laser_ref);
  }
  else if (args->argc == 1 && args->isStr(0, "threshold") == true)
  {
    cliPrintf("threshold : %u\n", g_threshold);
  }
  else if (args->argc == 2 && args->isStr(0, "threshold") == true)
  {
    uint16_t threshold = (uint16_t)args->getData(1);
    stclSetThreshold(threshold);
    cliPrintf("threshold set : %u\n", threshold);
  }
  else
  {
    ret = false;
  }

  if (ret == false)
  {
    cliPrintf("stcl status\n");
    cliPrintf("stcl lock on|off\n");
    cliPrintf("stcl dacmode internal|external\n");
    cliPrintf("stcl gains                                     - show PI gains\n");
    cliPrintf("stcl gains <cavity_kp> <cavity_ki> <laser_kp> <laser_ki> - set PI gains\n");
    cliPrintf("stcl ref                                        - show references\n");
    cliPrintf("stcl ref <cavity_ref> <laser_ref>               - set references\n");
    cliPrintf("stcl threshold                                  - show peak threshold\n");
    cliPrintf("stcl threshold <value>                          - set peak threshold\n");
  }
}
#endif

#endif
