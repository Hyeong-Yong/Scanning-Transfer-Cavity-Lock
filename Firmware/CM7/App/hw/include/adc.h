#ifndef SRC_COMMON_HW_INCLUDE_ADC_H_
#define SRC_COMMON_HW_INCLUDE_ADC_H_

#ifdef __cplusplus
extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_ADC

#define ADC_RESOLUTION_BITS_12 12U
#define ADC_RESOLUTION_BITS_16 16U
#define ADC_SCAN_BUF_SIZE_MAX  HW_STCL_SCAN_BUF_SIZE

typedef struct
{
  uint8_t resolution_bits;
  uint8_t total_cycles_per_adc;
  uint16_t reserved;
  uint32_t scan_sample_count;
  uint32_t timer_period_ticks;
  uint32_t timer_kernel_hz;
  uint32_t pair_trigger_hz;
  uint32_t aggregate_sample_rate_hz;
  uint64_t pair_period_ps;
  uint64_t sample_period_ps;
} adc_acquisition_config_t;

/* ADC1(master)+ADC2(slave) dual-interleaved acquisition. Both modes retain a
 * ~10 ms full STCL scan and use native DMA double-buffer mode:
 *
 * 12 bit: (1.5 sample + 6.5 SAR) = 8 ADC clocks/converter, TIM2 /48,
 *         83,334 samples, 8.333333 MSPS aggregate, 120 ns/sample.
 * 16 bit: (1.5 sample + 8.5 SAR) = 10 ADC clocks/converter, TIM2 /60,
 *         66,668 samples, 6.666667 MSPS aggregate, 150 ns/sample.
 *
 * The multimode delay also changes (2.5 -> 3.5 ADC clocks) so the slave sample
 * remains exactly halfway between consecutive master samples. */
/* Loop-health counters shown by the UART CLI and by the UDP GET_DIAG command. */
typedef struct
{
  uint32_t overrun_count;
  uint32_t pending_drop_count;
  uint32_t deadline_miss_count;
  uint32_t process_last_cycles;
  uint32_t process_max_cycles;
} adc_diag_t;

bool adcInit(void);
bool adcIsInit(void);
void adcTask(void);
bool adcSetResolution(uint8_t resolution_bits);
uint8_t adcGetResolution(void);
uint32_t adcGetScanSampleCount(void);
uint64_t adcGetSampleTimePs(uint32_t sample_index);
void adcGetAcquisitionConfig(adc_acquisition_config_t *config);
void adcGetDiagnostics(adc_diag_t *diag);
bool adcSuspendForFlash(void);
bool adcResumeAfterFlash(void);

#endif

#ifdef __cplusplus
}
#endif

#endif
