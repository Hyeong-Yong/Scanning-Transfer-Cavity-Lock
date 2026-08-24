/* Host harness: compiles the real stcl.c with stub peripherals and feeds it a
 * synthetic 6-peak scan, then checks peaks, point counts and the envelope. */
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <string.h>
#include "stcl.h"
#include "adc.h"
#include "cli.h"

/* ---- peripheral stubs ---- */
static uint32_t g_millis = 0;
uint32_t millis(void) { return g_millis; }
void delay(uint32_t ms) { (void)ms; }
void dacWriteVoltage_A(int32_t mv) { (void)mv; }
void dacWriteVoltage_B(int32_t mv) { (void)mv; }
void dacWriteVoltage_AB(int32_t mv) { (void)mv; }
void dac8562_writeVoltage_A(int32_t mv) { (void)mv; }
void dac8562_writeVoltage_B(int32_t mv) { (void)mv; }
bool cliAdd(const char *s, void (*f)(cli_args_t *)) { (void)s; (void)f; return true; }
bool cliOpen(uint8_t ch, uint32_t baud) { (void)ch; (void)baud; return true; }
void cliPrintf(const char *fmt, ...) { (void)fmt; }
bool stclSettingsStorageLoad(stcl_settings_t *s) { (void)s; return false; }
bool stclSettingsStorageSave(const stcl_settings_t *s) { (void)s; return true; }
bool compInit(void) { return true; }
bool compIsEnabled(void) { return false; }
float compGetReferenceCorrection(void) { return 0.0f; }
bool adcSetResolution(uint8_t bits) { (void)bits; return false; }
bool adcSuspendForFlash(void) { return true; }
bool adcResumeAfterFlash(void) { return true; }
uint8_t adcGetResolution(void) { return 12; }
uint32_t adcGetScanSampleCount(void) { return HW_STCL_SCAN_BUF_SIZE_12BIT; }

/* ---- synthetic scan ---- */
#define N HW_STCL_SCAN_BUF_SIZE_12BIT
static uint16_t buf[N];

static void add_peak(double centre, double gamma, double amp)
{
  int lo = (int)(centre - 40 * gamma), hi = (int)(centre + 40 * gamma);
  if (lo < 0) lo = 0;
  if (hi > (int)N) hi = N;
  for (int i = lo; i < hi; i++)
  {
    double x = ((double)i - centre) / gamma;
    double v = amp / (1.0 + x * x);           /* Lorentzian, like a real cavity */
    double s = (double)buf[i] + v;
    buf[i] = (uint16_t)(s > 4095.0 ? 4095.0 : s);
  }
}

