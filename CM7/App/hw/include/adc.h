#ifndef SRC_COMMON_HW_INCLUDE_ADC_H_
#define SRC_COMMON_HW_INCLUDE_ADC_H_

#ifdef __cplusplus
 extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_ADC

/* ADC1(master)+ADC2(slave) dual-interleaved, 10 MSPS, TIM2-TRGO triggered, DMA1
 * circular capture of one full 10 ms scan period (100,000 samples). The peak
 * search / Lorentzian fit / PI algorithm lives in stcl.c -- this driver only owns
 * the hardware acquisition structure and the raw sample buffer. */
#define ADC_SCAN_BUF_SIZE    HW_STCL_SCAN_BUF_SIZE

bool adcInit(void);
bool adcIsInit(void);
const uint16_t *adcGetScanBuffer(void);

#endif

#ifdef __cplusplus
}
#endif

#endif /* SRC_COMMON_HW_INCLUDE_ADC_H_ */
