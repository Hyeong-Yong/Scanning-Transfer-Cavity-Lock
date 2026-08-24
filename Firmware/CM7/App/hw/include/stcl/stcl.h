/*
 * stcl.h
 *
 * STCL (Scanning Transfer Cavity Lock) core algorithm:
 *   - fast peak search over one 10 ms scan (83,334 samples, 41,667 packed words)
 *   - sub-sample peak timing via configurable inverse-Lorentzian quadratic fit
 *   - up/down-scan ratio averaging for slave-laser drift compensation
 *   - position-form PI feedback (cavity PZT + slave laser current) with anti-windup
 *
 * See CM7/prompts.md sections 3.2-3.4 for the algorithm spec and
 * CM7/example/ for the reference Arduino implementation and paper
 * (Subhankar et al., "Microcontroller based scanning transfer cavity lock for
 * long-term laser stabilization", arXiv:1810.07256).
 */
#ifndef SRC_COMMON_HW_INCLUDE_STCL_STCL_H_
#define SRC_COMMON_HW_INCLUDE_STCL_STCL_H_

#ifdef __cplusplus
extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_STCL

enum
{
  STCL_DAC_MODE_INTERNAL      = 0,  // internal DAC1 (dac.c), 0..3.3V unipolar
  STCL_DAC_MODE_EXTERNAL_8562 = 1,  // external SPI DAC8562 (dac8562.c), +-10V via op-amp stage
};

enum
{
  STCL_CH_CAVITY = 0,  // Cavity PZT
  STCL_CH_LASER  = 1,  // Slave laser current
};

typedef struct
{
  float cavity_kp;
  float cavity_ki;
  float laser_kp;
  float laser_ki;
  /* Derivative term on the laser (ratio) error only, matching the LabVIEW
   * front panel of the reference instrument. The scan period is fixed at
   * 10 ms, so dt is folded into the gain instead of being divided out. */
  float laser_kd;
} stcl_pi_gains_t;

typedef struct
{
  float cavity_ref;   // target absolute cavity position (sample ticks, ~ t_M1)
  float laser_ref;    // target R_final ratio
} stcl_reference_t;

/* All user-tunable values persisted in the reserved internal-flash sector.
 * Runtime-only state (lock enable, PI integrators and scan results) is
 * deliberately excluded so every boot begins with both outputs safely off. */
typedef struct
{
  uint32_t stride;
  uint32_t roi_half_width;
  uint32_t fit_half_width;
  uint16_t threshold_12bit;         // peak-detect (high) threshold
  uint16_t threshold_16bit;
  uint16_t threshold_low_12bit;     // peak-edge (low) threshold, hysteresis
  uint16_t threshold_low_16bit;
  uint8_t  dac_mode;
  uint8_t  reference_valid;
  uint8_t  adc_resolution_bits;
  uint8_t  reserved;
  uint16_t waveform_bins;
  uint16_t waveform_interval_scans;
  stcl_pi_gains_t gains;
  stcl_reference_t reference;
} stcl_settings_t;

typedef struct
{
  uint8_t  active;
  uint8_t  reference_valid;
  uint8_t  settings_dirty;     // RAM settings changed since last successful save/load
  uint8_t  loaded_from_flash;  // a valid record was loaded, or a later save succeeded
  uint8_t  last_save_ok;       // most recent load/save validation succeeded
  uint8_t  reserved;
  uint16_t samples_collected;
  uint16_t target_samples;
  uint16_t samples_averaged;
  uint32_t completion_seq;
} stcl_reference_capture_status_t;

typedef struct
{
  float    t_m1_up;
  float    t_s_up;
  float    t_m2_up;
  float    t_m1_dn;
  float    t_s_dn;
  float    t_m2_dn;
  float    r_up;
  float    r_dn;
  float    r_final;
  float    cavity_out_mv;
  float    laser_out_mv;
  uint8_t  lock_enable;
  /* bit0..2 = up M1/S/M2, bit3..5 = down M1/S/M2. The down half is searched in
   * time order (M2, S, M1) but reordered here, so every array and bit field in
   * this struct and on the wire uses the same M1, S, M2 order per half. */
  uint8_t  peaks_valid;
  uint32_t scan_seq;
  float    cavity_pos;    // M1 down-scan mirrored into up-scan coordinates, then averaged
  /* Everything above this line is frozen: stcl_uart.c copies the leading 11
   * floats out of this struct directly and static-asserts their offset. New
   * fields are appended below. */
  float    cavity_error;      // cavity_ref - cavity_pos, sample ticks
  float    laser_error;       // laser_target - r_final (target includes compensation)
  float    cavity_integral;   // live anti-windup accumulators, for PI tuning on the PC
  float    laser_integral;
  uint16_t peak_points[6];    // samples above the low threshold per peak, same order
  uint16_t reserved_u16;
} stcl_scan_result_t;

