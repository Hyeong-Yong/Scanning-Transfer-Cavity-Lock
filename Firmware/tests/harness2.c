/* Second harness: locked-loop behaviour, degenerate scans, walk-cap timing. */
#include <stdio.h>
#include <math.h>
#include <string.h>
#include <time.h>
#include "stcl.h"
#include "adc.h"
#include "cli.h"

uint32_t millis(void) { return 0; }
void delay(uint32_t ms) { (void)ms; }
void dacWriteVoltage_A(float mv) { (void)mv; }
void dacWriteVoltage_B(float mv) { (void)mv; }
void dacWriteVoltage_AB(float mv) { (void)mv; }
/* Last value handed to the external DAC, to check it against the reported one. */
static float dac_a_mv, dac_b_mv;
void dac8562_writeVoltage_A(float mv) { dac_a_mv = mv; }
void dac8562_writeVoltage_B(float mv) { dac_b_mv = mv; }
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

#define N HW_STCL_SCAN_BUF_SIZE_12BIT
static uint16_t buf[N];

static void add_peak(double c, double gamma, double amp)
{
  int lo = (int)(c - 40 * gamma), hi = (int)(c + 40 * gamma);
  if (lo < 0) lo = 0;
  if (hi > (int)N) hi = N;
  for (int i = lo; i < hi; i++) {
    double x = ((double)i - c) / gamma;
    double s = (double)buf[i] + amp / (1.0 + x * x);
    buf[i] = (uint16_t)(s > 4095.0 ? 4095.0 : s);
  }
}
static void build(double s_shift, uint16_t floor_code, int with_down)
{
  const double up[3] = { 8000.0, 18000.0 + s_shift, 33000.0 };
  for (uint32_t i = 0; i < N; i++) buf[i] = floor_code;
  for (int p = 0; p < 3; p++) {
    add_peak(up[p], 12.0, 3000.0);
    if (with_down) add_peak((double)N - up[2 - p], 12.0, 3000.0);
  }
}

