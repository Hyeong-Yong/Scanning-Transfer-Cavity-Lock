/*
 * dac.h
 *
 * Internal DAC1 driver (STM32H747 DAC1, CH1=PA4, CH2=PA5).
 */
#ifndef SRC_COMMON_HW_INCLUDE_DAC_H_
#define SRC_COMMON_HW_INCLUDE_DAC_H_

#include "hw_def.h"

#ifdef _USE_HW_DAC

#define DAC_MAX_CH    HW_DAC_MAX_CH

void dacInit(void);
void dacWriteVoltage_A(int32_t millivolt);  // DAC1_OUT1 (PA4)  - Cavity PZT
void dacWriteVoltage_B(int32_t millivolt);  // DAC1_OUT2 (PA5)  - Slave laser current
void dacWriteVoltage_AB(int32_t millivolt);

#endif

#endif /* SRC_COMMON_HW_INCLUDE_DAC_H_ */
