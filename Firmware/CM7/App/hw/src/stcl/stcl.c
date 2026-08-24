/*
 * stcl.c
 *
 * STCL core algorithm. See stcl.h for an overview.
 */
#include "stcl.h"

#ifdef _USE_HW_STCL
#include "cli.h"
#include "adc.h"
#include "dac.h"
#include "dac8562.h"
#include "compensation.h"
#include "stcl_settings_storage.h"
#include <math.h>

// ---------------------------------------------------------------------------
// Tunables (spec section 3.2)
//
// Real-time budget: stclProcessScan() runs from adcTask() in the main loop once
// per 10 ms scan (see adc.c). It must finish before DMA switches back to the
// completed ping-pong buffer. Re-check the deadline after lowering stride or
// increasing the ROI width.
// ---------------------------------------------------------------------------
#define STCL_DEFAULT_STRIDE               8U     // about 0.96 us at 120 ns/sample
#define STCL_DEFAULT_ROI_HALF_WIDTH       833U   // about 99.96 us at 120 ns/sample
#define STCL_DEFAULT_FIT_HALF_WIDTH       4U     // 9-point fit, k = -4..+4
#define STCL_DEFAULT_THRESHOLD_12BIT      500U
#define STCL_DEFAULT_THRESHOLD_16BIT      (STCL_DEFAULT_THRESHOLD_12BIT << 4U)
/* Peak-edge threshold, mirroring the 160/40 high/low pair of the Arduino
 * reference instrument: the high threshold arms a candidate, the low one
 * bounds it and yields the per-peak sample count the PC displays. */
#define STCL_DEFAULT_THRESHOLD_LOW_12BIT  200U
#define STCL_DEFAULT_THRESHOLD_LOW_16BIT  (STCL_DEFAULT_THRESHOLD_LOW_12BIT << 4U)
#define STCL_REFERENCE_CAPTURE_SAMPLES    10U
#define STCL_MAX_FIT_HALF_WIDTH           32U
#define STCL_MAX_GAIN_MAGNITUDE           1000000.0f
#define STCL_ANTI_WINDUP_LIMIT    5000.0f
#define STCL_OUTPUT_LIMIT_MV      10000.0f
#define STCL_DEFAULT_OFFSET_MV    0.0f
#define STCL_PEAKS_PER_HALF       3
#define STCL_RATIO_SANITY_LIMIT   10.0f   // reject near-zero-denominator ratio spikes

static uint32_t g_stride = STCL_DEFAULT_STRIDE;
static uint32_t g_roi_half_width = STCL_DEFAULT_ROI_HALF_WIDTH;
static uint32_t g_fit_half_width = STCL_DEFAULT_FIT_HALF_WIDTH;
/* The two values represent the same input-voltage threshold in each ADC code
 * space. Setting either value updates the other one automatically. */
static uint16_t g_threshold_12bit = STCL_DEFAULT_THRESHOLD_12BIT;
static uint16_t g_threshold_16bit = STCL_DEFAULT_THRESHOLD_16BIT;
static uint16_t g_threshold_low_12bit = STCL_DEFAULT_THRESHOLD_LOW_12BIT;
static uint16_t g_threshold_low_16bit = STCL_DEFAULT_THRESHOLD_LOW_16BIT;
static uint8_t  g_adc_resolution_bits = 12U;
static uint32_t g_scan_sample_count = HW_STCL_SCAN_BUF_SIZE_12BIT;
static uint8_t  g_dac_mode  = STCL_DAC_MODE_EXTERNAL_8562;
static volatile bool g_bump_lock_enable = false;
static volatile bool g_reference_valid = false;  // read by the EXTI lock-switch ISR
static bool g_settings_dirty = false;
static bool g_settings_save_pending = false;
static bool g_settings_loaded_from_flash = false;
static bool g_last_save_ok = false;

static stcl_pi_gains_t  g_gains = { .cavity_kp = 1.0f, .cavity_ki = 0.01f,
                                     .laser_kp = 1.0f,  .laser_ki = 0.01f,
                                     .laser_kd = 0.0f };
static stcl_reference_t g_reference = { .cavity_ref = 0.0f, .laser_ref = 0.0f };

static float g_cavity_integral = 0.0f;
static float g_laser_integral  = 0.0f;
/* Previous laser error for the derivative term. Invalidated whenever the loop
 * stops or the setpoint moves, so re-engaging lock cannot kick the actuator
 * with a stale difference. */
static float g_prev_laser_error = 0.0f;
static bool  g_prev_laser_error_valid = false;

/* Waveform display envelope. stclProcessScan() and stclNetTask() both run in
 * main-loop context, so plain (non-volatile) state is safe here. */
static uint16_t g_wave_buf[HW_STCL_WAVEFORM_MAX_BINS];
static uint16_t g_wave_bins_cfg = HW_STCL_WAVEFORM_DEFAULT_BINS;
static uint16_t g_wave_interval_cfg = HW_STCL_WAVEFORM_DEFAULT_INTERVAL;
static uint16_t g_wave_bin_count = 0U;
static uint32_t g_wave_scan_seq = 0U;
static uint32_t g_wave_samples_per_bin = 0U;
static uint32_t g_wave_scan_samples = 0U;
static uint8_t  g_wave_resolution_bits = 12U;
static bool     g_wave_ready = false;
static bool     g_wave_stream_enabled = false;
static bool     g_wave_once_request = false;
static uint32_t g_wave_scan_counter = 0U;

static stcl_scan_result_t g_last_result = {0};
static bool               g_result_ready = false;
static uint32_t           g_scan_seq = 0;

typedef struct
{
  volatile bool active;  // read by the EXTI lock-switch ISR
  uint16_t samples_collected;
  uint16_t samples_averaged;
  float cavity_sum;
  float laser_sum;
  uint32_t completion_seq;
} stcl_reference_capture_t;

static stcl_reference_capture_t g_reference_capture = {0};

static uint32_t stclScaleSampleCount(uint32_t value, uint32_t old_count,
                                     uint32_t new_count);
static uint16_t stclThreshold12To16(uint16_t threshold_12bit);
static uint16_t stclThreshold16To12(uint16_t threshold_16bit);

#ifdef _USE_HW_CLI
static void cliStcl(cli_args_t *args);
#endif

static inline float stclClampF(float x, float lo, float hi)
{
  if (x < lo) return lo;
  if (x > hi) return hi;
  return x;
}

static bool stclGainsAreValid(const stcl_pi_gains_t *gains)
{
  if (gains == NULL)
  {
    return false;
  }

  return isfinite(gains->cavity_kp) && isfinite(gains->cavity_ki) &&
         isfinite(gains->laser_kp) && isfinite(gains->laser_ki) &&
         isfinite(gains->laser_kd) &&
         fabsf(gains->cavity_kp) <= STCL_MAX_GAIN_MAGNITUDE &&
         fabsf(gains->cavity_ki) <= STCL_MAX_GAIN_MAGNITUDE &&
         fabsf(gains->laser_kp) <= STCL_MAX_GAIN_MAGNITUDE &&
         fabsf(gains->laser_ki) <= STCL_MAX_GAIN_MAGNITUDE &&
         fabsf(gains->laser_kd) <= STCL_MAX_GAIN_MAGNITUDE;
}

