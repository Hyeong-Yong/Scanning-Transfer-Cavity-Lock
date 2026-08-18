#include "adc.h"

#ifdef _USE_HW_ADC
#include "cli.h"
#include "stcl.h"

extern ADC_HandleTypeDef hadc1;
extern ADC_HandleTypeDef hadc2;

/* 100,000 x uint16_t = 200,000 bytes, aliased in memory as 50,000 packed 32-bit
 * dual-interleaved words (bits[15:0]=older sample, bits[31:16]=next sample) --
 * a uint16_t view therefore already reads back in correct temporal order.
 * Placed in the .dma_buffer section (AXI SRAM / D1, see linker script) because it
 * does not fit the 64K .non_cache region; cache is invalidated manually below. */
__attribute__((section(".dma_buffer"), aligned(32)))
static uint16_t adc_dma_buffer[ADC_SCAN_BUF_SIZE];

static bool is_init = false;

#ifdef _USE_HW_CLI
static void cliADC(cli_args_t *args);
#endif

bool adcInit(void)
{
  bool ret = true;

  if (HAL_ADCEx_Calibration_Start(&hadc1, ADC_CALIB_OFFSET_LINEARITY, ADC_SINGLE_ENDED) != HAL_OK)
  {
    ret = false;
  }
  if (HAL_ADCEx_Calibration_Start(&hadc2, ADC_CALIB_OFFSET_LINEARITY, ADC_SINGLE_ENDED) != HAL_OK)
  {
    ret = false;
  }

  /* Dual-interleaved mode requires the multimode DMA start API on the master
   * (ADC1): it binds DMA to the ADCx common CDR register (packed ADC1+ADC2
   * samples) and enables both converters internally. Plain HAL_ADC_Start_DMA()
   * would instead bind DMA to ADC1's own DR, silently dropping ADC2's samples.
   * Nothing actually converts until TIM2 (the hardware trigger) is started via
   * timStart(). */
  if (HAL_ADCEx_MultiModeStart_DMA(&hadc1, (uint32_t *)adc_dma_buffer, ADC_SCAN_BUF_SIZE / 2) != HAL_OK)
  {
    ret = false;
  }

  is_init = ret;

  logPrintf("[%s] adcInit()\n", is_init ? "OK" : "NO");

#ifdef _USE_HW_CLI
  cliAdd("adc", cliADC);
#endif

  return ret;
}

bool adcIsInit(void)
{
  return is_init;
}

const uint16_t *adcGetScanBuffer(void)
{
  return (const uint16_t *)adc_dma_buffer;
}

void HAL_ADC_ConvCpltCallback(ADC_HandleTypeDef *hadc)
{
  if (hadc->Instance == ADC1)
  {
    SCB_InvalidateDCache_by_Addr((uint32_t *)adc_dma_buffer, sizeof(adc_dma_buffer));
    stclOnScanComplete(adc_dma_buffer, ADC_SCAN_BUF_SIZE);
  }
}

#ifdef _USE_HW_CLI
void cliADC(cli_args_t *args)
{
  UNUSED(args);
  cliPrintf("adc init : %s\n", is_init ? "OK" : "NO");
}
#endif

#endif