int main(void)
{
  int failures = 0;
  const uint32_t half = N / 2;
  /* Up ramp: M1, S, M2 ; down ramp mirrors them about the midpoint. */
  const double up[3] = { 8000.0, 18000.0, 33000.0 };
  const double gamma = 12.0;

  for (uint32_t i = 0; i < N; i++) buf[i] = 30;    /* noise floor below low thr */
  for (int p = 0; p < 3; p++)
  {
    add_peak(up[p], gamma, 3000.0);
    add_peak((double)N - up[2 - p], gamma, 3000.0);   /* mirrored down ramp */
  }
  (void)half;

  stclInit();
  stcl_pi_gains_t g = { 0.5f, 0.01f, -0.6f, -1.5f, -0.01f };
  if (!stclSetPiGains(&g)) { printf("FAIL: 5-gain set rejected\n"); failures++; }

  if (!stclSetThresholdPair(500, 200)) { printf("FAIL: threshold pair rejected\n"); failures++; }
  if (stclSetThresholdPair(200, 500))  { printf("FAIL: low>=high accepted\n"); failures++; }
  if (stclGetThreshold() != 500 || stclGetThresholdLow() != 200)
  { printf("FAIL: threshold readback %u/%u\n", stclGetThreshold(), stclGetThresholdLow()); failures++; }

  stclSetWaveformConfig(1024, 1);
  stclSetWaveformStreamEnabled(true);

  stclProcessScan(buf, N);

  stcl_scan_result_t r;
  if (!stclGetLastResult(&r)) { printf("FAIL: no result\n"); return 1; }

  printf("peaks_valid = 0x%02X\n", r.peaks_valid);
  if (r.peaks_valid != 0x3F) { printf("FAIL: expected all six peaks\n"); failures++; }

  double want[6] = { up[0], up[1], up[2],
                     (double)N - up[0], (double)N - up[1], (double)N - up[2] };
  float got[6] = { r.t_m1_up, r.t_s_up, r.t_m2_up, r.t_m1_dn, r.t_s_dn, r.t_m2_dn };
  const char *nm[6] = { "M1up", "Sup", "M2up", "M1dn", "Sdn", "M2dn" };
  for (int i = 0; i < 6; i++)
  {
    double err = fabs((double)got[i] - want[i]);
    printf("  %-5s tick=%10.3f  want=%10.1f  err=%.3f  points=%u\n",
           nm[i], got[i], want[i], err, r.peak_points[i]);
    if (err > 1.0) { printf("FAIL: %s off by %.3f samples\n", nm[i], err); failures++; }
    if (r.peak_points[i] < 10 || r.peak_points[i] > 200)
    { printf("FAIL: %s point count %u implausible\n", nm[i], r.peak_points[i]); failures++; }
  }

  /* r_up/r_dn must agree: the synthetic scan is a perfect symmetric triangle. */
  printf("r_up=%.6f r_dn=%.6f r_final=%.6f cavity_pos=%.3f\n",
         r.r_up, r.r_dn, r.r_final, r.cavity_pos);
  double expect_r = (up[1] - up[0]) / (up[2] - up[0]);
  if (fabs(r.r_up - expect_r) > 1e-4) { printf("FAIL: r_up %.6f != %.6f\n", r.r_up, expect_r); failures++; }
  if (fabs(r.r_dn - r.r_up) > 1e-4)   { printf("FAIL: r_dn != r_up\n"); failures++; }
  if (fabs(r.cavity_pos - up[0]) > 1.0) { printf("FAIL: cavity_pos %.3f != %.1f\n", r.cavity_pos, up[0]); failures++; }

  /* Envelope: every peak must survive decimation and land in the right bin. */
  uint16_t bins = 0, res = 0; uint32_t seq = 0, spb = 0, samples = 0;
  if (!stclWaveformSnapshotReady()) { printf("FAIL: no envelope snapshot\n"); return 1; }
  const uint16_t *env = stclWaveformSnapshotGet(&bins, &seq, &spb, &samples, (uint8_t *)&res);
  printf("envelope bins=%u samples_per_bin=%u scan_samples=%u seq=%u\n", bins, spb, samples, seq);
  if (env == NULL || bins != 1024 || samples != N)
  { printf("FAIL: envelope header wrong\n"); failures++; return failures; }

  for (int i = 0; i < 6; i++)
  {
    uint32_t bin = (uint32_t)(((double)got[i] * bins) / (double)N);
    int ok = 0;
    for (int d = -1; d <= 1; d++)
    {
      uint32_t b = bin + d;
      if (b < bins && env[b] > 2000) ok = 1;
    }
    if (!ok) { printf("FAIL: peak %s missing from envelope bin %u (val %u)\n", nm[i], bin, env[bin]); failures++; }
  }
  int high_bins = 0;
  for (uint32_t b = 0; b < bins; b++) if (env[b] > 2000) high_bins++;
  printf("bins above 2000: %d (expect ~6-18)\n", high_bins);
  if (high_bins < 6 || high_bins > 24) { printf("FAIL: envelope peak count %d\n", high_bins); failures++; }

  stclWaveformSnapshotRelease();
  if (stclWaveformSnapshotReady()) { printf("FAIL: release did not clear\n"); failures++; }

  printf(failures ? "\n%d CHECK(S) FAILED\n" : "\nALL CHECKS PASSED\n", failures);
  return failures ? 1 : 0;
}