static bool stclReferenceIsValidForCount(const stcl_reference_t *ref,
                                         uint32_t scan_sample_count)
{
  const float half = (float)(scan_sample_count / 2U);

  return ref != NULL && isfinite(ref->cavity_ref) && isfinite(ref->laser_ref) &&
         ref->cavity_ref >= 0.0f && ref->cavity_ref < half &&
         ref->laser_ref >= 0.0f && ref->laser_ref <= 1.0f;
}

static bool stclReferenceIsValid(const stcl_reference_t *ref)
{
  return stclReferenceIsValidForCount(ref, g_scan_sample_count);
}

static bool stclPeakSearchConfigIsValidForCount(uint32_t stride,
                                                 uint32_t roi_half_width,
                                                 uint32_t fit_half_width,
                                                 uint32_t scan_sample_count)
{
  const uint32_t half = scan_sample_count / 2U;
  const uint32_t max_roi = half / (2U * STCL_PEAKS_PER_HALF);

  return stride >= 1U && stride <= half &&
         fit_half_width >= 1U && fit_half_width <= STCL_MAX_FIT_HALF_WIDTH &&
         roi_half_width > fit_half_width && roi_half_width <= max_roi;
}

static bool stclPeakSearchConfigIsValid(uint32_t stride, uint32_t roi_half_width,
                                        uint32_t fit_half_width)
{
  return stclPeakSearchConfigIsValidForCount(stride, roi_half_width,
                                              fit_half_width, g_scan_sample_count);
}

static bool stclSettingsAreValid(const stcl_settings_t *settings)
{
  uint32_t scan_sample_count = settings != NULL && settings->adc_resolution_bits == 16U ?
                               HW_STCL_SCAN_BUF_SIZE_16BIT : HW_STCL_SCAN_BUF_SIZE_12BIT;
  if (settings == NULL ||
      !stclPeakSearchConfigIsValidForCount(settings->stride, settings->roi_half_width,
                                           settings->fit_half_width,
                                           scan_sample_count) ||
      settings->threshold_12bit == 0U || settings->threshold_12bit > 4095U ||
      settings->threshold_16bit == 0U ||
      stclThreshold16To12(settings->threshold_16bit) != settings->threshold_12bit ||
      settings->threshold_low_12bit == 0U ||
      settings->threshold_low_12bit >= settings->threshold_12bit ||
      settings->threshold_low_16bit == 0U ||
      settings->threshold_low_16bit >= settings->threshold_16bit ||
      settings->waveform_bins < 64U ||
      settings->waveform_bins > HW_STCL_WAVEFORM_MAX_BINS ||
      settings->waveform_interval_scans == 0U ||
      settings->waveform_interval_scans > 1000U ||
      settings->dac_mode > STCL_DAC_MODE_EXTERNAL_8562 ||
      settings->reference_valid > 1U ||
      (settings->adc_resolution_bits != 12U && settings->adc_resolution_bits != 16U) ||
      !stclGainsAreValid(&settings->gains))
  {
    return false;
  }

  return settings->reference_valid == 0U ||
         stclReferenceIsValidForCount(&settings->reference, scan_sample_count);
}

static void stclBuildSettings(stcl_settings_t *settings)
{
  settings->stride = g_stride;
  settings->roi_half_width = g_roi_half_width;
  settings->fit_half_width = g_fit_half_width;
  settings->threshold_12bit = g_threshold_12bit;
  settings->threshold_16bit = g_threshold_16bit;
  settings->threshold_low_12bit = g_threshold_low_12bit;
  settings->threshold_low_16bit = g_threshold_low_16bit;
  settings->waveform_bins = g_wave_bins_cfg;
  settings->waveform_interval_scans = g_wave_interval_cfg;
  settings->dac_mode = g_dac_mode;
  settings->reference_valid = g_reference_valid ? 1U : 0U;
  settings->adc_resolution_bits = g_adc_resolution_bits;
  settings->reserved = 0U;
  settings->gains = g_gains;
  settings->reference = g_reference;
}

static void stclApplySettings(const stcl_settings_t *settings)
{
  g_stride = settings->stride;
  g_roi_half_width = settings->roi_half_width;
  g_fit_half_width = settings->fit_half_width;
  g_threshold_12bit = settings->threshold_12bit;
  g_threshold_16bit = settings->threshold_16bit;
  g_threshold_low_12bit = settings->threshold_low_12bit;
  g_threshold_low_16bit = settings->threshold_low_16bit;
  g_wave_bins_cfg = settings->waveform_bins;
  g_wave_interval_cfg = settings->waveform_interval_scans;
  g_dac_mode = settings->dac_mode;
  g_reference_valid = settings->reference_valid != 0U;
  g_adc_resolution_bits = settings->adc_resolution_bits;
  g_scan_sample_count = (g_adc_resolution_bits == 16U) ?
                        HW_STCL_SCAN_BUF_SIZE_16BIT : HW_STCL_SCAN_BUF_SIZE_12BIT;
  g_gains = settings->gains;
  g_reference = settings->reference;
}

static void stclApplyDefaultSettings(void)
{
  g_stride = STCL_DEFAULT_STRIDE;
  g_roi_half_width = STCL_DEFAULT_ROI_HALF_WIDTH;
  g_fit_half_width = STCL_DEFAULT_FIT_HALF_WIDTH;
  g_threshold_12bit = STCL_DEFAULT_THRESHOLD_12BIT;
  g_threshold_16bit = STCL_DEFAULT_THRESHOLD_16BIT;
  g_threshold_low_12bit = STCL_DEFAULT_THRESHOLD_LOW_12BIT;
  g_threshold_low_16bit = STCL_DEFAULT_THRESHOLD_LOW_16BIT;
  g_wave_bins_cfg = HW_STCL_WAVEFORM_DEFAULT_BINS;
  g_wave_interval_cfg = HW_STCL_WAVEFORM_DEFAULT_INTERVAL;
  g_adc_resolution_bits = 12U;
  g_scan_sample_count = HW_STCL_SCAN_BUF_SIZE_12BIT;
  g_dac_mode = STCL_DAC_MODE_EXTERNAL_8562;
  g_gains = (stcl_pi_gains_t){ .cavity_kp = 1.0f, .cavity_ki = 0.01f,
                                .laser_kp = 1.0f,  .laser_ki = 0.01f,
                                .laser_kd = 0.0f };
  g_reference = (stcl_reference_t){0};
  g_reference_valid = false;
}

static void stclMarkSettingsDirty(void)
{
  g_settings_dirty = true;
  g_settings_save_pending = true;
}