bool stclInit(void);
void stclTask(void);

// Called by adcTask() in main-loop context for each completed 10.00008 ms scan.
// The supplied DMA buffer remains safe only until hardware switches back to it.
void stclProcessScan(const uint16_t *buf, uint32_t len);

bool stclSetLockEnable(bool enable);
bool stclGetLockEnable(void);

bool stclSetPiGains(const stcl_pi_gains_t *gains);
void stclGetPiGains(stcl_pi_gains_t *gains);

bool stclSetReference(const stcl_reference_t *ref);
void stclGetReference(stcl_reference_t *ref);
bool stclIsReferenceValid(void);

bool stclStartReferenceCapture(void);  // averages 10 fully valid scans
void stclCancelReferenceCapture(void);
void stclGetReferenceCaptureStatus(stcl_reference_capture_status_t *status);

bool stclSetDacMode(uint8_t mode);
uint8_t stclGetDacMode(void);

bool stclSetThreshold(uint16_t threshold);
uint16_t stclGetThreshold(void);
void stclGetThresholds(uint16_t *threshold_12bit, uint16_t *threshold_16bit);

/* High/low pair in the active ADC-resolution code space. The high threshold
 * arms a peak candidate; the low threshold bounds the peak and defines the
 * per-peak sample count reported to the PC. Requires 1 <= low < high. */
bool stclSetThresholdPair(uint16_t threshold_high, uint16_t threshold_low);
uint16_t stclGetThresholdLow(void);
void stclGetThresholdsLow(uint16_t *low_12bit, uint16_t *low_16bit);

/* Display-envelope waveform for the PC chart. stclProcessScan() reduces the
 * live DMA buffer to max-envelope bins while the buffer is still valid; the UDP
 * layer then ships the snapshot in chunks over the following main-loop passes. */
bool stclSetWaveformConfig(uint16_t bins, uint16_t interval_scans);
void stclGetWaveformConfig(uint16_t *bins, uint16_t *interval_scans);
void stclSetWaveformStreamEnabled(bool enable);
bool stclGetWaveformStreamEnabled(void);
void stclRequestWaveformOnce(void);
bool stclWaveformSnapshotReady(void);
const uint16_t *stclWaveformSnapshotGet(uint16_t *bin_count, uint32_t *scan_seq,
                                        uint32_t *samples_per_bin,
                                        uint32_t *scan_samples,
                                        uint8_t *resolution_bits);
void stclWaveformSnapshotRelease(void);
uint32_t stclGetScanSeq(void);

bool stclSetPeakSearchConfig(uint32_t stride, uint32_t roi_half_width,
                             uint32_t fit_half_width);
void stclGetPeakSearchConfig(uint32_t *stride, uint32_t *roi_half_width,
                             uint32_t *fit_half_width);

bool stclSaveSettings(void);
bool stclReloadSettings(void);
bool stclRestoreDefaultSettings(void);
bool stclIsSettingsDirty(void);

/* ADC mode is part of the persisted STCL acquisition model. adcInit() reads
 * the configured boot mode; adcSetResolution() calls the notification after a
 * successful live reconfiguration. */
uint8_t stclGetConfiguredAdcResolution(void);
void stclOnAdcModeChanged(uint8_t old_bits, uint8_t new_bits,
                          uint32_t new_scan_sample_count);

// Copies out the most recently computed scan result. Returns false if no scan has
// completed yet.
bool stclGetLastResult(stcl_scan_result_t *out);

#endif

#ifdef __cplusplus
}
#endif

#endif /* SRC_COMMON_HW_INCLUDE_STCL_STCL_H_ */
