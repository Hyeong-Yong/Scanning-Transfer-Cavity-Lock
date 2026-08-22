#ifndef SRC_COMMON_HW_INCLUDE_ADC_H_
#define SRC_COMMON_HW_INCLUDE_ADC_H_

#ifdef __cplusplus
 extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_ADC

/* ADC1(master)+ADC2(slave) dual-interleaved, 8.333 MSPS, TIM2-TRGO triggered. DMA1
 * runs in hardware Double Buffer Mode across two ADC_SCAN_BUF_SIZE-sample
 * buffers. Each buffer contains 83,334 samples (41,667 packed DMA words), or
 * 10.00008 ms. DMA hardware atomically alternates which buffer it fills, so the
 * other one is safe to read until DMA switches back to it 10.00008 ms later.
 * The DMA ISR only publishes the completed buffer index; adcTask() performs
 * cache maintenance and the STCL algorithm from the main loop. */
#define ADC_SCAN_BUF_SIZE    HW_STCL_SCAN_BUF_SIZE

/* Current acquisition timing:
 * - ADC source clock: PLL3R = 66.667 MHz
 * - Rev.V: asynchronous /1 then silicon fixed /2; Rev.Y: asynchronous /2
 * - effective ADC analog clock on either revision: 33.333 MHz (30 ns/clock)
 * - 12-bit conversion: sampling 1.5 clocks + processing 6.5 clocks = 8 clocks
 * - ADC1/ADC2 sampling phase offset: 1.5 sampling + 2.5 delay = 4 clocks = 120 ns
 *   (HAL's 2CYCLES value maps to LL's actual 2.5-cycle delay, including 0.5)
 * - TIM2 kernel: 200 MHz because TIMPRE=0 and APB1 divider=/2 selects HCLK
 * - TIM2 pair trigger: 200 MHz / 48 = 4.166667 MHz (240 ns/pair)
 * Each accepted trigger produces one ADC1/ADC2 pair: 8.333333 MSPS aggregate
 * with a uniform 120 ns interval between consecutive samples. */
#define ADC_EFFECTIVE_SAMPLE_RATE_HZ  8333333UL
#define ADC_SAMPLE_PAIR_PERIOD_PS      240000UL
#define ADC_INTERLEAVE_OFFSET_PS       120000UL

#if ADC_SAMPLE_PAIR_PERIOD_PS != (2UL * ADC_INTERLEAVE_OFFSET_PS)
#error "Dual-interleaved samples must be uniformly spaced within each TIM2 pair"
#endif

bool adcInit(void);
bool adcIsInit(void);
void adcTask(void);

#endif

#ifdef __cplusplus
}
#endif

#endif /* SRC_COMMON_HW_INCLUDE_ADC_H_ */