// ---------------------------------------------------------------------------
// 3.2 Fast peak search: stride scan for the threshold crossing, then a full-
// resolution scan of a +-ROI window around it to pin down the true local max.
// Returns the number of peaks found (0..STCL_PEAKS_PER_HALF) in time order.
// ---------------------------------------------------------------------------
static int stclFindPeaks(const uint16_t *buf, int start, int end, int *idx_out,
                         uint16_t *points_out)
{
  int found = 0;
  int cursor = start;
  uint32_t threshold_high = (g_adc_resolution_bits == 16U) ?
                            g_threshold_16bit : g_threshold_12bit;
  uint32_t threshold_low  = (g_adc_resolution_bits == 16U) ?
                            g_threshold_low_16bit : g_threshold_low_12bit;

  while (cursor < end && found < STCL_PEAKS_PER_HALF)
  {
    while (cursor < end && buf[cursor] < threshold_high)
    {
      cursor += (int)g_stride;
    }
    if (cursor >= end)
    {
      break;
    }

    int roi_lo = cursor - (int)g_roi_half_width;
    int roi_hi = cursor + (int)g_roi_half_width;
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

    /* Walk out from the vertex while the signal stays above the low threshold
     * to measure the peak width in samples, the "points per peak" readout of
     * the reference instrument. The walk is capped at one ROI half-width per
     * side: with a low threshold set under the noise floor an uncapped walk
     * would run the whole half-scan and blow the 10 ms budget. */
    int walk_limit = (int)g_roi_half_width;
    int edge_lo = max_idx;
    while (edge_lo > start && (max_idx - edge_lo) < walk_limit &&
           buf[edge_lo - 1] >= threshold_low)
    {
      edge_lo--;
    }
    int edge_hi = max_idx;
    while ((edge_hi + 1) < end && (edge_hi - max_idx) < walk_limit &&
           buf[edge_hi + 1] >= threshold_low)
    {
      edge_hi++;
    }

    if (points_out != NULL)
    {
      points_out[found] = (uint16_t)(edge_hi - edge_lo + 1);
    }
    idx_out[found++] = max_idx;

    /* Resume past this peak, never before the ROI end, so the stride scan cannot
     * re-arm inside the window we just searched. The tail skip tests the HIGH
     * threshold on purpose: skipping while above the LOW threshold would run to
     * the end of the half whenever the noise floor sits above it, and the
     * remaining peaks of the scan would silently disappear. */
    cursor = (edge_hi + 1 > roi_hi) ? (edge_hi + 1) : roi_hi;
    while (cursor < end && buf[cursor] >= threshold_high)
    {
      cursor += (int)g_stride;
    }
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
  int fit_half_width = (int)g_fit_half_width;

  if (idx < lo + fit_half_width)
  {
    idx = lo + fit_half_width;
  }
  if (idx > hi - 1 - fit_half_width)
  {
    idx = hi - 1 - fit_half_width;
  }

  float sum_z = 0.0f, sum_kz = 0.0f, sum_k2z = 0.0f;
  for (int k = -fit_half_width; k <= fit_half_width; k++)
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

  /* Symmetric least-squares quadratic for any configured half-width h.
   * h=4 reduces exactly to the former constants N=9, S2=60, denominator=2772. */
  float h = (float)fit_half_width;
  float n = 2.0f * h + 1.0f;
  float s2 = h * (h + 1.0f) * (2.0f * h + 1.0f) / 3.0f;
  float s4 = h * (h + 1.0f) * (2.0f * h + 1.0f) *
             (3.0f * h * h + 3.0f * h - 1.0f) / 15.0f;
  float denominator = n * s4 - s2 * s2;
  float c1 = sum_kz / s2;
  float c2 = (n * sum_k2z - s2 * sum_z) / denominator;

  float delta = 0.0f;
  if (isfinite(c2) && c2 > 1.0e-20f)
  {
    delta = -c1 / (2.0f * c2);
    delta = stclClampF(delta, -h, h);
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

static void stclDacWriteAllSafe(void)
{
  /* Both output backends can be wired on the board. Clear both whenever the
   * selected backend changes or feedback is explicitly stopped, otherwise the
   * now-inactive DAC can remain parked at its previous actuator voltage. */
  dacWriteVoltage_A((int32_t)STCL_DEFAULT_OFFSET_MV);
  dacWriteVoltage_B((int32_t)STCL_DEFAULT_OFFSET_MV);
  dac8562_writeVoltage_A((int32_t)STCL_DEFAULT_OFFSET_MV);
  dac8562_writeVoltage_B((int32_t)STCL_DEFAULT_OFFSET_MV);
}

// ---------------------------------------------------------------------------
// 3.4 Ratio / drift compensation + position-form PI feedback with anti-windup.
// ---------------------------------------------------------------------------
void stclProcessScan(const uint16_t *buf, uint32_t len)
{
  if (buf == NULL || len != g_scan_sample_count || (len & 1U) != 0U)
  {
    return;
  }

  uint32_t half = len / 2;

  int up_idx[STCL_PEAKS_PER_HALF];
  int dn_idx[STCL_PEAKS_PER_HALF];
  uint16_t up_points[STCL_PEAKS_PER_HALF] = {0};
  uint16_t dn_points[STCL_PEAKS_PER_HALF] = {0};
  int n_up = stclFindPeaks(buf, 0, (int)half, up_idx, up_points);
  int n_dn = stclFindPeaks(buf, (int)half, (int)len, dn_idx, dn_points);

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
    r.peak_points[0] = up_points[0];
    r.peak_points[1] = up_points[1];
    r.peak_points[2] = up_points[2];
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
    /* The down half is found in time order M2, S, M1; reorder it here so the
     * reported arrays and bits use the same M1, S, M2 order as the up half. */
    r.peak_points[3] = dn_points[2];
    r.peak_points[4] = dn_points[1];
    r.peak_points[5] = dn_points[0];
    r.peaks_valid |= 0x38;

    if (r.t_m1_dn != r.t_m2_dn)
    {
      /* Mirror the down scan into the same M1->M2 coordinate used by r_up.
       * The old M2->M1 numerator produced r_dn=1-r_up and forced their
       * average toward 0.5, hiding real slave-laser motion. */
      r.r_dn = stclClampF((r.t_m1_dn - r.t_s_dn) / (r.t_m1_dn - r.t_m2_dn),
                           -STCL_RATIO_SANITY_LIMIT, STCL_RATIO_SANITY_LIMIT);
    }
  }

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

  /* Convert the down-scan M1 time to the equivalent up-scan coordinate before
   * averaging. For a symmetric triangle, t_m1_dn ~= len-t_m1_up; averaging the
   * two raw absolute indices would therefore stay near len/2 and cancel the
   * cavity motion that the PI loop is supposed to observe. */
  float cavity_pos = g_reference.cavity_ref;
  if (have_up && have_dn)      cavity_pos = (r.t_m1_up + ((float)len - r.t_m1_dn)) * 0.5f;
  else if (have_up)            cavity_pos = r.t_m1_up;
  else if (have_dn)            cavity_pos = (float)len - r.t_m1_dn;
  r.cavity_pos = cavity_pos;

  /* Reference capture is deliberately accepted only from complete scans. A
   * missing half-cycle must not bias either average. Lock is required to be
   * off when capture starts, so changing the reference cannot kick an active
   * controller. */
  if (g_reference_capture.active && have_up && have_dn &&
      isfinite(cavity_pos) && isfinite(r.r_final) &&
      cavity_pos >= 0.0f && cavity_pos < (float)half &&
      r.r_final >= 0.0f && r.r_final <= 1.0f)
  {
    g_reference_capture.cavity_sum += cavity_pos;
    g_reference_capture.laser_sum += r.r_final;
    g_reference_capture.samples_collected++;

    if (g_reference_capture.samples_collected >= STCL_REFERENCE_CAPTURE_SAMPLES)
    {
      stcl_reference_t captured = {
        .cavity_ref = g_reference_capture.cavity_sum /
                      (float)g_reference_capture.samples_collected,
        .laser_ref = g_reference_capture.laser_sum /
                     (float)g_reference_capture.samples_collected,
      };

      g_reference_capture.samples_averaged = g_reference_capture.samples_collected;
      g_reference_capture.active = false;
      g_reference_capture.completion_seq++;

      if (stclReferenceIsValid(&captured))
      {
        g_reference = captured;
        g_reference_valid = true;
        g_cavity_integral = 0.0f;
        g_laser_integral = 0.0f;
        stclMarkSettingsDirty();
      }
    }
  }

  // Sample the lock flag once: it can be toggled asynchronously by the EXTI ISR
  // (physical switch), and reading it twice could see two different values.
  bool lock_enable = g_bump_lock_enable && g_reference_valid;
  if (g_bump_lock_enable && !g_reference_valid)
  {
    g_bump_lock_enable = false;
  }
  r.lock_enable = lock_enable ? 1 : 0;

  if (!lock_enable)
  {
    g_cavity_integral = 0.0f;
    g_laser_integral  = 0.0f;
    g_prev_laser_error_valid = false;
    r.cavity_out_mv = STCL_DEFAULT_OFFSET_MV;
    r.laser_out_mv  = STCL_DEFAULT_OFFSET_MV;

    stclDacWrite(STCL_CH_CAVITY, (int32_t)r.cavity_out_mv);
    stclDacWrite(STCL_CH_LASER,  (int32_t)r.laser_out_mv);
  }
  else if (have_up && have_dn)
  {
    float cavity_error = g_reference.cavity_ref - cavity_pos;
    r.cavity_error = cavity_error;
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
    r.laser_error = laser_error;
    g_laser_integral = stclClampF(g_laser_integral + laser_error,
                                   -STCL_ANTI_WINDUP_LIMIT, STCL_ANTI_WINDUP_LIMIT);
    /* Derivative on the measurement error, one scan apart. Skipped on the first
     * scan after lock so a step from a stale error cannot hit the actuator. */
    float laser_derivative = 0.0f;
    if (g_prev_laser_error_valid)
    {
      laser_derivative = g_gains.laser_kd * (laser_error - g_prev_laser_error);
    }
    g_prev_laser_error = laser_error;
    g_prev_laser_error_valid = true;
    float laser_ctrl = g_gains.laser_kp * laser_error +
                       g_gains.laser_ki * g_laser_integral + laser_derivative;
    r.laser_out_mv = stclClampF(STCL_DEFAULT_OFFSET_MV + laser_ctrl,
                                 -STCL_OUTPUT_LIMIT_MV, STCL_OUTPUT_LIMIT_MV);

    stclDacWrite(STCL_CH_CAVITY, (int32_t)r.cavity_out_mv);
    stclDacWrite(STCL_CH_LASER,  (int32_t)r.laser_out_mv);
  }
  else
  {
    /* A feedback update requires all six peaks. Using a single scan direction
     * after the other half drops out would abruptly change the measurement
     * noise and drift cancellation. Hold output and integral through a
     * transient incomplete scan instead. */
    r.cavity_out_mv = g_last_result.cavity_out_mv;
    r.laser_out_mv  = g_last_result.laser_out_mv;
    r.cavity_error  = g_last_result.cavity_error;
    r.laser_error   = g_last_result.laser_error;
  }

  r.cavity_integral = g_cavity_integral;
  r.laser_integral  = g_laser_integral;

  /* Display envelope, built while the DMA buffer is still ours. One pass over
   * the scan is far more expensive than the strided peak search, so it runs
   * only on request or every waveform_interval_scans-th scan, and never while a
   * previous snapshot is still being shipped out by the UDP layer. */
  bool want_wave = g_wave_once_request;
  if (!want_wave && g_wave_stream_enabled)
  {
    g_wave_scan_counter++;
    if (g_wave_scan_counter >= g_wave_interval_cfg)
    {
      g_wave_scan_counter = 0U;
      want_wave = true;
    }
  }
  if (want_wave && !g_wave_ready)
  {
    uint32_t bins = g_wave_bins_cfg;
    if (bins > HW_STCL_WAVEFORM_MAX_BINS) bins = HW_STCL_WAVEFORM_MAX_BINS;
    if (bins > len)                       bins = len;
    if (bins > 0U)
    {
      for (uint32_t i = 0U; i < bins; i++)
      {
        /* Exact 64-bit tiling: every sample of the scan lands in exactly one
         * bin even when len is not a multiple of bins, so the PC time axis
         * has no uncovered tail. */
        uint32_t lo = (uint32_t)(((uint64_t)i * len) / bins);
        uint32_t hi = (uint32_t)(((uint64_t)(i + 1U) * len) / bins);
        if (hi <= lo) hi = lo + 1U;
        if (hi > len) hi = len;
        uint16_t peak = buf[lo];
        for (uint32_t k = lo + 1U; k < hi; k++)
        {
          if (buf[k] > peak) peak = buf[k];   // max, not decimation: keep narrow peaks
        }
        g_wave_buf[i] = peak;
      }
      g_wave_bin_count = (uint16_t)bins;
      g_wave_scan_seq = r.scan_seq;
      g_wave_samples_per_bin = len / bins;
      g_wave_scan_samples = len;
      g_wave_resolution_bits = g_adc_resolution_bits;
      g_wave_ready = true;
      g_wave_once_request = false;
    }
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
    if (g_bump_lock_enable)
    {
      g_bump_lock_enable = false;
    }
    else if (g_reference_valid && !g_reference_capture.active)
    {
      g_bump_lock_enable = true;
    }
  }
}

// ---------------------------------------------------------------------------
// Public API
// ---------------------------------------------------------------------------
bool stclInit(void)
{
  stclApplyDefaultSettings();
  g_bump_lock_enable = false;
  g_cavity_integral = 0.0f;
  g_laser_integral = 0.0f;

  stcl_settings_t stored;
  if (stclSettingsStorageLoad(&stored) && stclSettingsAreValid(&stored))
  {
    stclApplySettings(&stored);
    g_settings_loaded_from_flash = true;
    g_last_save_ok = true;
  }

  compInit();

#ifdef _USE_HW_CLI
  cliAdd("stcl", cliStcl);
#endif
  return true;
}

void stclTask(void)
{
  /* Sector erase/program can stall execution long enough to lose ADC buffers.
   * Defer it to main-loop context and only write while the feedback loop and
   * reference capture are both stopped. */
  if (g_settings_save_pending && !g_bump_lock_enable && !g_reference_capture.active)
  {
    g_settings_save_pending = false;
    stclDacWriteAllSafe();
    stclSaveSettings();
  }
}

bool stclSetLockEnable(bool enable)
{
  if (enable && (!g_reference_valid || g_reference_capture.active))
  {
    return false;
  }

  g_bump_lock_enable = enable;
  if (!enable)
  {
    g_cavity_integral = 0.0f;
    g_laser_integral = 0.0f;
    stclDacWriteAllSafe();
  }
  return true;
}

bool stclGetLockEnable(void)
{
  return g_bump_lock_enable;
}

bool stclSetPiGains(const stcl_pi_gains_t *gains)
{
  if (g_reference_capture.active || !stclGainsAreValid(gains))
  {
    return false;
  }

  g_gains = *gains;
  stclMarkSettingsDirty();
  return true;
}

void stclGetPiGains(stcl_pi_gains_t *gains)
{
  if (gains != NULL)
  {
    *gains = g_gains;
  }
}

bool stclSetReference(const stcl_reference_t *ref)
{
  if (!stclReferenceIsValid(ref) || g_bump_lock_enable ||
      g_reference_capture.active)
  {
    return false;
  }

  g_reference = *ref;
  g_reference_valid = true;
  g_cavity_integral = 0.0f;
  g_laser_integral = 0.0f;
  g_prev_laser_error_valid = false;   // the error just stepped; do not differentiate it
  stclMarkSettingsDirty();
  return true;
}

void stclGetReference(stcl_reference_t *ref)
{
  if (ref != NULL)
  {
    *ref = g_reference;
  }
}

bool stclIsReferenceValid(void)
{
  return g_reference_valid;
}

bool stclStartReferenceCapture(void)
{
  if (g_bump_lock_enable || g_reference_capture.active)
  {
    return false;
  }

  g_reference_capture.active = true;
  g_reference_capture.samples_collected = 0U;
  g_reference_capture.samples_averaged = 0U;
  g_reference_capture.cavity_sum = 0.0f;
  g_reference_capture.laser_sum = 0.0f;
  g_cavity_integral = 0.0f;
  g_laser_integral = 0.0f;
  stclDacWriteAllSafe();
  return true;
}

void stclCancelReferenceCapture(void)
{
  g_reference_capture.active = false;
  g_reference_capture.samples_collected = 0U;
  g_reference_capture.samples_averaged = 0U;
  g_reference_capture.cavity_sum = 0.0f;
  g_reference_capture.laser_sum = 0.0f;
}

void stclGetReferenceCaptureStatus(stcl_reference_capture_status_t *status)
{
  if (status == NULL)
  {
    return;
  }

  *status = (stcl_reference_capture_status_t){
    .active = g_reference_capture.active ? 1U : 0U,
    .reference_valid = g_reference_valid ? 1U : 0U,
    .settings_dirty = g_settings_dirty ? 1U : 0U,
    .loaded_from_flash = g_settings_loaded_from_flash ? 1U : 0U,
    .last_save_ok = g_last_save_ok ? 1U : 0U,
    .samples_collected = g_reference_capture.samples_collected,
    .target_samples = STCL_REFERENCE_CAPTURE_SAMPLES,
    .samples_averaged = g_reference_capture.samples_averaged,
    .completion_seq = g_reference_capture.completion_seq,
  };
}

bool stclSetDacMode(uint8_t mode)
{
  if (g_bump_lock_enable || g_reference_capture.active ||
      mode > STCL_DAC_MODE_EXTERNAL_8562)
  {
    return false;
  }

  stclDacWriteAllSafe();
  g_dac_mode = mode;
  stclMarkSettingsDirty();
  return true;
}

uint8_t stclGetDacMode(void)
{
  return g_dac_mode;
}

bool stclSetThreshold(uint16_t threshold)
{
  if (g_reference_capture.active || threshold == 0U ||
      (g_adc_resolution_bits == 12U && threshold > 4095U))
  {
    return false;
  }

  if (g_adc_resolution_bits == 16U)
  {
    g_threshold_16bit = threshold;
    g_threshold_12bit = stclThreshold16To12(threshold);
  }
  else
  {
    g_threshold_12bit = threshold;
    g_threshold_16bit = stclThreshold12To16(threshold);
  }

  /* The low threshold must stay strictly below the high one, otherwise the
   * peak-width walk can never terminate on a real peak. Pull it down with the
   * high threshold rather than rejecting the command. */
  if (g_threshold_low_12bit >= g_threshold_12bit)
  {
    g_threshold_low_12bit = (uint16_t)(g_threshold_12bit > 1U ?
                                       g_threshold_12bit - 1U : 1U);
    g_threshold_low_16bit = stclThreshold12To16(g_threshold_low_12bit);
  }
  if (g_threshold_low_16bit >= g_threshold_16bit)
  {
    g_threshold_low_16bit = (uint16_t)(g_threshold_16bit > 1U ?
                                       g_threshold_16bit - 1U : 1U);
  }
  stclMarkSettingsDirty();
  return true;
}

uint16_t stclGetThreshold(void)
{
  return (g_adc_resolution_bits == 16U) ?
         g_threshold_16bit : g_threshold_12bit;
}

void stclGetThresholds(uint16_t *threshold_12bit, uint16_t *threshold_16bit)
{
  if (threshold_12bit != NULL)
  {
    *threshold_12bit = g_threshold_12bit;
  }
  if (threshold_16bit != NULL)
  {
    *threshold_16bit = g_threshold_16bit;
  }
}

uint16_t stclGetThresholdLow(void)
{
  return (g_adc_resolution_bits == 16U) ?
         g_threshold_low_16bit : g_threshold_low_12bit;
}

void stclGetThresholdsLow(uint16_t *low_12bit, uint16_t *low_16bit)
{
  if (low_12bit != NULL) *low_12bit = g_threshold_low_12bit;
  if (low_16bit != NULL) *low_16bit = g_threshold_low_16bit;
}

bool stclSetThresholdPair(uint16_t threshold_high, uint16_t threshold_low)
{
  uint16_t limit = (g_adc_resolution_bits == 16U) ? 65535U : 4095U;

  if (g_reference_capture.active || threshold_low == 0U ||
      threshold_high <= threshold_low || threshold_high > limit)
  {
    return false;
  }

  if (g_adc_resolution_bits == 16U)
  {
    g_threshold_16bit     = threshold_high;
    g_threshold_12bit     = stclThreshold16To12(threshold_high);
    g_threshold_low_16bit = threshold_low;
    g_threshold_low_12bit = stclThreshold16To12(threshold_low);
  }
  else
  {
    g_threshold_12bit     = threshold_high;
    g_threshold_16bit     = stclThreshold12To16(threshold_high);
    g_threshold_low_12bit = threshold_low;
    g_threshold_low_16bit = stclThreshold12To16(threshold_low);
  }

  /* The two code-space representations are rounded independently, so a pair
   * that is strictly ordered in the active space can tie in the other one.
   * Fix the inactive representation instead of rejecting a valid request. */
  if (g_threshold_low_12bit >= g_threshold_12bit)
  {
    g_threshold_low_12bit = (uint16_t)(g_threshold_12bit > 1U ?
                                       g_threshold_12bit - 1U : 1U);
  }
  if (g_threshold_low_16bit >= g_threshold_16bit)
  {
    g_threshold_low_16bit = (uint16_t)(g_threshold_16bit > 1U ?
                                       g_threshold_16bit - 1U : 1U);
  }
  stclMarkSettingsDirty();
  return true;
}

// ---------------------------------------------------------------------------
// Waveform display envelope
// ---------------------------------------------------------------------------
bool stclSetWaveformConfig(uint16_t bins, uint16_t interval_scans)
{
  uint16_t new_bins = (bins == 0U) ? g_wave_bins_cfg : bins;
  uint16_t new_interval = (interval_scans == 0U) ? g_wave_interval_cfg : interval_scans;

  /* Clamped, never rejected: the PC sends whatever the operator typed and the
   * board reports back what it actually applied in STATUS. */
  if (new_bins < 64U)                        new_bins = 64U;
  if (new_bins > HW_STCL_WAVEFORM_MAX_BINS)  new_bins = HW_STCL_WAVEFORM_MAX_BINS;
  new_bins = (uint16_t)(new_bins & ~7U);
  if (new_interval > 1000U)                  new_interval = 1000U;

  g_wave_bins_cfg = new_bins;
  g_wave_interval_cfg = new_interval;
  g_wave_scan_counter = 0U;
  g_wave_ready = false;          // a partly shipped snapshot has the old bin count
  stclMarkSettingsDirty();
  return true;
}

void stclGetWaveformConfig(uint16_t *bins, uint16_t *interval_scans)
{
  if (bins != NULL)           *bins = g_wave_bins_cfg;
  if (interval_scans != NULL) *interval_scans = g_wave_interval_cfg;
}

void stclSetWaveformStreamEnabled(bool enable)
{
  g_wave_stream_enabled = enable;
  g_wave_scan_counter = 0U;
  if (!enable)
  {
    g_wave_once_request = false;
    g_wave_ready = false;
  }
}

bool stclGetWaveformStreamEnabled(void)
{
  return g_wave_stream_enabled;
}

void stclRequestWaveformOnce(void)
{
  g_wave_once_request = true;
}

bool stclWaveformSnapshotReady(void)
{
  return g_wave_ready;
}

const uint16_t *stclWaveformSnapshotGet(uint16_t *bin_count, uint32_t *scan_seq,
                                        uint32_t *samples_per_bin,
                                        uint32_t *scan_samples,
                                        uint8_t *resolution_bits)
{
  if (!g_wave_ready)
  {
    return NULL;
  }

  if (bin_count != NULL)       *bin_count = g_wave_bin_count;
  if (scan_seq != NULL)        *scan_seq = g_wave_scan_seq;
  if (samples_per_bin != NULL) *samples_per_bin = g_wave_samples_per_bin;
  if (scan_samples != NULL)    *scan_samples = g_wave_scan_samples;
  if (resolution_bits != NULL) *resolution_bits = g_wave_resolution_bits;
  return g_wave_buf;
}

void stclWaveformSnapshotRelease(void)
{
  g_wave_ready = false;
}

uint32_t stclGetScanSeq(void)
{
  return g_scan_seq;
}

bool stclSetPeakSearchConfig(uint32_t stride, uint32_t roi_half_width,
                             uint32_t fit_half_width)
{
  if (g_reference_capture.active ||
      !stclPeakSearchConfigIsValid(stride, roi_half_width, fit_half_width))
  {
    return false;
  }

  g_stride = stride;
  g_roi_half_width = roi_half_width;
  g_fit_half_width = fit_half_width;
  stclMarkSettingsDirty();
  return true;
}

void stclGetPeakSearchConfig(uint32_t *stride, uint32_t *roi_half_width,
                             uint32_t *fit_half_width)
{
  if (stride != NULL) *stride = g_stride;
  if (roi_half_width != NULL) *roi_half_width = g_roi_half_width;
  if (fit_half_width != NULL) *fit_half_width = g_fit_half_width;
}

bool stclSaveSettings(void)
{
  if (g_bump_lock_enable || g_reference_capture.active)
  {
    return false;
  }

  stcl_settings_t settings;
  stclBuildSettings(&settings);
  if (!stclSettingsAreValid(&settings))
  {
    g_last_save_ok = false;
    return false;
  }

  /* Bank-1 erase/program stalls code execution long enough to cross multiple
   * 10 ms DMA deadlines. Stop at a clean acquisition boundary and restart
   * with fresh DBM buffers so no partially overwritten scan is processed. */
  if (!adcSuspendForFlash())
  {
    g_last_save_ok = false;
    return false;
  }
  g_last_save_ok = stclSettingsStorageSave(&settings);
  bool adc_resumed = adcResumeAfterFlash();
  g_last_save_ok = g_last_save_ok && adc_resumed;
  if (g_last_save_ok)
  {
    g_settings_dirty = false;
    g_settings_loaded_from_flash = true;
  }
  return g_last_save_ok;
}

bool stclReloadSettings(void)
{
  if (g_bump_lock_enable || g_reference_capture.active)
  {
    return false;
  }

  stcl_settings_t stored;
  if (!stclSettingsStorageLoad(&stored) || !stclSettingsAreValid(&stored))
  {
    return false;
  }

  if (stored.adc_resolution_bits != g_adc_resolution_bits &&
      !adcSetResolution(stored.adc_resolution_bits))
  {
    return false;
  }

  stclDacWriteAllSafe();
  stclApplySettings(&stored);
  g_cavity_integral = 0.0f;
  g_laser_integral = 0.0f;
  g_settings_dirty = false;
  g_settings_save_pending = false;
  g_settings_loaded_from_flash = true;
  g_last_save_ok = true;
  return true;
}

bool stclRestoreDefaultSettings(void)
{
  if (g_bump_lock_enable || g_reference_capture.active)
  {
    return false;
  }

  uint8_t active_adc_bits = g_adc_resolution_bits;
  uint32_t active_scan_count = g_scan_sample_count;
  stclDacWriteAllSafe();
  stclApplyDefaultSettings();
  if (active_adc_bits == 16U)
  {
    g_stride = stclScaleSampleCount(g_stride, HW_STCL_SCAN_BUF_SIZE_12BIT,
                                    active_scan_count);
    g_roi_half_width = stclScaleSampleCount(g_roi_half_width,
                                             HW_STCL_SCAN_BUF_SIZE_12BIT,
                                             active_scan_count);
    g_fit_half_width = stclScaleSampleCount(g_fit_half_width,
                                             HW_STCL_SCAN_BUF_SIZE_12BIT,
                                             active_scan_count);
    g_adc_resolution_bits = active_adc_bits;
    g_scan_sample_count = active_scan_count;
  }
  g_cavity_integral = 0.0f;
  g_laser_integral = 0.0f;
  stclMarkSettingsDirty();
  return true;
}

bool stclIsSettingsDirty(void)
{
  return g_settings_dirty;
}

uint8_t stclGetConfiguredAdcResolution(void)
{
  return g_adc_resolution_bits;
}

static uint32_t stclScaleSampleCount(uint32_t value, uint32_t old_count,
                                     uint32_t new_count)
{
  if (old_count == 0U)
  {
    return value;
  }
  uint64_t scaled = (uint64_t)value * new_count + old_count / 2U;
  scaled /= old_count;
  return scaled == 0U ? 1U : (uint32_t)scaled;
}

static uint16_t stclThreshold12To16(uint16_t threshold_12bit)
{
  return (uint16_t)(threshold_12bit << 4U);
}

static uint16_t stclThreshold16To12(uint16_t threshold_16bit)
{
  uint32_t scaled = ((uint32_t)threshold_16bit + 8U) >> 4U;
  if (scaled == 0U)
  {
    scaled = 1U;
  }
  if (scaled > 4095U)
  {
    scaled = 4095U;
  }
  return (uint16_t)scaled;
}

void stclOnAdcModeChanged(uint8_t old_bits, uint8_t new_bits,
                          uint32_t new_scan_sample_count)
{
  if ((old_bits != 12U && old_bits != 16U) ||
      (new_bits != 12U && new_bits != 16U) ||
      new_scan_sample_count == 0U || (new_scan_sample_count & 1U) != 0U)
  {
    return;
  }

  uint32_t old_count = g_scan_sample_count;
  g_stride = stclScaleSampleCount(g_stride, old_count, new_scan_sample_count);
  g_roi_half_width = stclScaleSampleCount(g_roi_half_width, old_count,
                                           new_scan_sample_count);
  g_fit_half_width = stclScaleSampleCount(g_fit_half_width, old_count,
                                           new_scan_sample_count);
  g_adc_resolution_bits = new_bits;
  g_scan_sample_count = new_scan_sample_count;

  /* Sample-index references cannot be carried across a changed time base.
   * Invalidate them and require the normal 10-scan capture before lock can be
   * enabled again. Both ADC threshold representations are already kept in
   * sync, so selecting the new mode also selects its matching raw threshold. */
  g_bump_lock_enable = false;
  stclCancelReferenceCapture();
  g_reference = (stcl_reference_t){0};
  g_reference_valid = false;
  g_cavity_integral = 0.0f;
  g_laser_integral = 0.0f;
  g_last_result = (stcl_scan_result_t){0};
  g_result_ready = false;
  g_prev_laser_error_valid = false;
  g_wave_ready = false;          // the snapshot belongs to the previous time base
  g_wave_scan_counter = 0U;
  stclDacWriteAllSafe();
  stclMarkSettingsDirty();
}

bool stclGetLastResult(stcl_scan_result_t *out)
{
  if (out == NULL || !g_result_ready)
  {
    return false;
  }

  *out = g_last_result;

  return true;
}

#ifdef _USE_HW_CLI
void cliStcl(cli_args_t *args)
{
  bool ret = true;
  bool show_help = false;

  if (args->argc == 1 && args->isStr(0, "status") == true)
  {
    stcl_scan_result_t r;
    bool has_result = stclGetLastResult(&r);
    stcl_reference_capture_status_t capture;
    stclGetReferenceCaptureStatus(&capture);

    cliPrintf("lock    : %s (reference %s)\n",
              g_bump_lock_enable ? "ON" : "OFF",
              g_reference_valid ? "valid" : "INVALID");
    cliPrintf("dacmode : %s\n",
              g_dac_mode == STCL_DAC_MODE_INTERNAL ? "internal" : "external");
    cliPrintf("ADC/scan: %u-bit / %lu samples\n", g_adc_resolution_bits,
              (unsigned long)g_scan_sample_count);
    cliPrintf("search  : stride=%lu roi_half=%lu fit_half=%lu\n",
              (unsigned long)g_stride, (unsigned long)g_roi_half_width,
              (unsigned long)g_fit_half_width);
    cliPrintf("threshold: high 12/16-bit=%u/%u, low 12/16-bit=%u/%u, active high/low=%u/%u (%u-bit LSB)\n",
              g_threshold_12bit, g_threshold_16bit,
              g_threshold_low_12bit, g_threshold_low_16bit,
              stclGetThreshold(), stclGetThresholdLow(), g_adc_resolution_bits);
    cliPrintf("gains   : cavity(Kp=%.4f Ki=%.4f) laser(Kp=%.4f Ki=%.4f Kd=%.4f)\n",
               g_gains.cavity_kp, g_gains.cavity_ki, g_gains.laser_kp,
               g_gains.laser_ki, g_gains.laser_kd);
    cliPrintf("wave    : bins=%u interval=%u scans stream=%s\n",
              g_wave_bins_cfg, g_wave_interval_cfg,
              g_wave_stream_enabled ? "on" : "off");
    cliPrintf("ref     : cavity=%.4f laser=%.6f capture=%u/%u%s\n",
              g_reference.cavity_ref, g_reference.laser_ref,
              capture.samples_collected, capture.target_samples,
              capture.active ? " ACTIVE" : "");
    cliPrintf("storage : loaded=%s dirty=%s last_save=%s\n",
              capture.loaded_from_flash ? "yes" : "no/defaults",
              capture.settings_dirty ? "yes" : "no",
              capture.last_save_ok ? "OK" : "not-saved/FAIL");
    if (has_result)
    {
      cliPrintf("scan #%u : cavity=%.3f R_up=%.6f R_dn=%.6f R_final=%.6f peaks=0x%02X\n",
                (unsigned)r.scan_seq, r.cavity_pos, r.r_up, r.r_dn,
                r.r_final, r.peaks_valid);
      cliPrintf("output  : cavity=%.1fmV laser=%.1fmV\n",
                r.cavity_out_mv, r.laser_out_mv);
    }
    else
    {
      cliPrintf("scan    : no data yet\n");
    }
  }
  else if (args->argc == 2 && args->isStr(0, "lock") == true)
  {
    if (args->isStr(1, "on") == true)
    {
      if (!stclSetLockEnable(true))
      {
        cliPrintf("lock rejected: capture must be idle and reference must be valid\n");
      }
    }
    else if (args->isStr(1, "off") == true)
    {
      stclSetLockEnable(false);
    }
    else show_help = true;
  }
  else if (args->argc == 2 &&
           (args->isStr(0, "dacmode") == true || args->isStr(0, "DACmode") == true))
  {
    if (args->isStr(1, "internal") == true)      ret = stclSetDacMode(STCL_DAC_MODE_INTERNAL);
    else if (args->isStr(1, "external") == true) ret = stclSetDacMode(STCL_DAC_MODE_EXTERNAL_8562);
    else show_help = true;
    if (!ret)
    {
      cliPrintf("dacmode rejected: lock and reference capture must be OFF\n");
    }
  }
  else if (args->argc == 1 && args->isStr(0, "gains") == true)
  {
    cliPrintf("gains : cavity(Kp=%.4f Ki=%.4f) laser(Kp=%.4f Ki=%.4f Kd=%.4f)\n",
               g_gains.cavity_kp, g_gains.cavity_ki, g_gains.laser_kp,
               g_gains.laser_ki, g_gains.laser_kd);
  }
  else if ((args->argc == 5 || args->argc == 6) && args->isStr(0, "gains") == true)
  {
    /* Zero-initialised, then every field written: a partially filled struct
     * would carry a stack value into laser_kd on the 4-argument form. */
    stcl_pi_gains_t gains = {0};
    gains.cavity_kp = args->getFloat(1);
    gains.cavity_ki = args->getFloat(2);
    gains.laser_kp  = args->getFloat(3);
    gains.laser_ki  = args->getFloat(4);
    gains.laser_kd  = (args->argc == 6) ? args->getFloat(5) : g_gains.laser_kd;
    ret = stclSetPiGains(&gains);
    if (ret)
    {
      cliPrintf("gains set; flash save pending\n");
    }
    else
    {
      cliPrintf("gains rejected: invalid/non-finite value or reference capture active\n");
    }
  }
  else if (args->argc == 1 && args->isStr(0, "ref") == true)
  {
    stcl_reference_capture_status_t capture;
    stclGetReferenceCaptureStatus(&capture);
    cliPrintf("ref : cavity=%.4f laser=%.6f valid=%s capture=%u/%u%s\n",
              g_reference.cavity_ref, g_reference.laser_ref,
              g_reference_valid ? "yes" : "no",
              capture.samples_collected, capture.target_samples,
              capture.active ? " ACTIVE" : "");
  }
  else if (args->argc == 2 && args->isStr(0, "ref") == true &&
           args->isStr(1, "capture") == true)
  {
    ret = stclStartReferenceCapture();
    if (ret)
    {
      cliPrintf("reference capture started: averaging 10 complete scans; lock remains OFF\n");
    }
    else
    {
      cliPrintf("reference capture rejected: turn lock OFF or cancel the active capture\n");
    }
  }
  else if (args->argc == 2 && args->isStr(0, "ref") == true &&
           args->isStr(1, "cancel") == true)
  {
    stclCancelReferenceCapture();
    cliPrintf("reference capture cancelled\n");
  }
  else if (args->argc == 3 && args->isStr(0, "ref") == true)
  {
    stcl_reference_t ref;
    ref.cavity_ref = args->getFloat(1);
    ref.laser_ref  = args->getFloat(2);
    ret = stclSetReference(&ref);
    if (ret)
    {
      cliPrintf("ref set : cavity=%.4f laser=%.6f; flash save pending\n",
                ref.cavity_ref, ref.laser_ref);
    }
    else
    {
      cliPrintf("ref rejected: require lock/capture OFF, cavity in first half, laser ratio 0..1\n");
    }
  }
  else if (args->argc == 1 && args->isStr(0, "search") == true)
  {
    cliPrintf("search : stride=%lu roi_half=%lu fit_half=%lu\n",
              (unsigned long)g_stride, (unsigned long)g_roi_half_width,
              (unsigned long)g_fit_half_width);
  }
  else if (args->argc == 4 && args->isStr(0, "search") == true)
  {
    uint32_t stride = (uint32_t)args->getData(1);
    uint32_t roi = (uint32_t)args->getData(2);
    uint32_t fit = (uint32_t)args->getData(3);
    ret = stclSetPeakSearchConfig(stride, roi, fit);
    if (ret)
    {
      cliPrintf("search set : stride=%lu roi_half=%lu fit_half=%lu; flash save pending\n",
                (unsigned long)stride, (unsigned long)roi, (unsigned long)fit);
    }
    else
    {
      cliPrintf("search rejected: check ranges or cancel reference capture\n");
    }
  }
  else if (args->argc == 1 && args->isStr(0, "threshold") == true)
  {
    cliPrintf("threshold : high 12/16-bit=%u/%u, low 12/16-bit=%u/%u\n",
              g_threshold_12bit, g_threshold_16bit,
              g_threshold_low_12bit, g_threshold_low_16bit);
    cliPrintf("threshold : active high=%u low=%u (%u-bit LSB)\n",
              stclGetThreshold(), stclGetThresholdLow(), g_adc_resolution_bits);
  }
  else if (args->argc == 3 && args->isStr(0, "threshold") == true)
  {
    uint32_t high_value = (uint32_t)args->getData(1);
    uint32_t low_value  = (uint32_t)args->getData(2);
    ret = high_value <= UINT16_MAX && low_value <= UINT16_MAX &&
          stclSetThresholdPair((uint16_t)high_value, (uint16_t)low_value);
    if (ret)
    {
      cliPrintf("threshold set : high=%u low=%u (%u-bit); flash save pending\n",
                stclGetThreshold(), stclGetThresholdLow(), g_adc_resolution_bits);
    }
    else
    {
      cliPrintf("threshold rejected: need 1 <= low < high <= %u; capture must be idle\n",
                g_adc_resolution_bits == 16U ? 65535U : 4095U);
    }
  }
  else if (args->argc == 3 && args->isStr(0, "wave") == true)
  {
    uint32_t bins = (uint32_t)args->getData(1);
    uint32_t interval = (uint32_t)args->getData(2);
    ret = bins <= UINT16_MAX && interval <= UINT16_MAX &&
          stclSetWaveformConfig((uint16_t)bins, (uint16_t)interval);
    cliPrintf("wave : bins=%u interval=%u scans (values are clamped, not rejected)\n",
              g_wave_bins_cfg, g_wave_interval_cfg);
  }
  else if (args->argc == 2 && args->isStr(0, "wave") == true)
  {
    if (args->isStr(1, "on") == true)       stclSetWaveformStreamEnabled(true);
    else if (args->isStr(1, "off") == true) stclSetWaveformStreamEnabled(false);
    else if (args->isStr(1, "once") == true) stclRequestWaveformOnce();
    else show_help = true;
    if (!show_help)
    {
      cliPrintf("wave stream : %s\n", g_wave_stream_enabled ? "on" : "off");
    }
  }
  else if (args->argc == 2 && args->isStr(0, "threshold") == true)
  {
    uint32_t threshold_value = (uint32_t)args->getData(1);
    uint16_t threshold = (uint16_t)threshold_value;
    ret = threshold_value <= UINT16_MAX && stclSetThreshold(threshold);
    if (ret)
    {
      cliPrintf("threshold set : active=%u (%u-bit), 12-bit=%u, 16-bit=%u; flash save pending\n",
                threshold, g_adc_resolution_bits, g_threshold_12bit,
                g_threshold_16bit);
    }
    else
    {
      cliPrintf("threshold rejected: valid range is 1..%u in the active %u-bit mode; capture must be idle\n",
                g_adc_resolution_bits == 16U ? 65535U : 4095U,
                g_adc_resolution_bits);
    }
  }
  else if (args->argc == 2 && args->isStr(0, "config") == true)
  {
    if (args->isStr(1, "save") == true)
    {
      ret = stclSaveSettings();
      cliPrintf("config save : %s\n", ret ? "OK" : "FAIL (lock/capture active or flash error)");
    }
    else if (args->isStr(1, "load") == true)
    {
      ret = stclReloadSettings();
      cliPrintf("config load : %s\n", ret ? "OK" : "FAIL (lock/capture active or invalid flash)");
    }
    else if (args->isStr(1, "defaults") == true)
    {
      ret = stclRestoreDefaultSettings();
      cliPrintf("config defaults : %s%s\n", ret ? "OK" : "FAIL",
                ret ? "; reference invalidated, flash save pending" : "");
    }
    else
    {
      show_help = true;
    }
  }
  else
  {
    show_help = true;
  }

  if (show_help)
  {
    cliPrintf("stcl status\n");
    cliPrintf("stcl lock on|off\n");
    cliPrintf("stcl DACmode internal|external\n");
    cliPrintf("stcl gains                                     - show PI gains\n");
    cliPrintf("stcl gains <cavity_kp> <cavity_ki> <laser_kp> <laser_ki> [laser_kd] - set PI(D) gains\n");
    cliPrintf("stcl ref                                        - show references\n");
    cliPrintf("stcl ref capture                                - average 10 valid scans and save\n");
    cliPrintf("stcl ref cancel                                 - cancel capture\n");
    cliPrintf("stcl ref <cavity_ref> <laser_ref>               - set references\n");
    cliPrintf("stcl search                                     - show stride/ROI/fit widths\n");
    cliPrintf("stcl search <stride> <roi_half> <fit_half>      - set and save search config\n");
    cliPrintf("stcl threshold                                  - show peak threshold\n");
    cliPrintf("stcl threshold <value>                          - set high threshold in active ADC LSB\n");
    cliPrintf("stcl threshold <high> <low>                     - set the high/low threshold pair\n");
    cliPrintf("stcl wave <bins> <interval_scans>               - waveform envelope config\n");
    cliPrintf("stcl wave on|off|once                           - waveform streaming to the PC\n");
    cliPrintf("stcl config save|load|defaults\n");
  }
}
#endif

#endif
