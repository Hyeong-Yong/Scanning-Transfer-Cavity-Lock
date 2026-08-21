#ifndef SRC_COMMON_HW_INCLUDE_ADC_H_
#define SRC_COMMON_HW_INCLUDE_ADC_H_

#ifdef __cplusplus
 extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_ADC

/* ADC1(master)+ADC2(slave) dual-interleaved, 10 MSPS, TIM2-TRGO triggered. DMA1
 * runs in hardware Double Buffer Mode across two ADC_SCAN_BUF_SIZE-sample
 * buffers (one full 10 ms scan period, 100,000 samples, each): DMA hardware
 * atomically alternates which buffer it fills, so the other one is always
 * safe to read while a scan is in progress. The peak search / Lorentzian fit /
 * PI algorithm lives in stcl.c -- this driver only owns the hardware
 * acquisition structure and the raw sample buffers. */
#define ADC_SCAN_BUF_SIZE    HW_STCL_SCAN_BUF_SIZE

bool adcInit(void);
bool adcIsInit(void);

#endif

#ifdef __cplusplus
}
#endif

#endif /* SRC_COMMON_HW_INCLUDE_ADC_H_ */