int main(void)
{
  int fail = 0;
  stclInit();
  stcl_pi_gains_t g = { 1.0f, 0.01f, 100.0f, 1.0f, 500.0f };   /* big Kd to see the term */
  stclSetPiGains(&g);
  stclSetThresholdPair(500, 200);

  /* --- reference capture over 10 complete scans, then lock --- */
  build(0.0, 30, 1);
  if (!stclStartReferenceCapture()) { printf("FAIL: capture start\n"); fail++; }
  for (int i = 0; i < 10; i++) stclProcessScan(buf, N);
  stcl_reference_capture_status_t cap; stclGetReferenceCaptureStatus(&cap);
  printf("capture: active=%u averaged=%u valid=%u\n", cap.active, cap.samples_averaged, cap.reference_valid);
  if (cap.active || cap.samples_averaged != 10 || !cap.reference_valid) { printf("FAIL: capture\n"); fail++; }
  if (!stclSetLockEnable(true)) { printf("FAIL: lock rejected after capture\n"); fail++; }

  /* First locked scan: error 0, derivative must be skipped (no previous error). */
  stclProcessScan(buf, N);
  stcl_scan_result_t r1; stclGetLastResult(&r1);
  printf("locked scan1: lock=%u cav_err=%.6f las_err=%.6f cav_mv=%.2f las_mv=%.2f\n",
         r1.lock_enable, r1.cavity_error, r1.laser_error, r1.cavity_out_mv, r1.laser_out_mv);
  if (!r1.lock_enable) { printf("FAIL: not locked\n"); fail++; }
  if (fabs(r1.laser_error) > 1e-6 || fabs(r1.cavity_error) > 1e-3) { printf("FAIL: error should be ~0 at the reference\n"); fail++; }

  /* Step the slave peak: laser_error jumps, so P and D both act on scan 2 only. */
  build(500.0, 30, 1);
  stclProcessScan(buf, N);
  stcl_scan_result_t r2; stclGetLastResult(&r2);
  printf("step scan2 : las_err=%.6f las_int=%.6f las_mv=%.2f\n", r2.laser_error, r2.laser_integral, r2.laser_out_mv);
  if (!(r2.laser_error < -0.01f)) { printf("FAIL: expected a negative laser error after the step\n"); fail++; }
  stclProcessScan(buf, N);
  stcl_scan_result_t r3; stclGetLastResult(&r3);
  printf("hold scan3 : las_err=%.6f las_int=%.6f las_mv=%.2f (D term should vanish)\n",
         r3.laser_error, r3.laser_integral, r3.laser_out_mv);
  if (fabs(r3.laser_error - r2.laser_error) > 1e-6) { printf("FAIL: error moved without input\n"); fail++; }
  if (!(fabs(r3.laser_out_mv) < fabs(r2.laser_out_mv))) { printf("FAIL: derivative kick did not decay\n"); fail++; }

  /* A sub-millivolt command must reach the DAC unchanged, not cut to whole mV. */
  stcl_pi_gains_t small = { 1.0f, 0.01f, 20.0f, 0.0f, 0.0f };
  stclSetPiGains(&small);
  stclProcessScan(buf, N);
  stcl_scan_result_t rs; stclGetLastResult(&rs);
  printf("sub-mV     : las_mv=%.4f dac=%.4f, cav_mv=%.4f dac=%.4f\n",
         rs.laser_out_mv, dac_b_mv, rs.cavity_out_mv, dac_a_mv);
  if (!(fabs(rs.laser_out_mv) > 0.1f && fabs(rs.laser_out_mv) < 1.0f)) { printf("FAIL: test point is not sub-mV\n"); fail++; }
  if (dac_b_mv != rs.laser_out_mv || dac_a_mv != rs.cavity_out_mv) { printf("FAIL: DAC value differs from the reported output\n"); fail++; }

  /* Unlock: outputs park, integral and derivative memory clear. */
  stclSetLockEnable(false);
  stclProcessScan(buf, N);
  stcl_scan_result_t r4; stclGetLastResult(&r4);
  printf("unlocked   : lock=%u cav_mv=%.2f las_mv=%.2f int=%.3f/%.3f\n",
         r4.lock_enable, r4.cavity_out_mv, r4.laser_out_mv, r4.cavity_integral, r4.laser_integral);
  if (r4.lock_enable || r4.cavity_out_mv != 0.0f || r4.laser_out_mv != 0.0f ||
      r4.cavity_integral != 0.0f || r4.laser_integral != 0.0f) { printf("FAIL: unlock did not park\n"); fail++; }

  /* Missing down half: three peaks only, outputs held, points zero for 3..5. */
  build(0.0, 30, 0);
  stclProcessScan(buf, N);
  stcl_scan_result_t r5; stclGetLastResult(&r5);
  printf("up only    : peaks=0x%02X points=%u/%u/%u %u/%u/%u\n", r5.peaks_valid,
         r5.peak_points[0], r5.peak_points[1], r5.peak_points[2],
         r5.peak_points[3], r5.peak_points[4], r5.peak_points[5]);
  if (r5.peaks_valid != 0x07 || r5.peak_points[3] != 0) { printf("FAIL: half-scan handling\n"); fail++; }

  /* Noise floor above the low threshold: the walk cap must keep it bounded. */
  stclSetWaveformStreamEnabled(false);
  build(0.0, 250, 1);              /* floor 250 > low threshold 200 */
  struct timespec a, b;
  clock_gettime(CLOCK_MONOTONIC, &a);
  for (int i = 0; i < 20; i++) stclProcessScan(buf, N);
  clock_gettime(CLOCK_MONOTONIC, &b);
  double ms = ((double)(b.tv_sec - a.tv_sec) * 1e3 + (double)(b.tv_nsec - a.tv_nsec) / 1e6) / 20.0;
  stcl_scan_result_t r6; stclGetLastResult(&r6);
  printf("noisy floor: peaks=0x%02X points[0]=%u  %.3f ms/scan on this host\n",
         r6.peaks_valid, r6.peak_points[0], ms);
  if (r6.peak_points[0] > 2 * 833 + 1) { printf("FAIL: walk cap exceeded (%u)\n", r6.peak_points[0]); fail++; }
  if (r6.peaks_valid != 0x3F) { printf("FAIL: a noise floor above the LOW threshold must not hide peaks (0x%02X)\n", r6.peaks_valid); fail++; }
  if (ms > 5.0) { printf("FAIL: %.3f ms/scan is too slow even for a host\n", ms); fail++; }

  /* Non-divisible tiling: 1000 bins over 83334 samples must cover everything. */
  build(0.0, 30, 1);
  stclSetWaveformConfig(1000, 1);
  stclSetWaveformStreamEnabled(true);
  stclProcessScan(buf, N);
  uint16_t bins = 0; uint32_t seq = 0, spb = 0, smp = 0; uint8_t res = 0;
  const uint16_t *env = stclWaveformSnapshotGet(&bins, &seq, &spb, &smp, &res);
  printf("tiling     : requested 1000 -> bins=%u (multiple of 8) spb=%u scan=%u\n", bins, spb, smp);
  if (env == NULL || (bins % 8) != 0 || smp != N) { printf("FAIL: tiling header\n"); fail++; }
  int hi = 0; for (uint16_t i = 0; i < bins; i++) if (env[i] > 2000) hi++;
  printf("tiling     : %d bins above 2000\n", hi);
  if (hi < 6) { printf("FAIL: peaks lost in non-divisible tiling\n"); fail++; }

  printf(fail ? "\n%d CHECK(S) FAILED\n" : "\nALL CHECKS PASSED\n", fail);
  return fail ? 1 : 0;
}
