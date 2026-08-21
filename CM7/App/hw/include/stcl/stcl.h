/*
 * stcl.h
 *
 * STCL (Scanning Transfer Cavity Lock) core algorithm:
 *   - fast peak search (stride + dynamic ROI) over one 10 ms scan (100,000 samples)
 *   - sub-sample peak timing via 9-point inverse-Lorentzian quadratic fit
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
} stcl_pi_gains_t;

typedef struct
{
  float cavity_ref;   // target absolute cavity position (sample ticks, ~ t_M1)
  float laser_ref;    // target R_final ratio
} stcl_reference_t;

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
  uint8_t  peaks_valid;   // bit0..2 = up M1/S/M2 found, bit3..5 = down M2/S/M1 found
  uint32_t scan_seq;
} stcl_scan_result_t;

bool stclInit(void);
void stclStart(void);

// Called once per finished 10 ms scan, from whichever of adc.c's
// HAL_ADC_ConvHalfCpltCallback()/HAL_ADC_ConvCpltCallback() just completed
// (the two halves of adc.c's ping-pong buffer alternate, but this still fires
// once every 10 ms either way).
void stclOnScanComplete(const uint16_t *buf, uint32_t len);

void stclSetLockEnable(bool enable);
bool stclGetLockEnable(void);

void stclSetPiGains(const stcl_pi_gains_t *gains);
void stclGetPiGains(stcl_pi_gains_t *gains);

void stclSetReference(const stcl_reference_t *ref);
void stclGetReference(stcl_reference_t *ref);

void stclSetDacMode(uint8_t mode);
uint8_t stclGetDacMode(void);

void stclSetThreshold(uint16_t threshold);
uint16_t stclGetThreshold(void);

// Copies out the most recently computed scan result. Returns false if no scan has
// completed yet.
bool stclGetLastResult(stcl_scan_result_t *out);

#endif

#ifdef __cplusplus
}
#endif

#endif /* SRC_COMMON_HW_INCLUDE_STCL_STCL_H_ */
