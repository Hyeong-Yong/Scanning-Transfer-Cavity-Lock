#include "adc.h"

#ifdef _USE_HW_ADC
#include "cli.h"
#include "stcl.h"

extern ADC_HandleTypeDef hadc1;
extern ADC_HandleTypeDef hadc2;
extern DMA_HandleTypeDef hdma_adc1;

/* True double (ping-pong) buffering via the DMA stream's native Double Buffer
 * Mode (DBM): two separate ADC_SCAN_BUF_SIZE-sample buffers, each its own full
 * DMA target (M0AR/M1AR). Hardware atomically swaps the active target the
 * instant one buffer's transfer completes -- no software gap.
 *
 * HAL_ADCEx_MultiModeStart_DMA() cannot be used for this: it always clears the
 * DBM bit internally (see DMA_SetConfig() in stm32h7xx_hal_dma.c). Instead:
 *  - HAL_ADC_Start() is dual-mode aware on its own (no DMA involved): called
 *    on the slave (hadc2) it only enables the ADC; called on the master
 *    (hadc1) it also arms the hardware-triggered regular conversion. This
 *    reproduces exactly what HAL_ADCEx_MultiModeStart_DMA() would have done
 *    on the ADC side.
 *  - HAL_DMAEx_MultiBufferStart_IT() arms the DMA side directly, reading from
 *    the ADC common CDR register (packed ADC1+ADC2 dual-interleaved data)
 *    into the two buffers.
 *
 * HAL's DBM callbacks identify the memory target whose transfer completed:
 * XferCpltCallback is M0 and XferM1CpltCallback is M1. The callbacks only
 * publish that target index and return. adcTask() performs all cache work,
 * peak processing, PI calculation and DAC output later in main-loop context. */
#define ADC_DMA_WORDS   (ADC_SCAN_BUF_SIZE / 2)   /* one scan, in 32-bit CDR words */
#define ADC_BUFFER_M0   0U
#define ADC_BUFFER_M1   1U
#define ADC_BUFFER_NONE 0xFFU

__attribute__((section(".dma_buffer"), aligned(32)))
static uint16_t adc_buf_0[ADC_SCAN_BUF_SIZE];
__attribute__((section(".dma_buffer"), aligned(32)))
static uint16_t adc_buf_1[ADC_SCAN_BUF_SIZE];

static bool is_init = false;

/* CLI debug capture: a short snapshot of raw samples from the start of one
 * scan, for eyeballing over the terminal -- printing all 83,334 samples per
 * scan would be useless to read. Runs alongside the normal stcl pipeline
 * without disturbing it. */
#define ADC_DEBUG_SAMPLE_COUNT   100

static volatile bool debug_capture_armed = false;
static volatile bool debug_data_ready    = false;
static uint16_t       debug_snapshot[ADC_DEBUG_SAMPLE_COUNT];
static volatile uint32_t adc_overrun_count = 0;

/* DMA ISR -> main-loop handoff. A completed DBM target is safe only while DMA
 * fills the other target (10.00008 ms). If main has not claimed the previous
 * target by the next callback, it is no longer safe and is replaced here. */
static volatile uint8_t  adc_ready_buffer = ADC_BUFFER_NONE;
static volatile uint8_t  adc_processing_buffer = ADC_BUFFER_NONE;
static volatile uint32_t adc_pending_drop_count = 0;
static volatile uint32_t adc_deadline_miss_count = 0;
static uint32_t          adc_process_last_cycles = 0;
static uint32_t          adc_process_max_cycles = 0;

#ifdef _USE_HW_CLI
static void cliADC(cli_args_t *args);

static void cliADCPrintHelp(void)
{
  cliPrintf("adc run      - print raw samples with their time axis\n");
  cliPrintf("adc status   - show ADC initialization status\n");
}

static uint64_t adcDebugSampleTimePs(uint32_t sample_index)
{
  uint64_t time_ps = ((uint64_t)(sample_index / 2UL)) * ADC_SAMPLE_PAIR_PERIOD_PS;

  if ((sample_index & 1UL) != 0UL)
  {
    time_ps += ADC_INTERLEAVE_OFFSET_PS;
  }

  return time_ps;
}

static uint32_t adcTim2KernelClockHz(void)
{
  uint32_t hclk_hz = HAL_RCC_GetHCLKFreq();
  uint32_t pclk1_hz = HAL_RCC_GetPCLK1Freq();
  uint32_t apb1_div = READ_BIT(RCC->D2CFGR, RCC_D2CFGR_D2PPRE1);

  if (READ_BIT(RCC->CFGR, RCC_CFGR_TIMPRE) == 0UL)
  {
    return ((apb1_div == RCC_APB1_DIV1) || (apb1_div == RCC_APB1_DIV2))
           ? hclk_hz : (2UL * pclk1_hz);
  }

  return ((apb1_div == RCC_APB1_DIV1) ||
          (apb1_div == RCC_APB1_DIV2) ||
          (apb1_div == RCC_APB1_DIV4))
         ? hclk_hz : (4UL * pclk1_hz);
}

static uint32_t adcProgrammableClockDivider(void)
{
  switch (hadc1.Init.ClockPrescaler)
  {
    case ADC_CLOCK_ASYNC_DIV1: return 1UL;
    case ADC_CLOCK_ASYNC_DIV2: return 2UL;
    case ADC_CLOCK_ASYNC_DIV4: return 4UL;
    case ADC_CLOCK_ASYNC_DIV6: return 6UL;
    case ADC_CLOCK_ASYNC_DIV8: return 8UL;
    default: return 0UL;
  }
}

static uint32_t adcSiliconFixedDivider(void)
{
  return (HAL_GetREVID() <= REV_ID_Y) ? 1UL : 2UL;
}
#endif

static void adcProcessBuffer(uint16_t *buf)
{
  SCB_InvalidateDCache_by_Addr((uint32_t *)buf, ADC_SCAN_BUF_SIZE * sizeof(uint16_t));

  if (debug_capture_armed)
  {
    memcpy(debug_snapshot, buf, sizeof(debug_snapshot));
    debug_capture_armed = false;
    debug_data_ready = true;
  }

  stclProcessScan(buf, ADC_SCAN_BUF_SIZE);
}

/* Called only from DMA1_Stream1_IRQn. Keep this bounded and non-blocking. */
static void adcPublishCompletedBuffer(uint8_t buffer_index)
{
  /* If DMA has just switched back to the buffer still being processed, the
   * main-loop work exceeded its one-buffer (10 ms) deadline. */
  if ((adc_processing_buffer != ADC_BUFFER_NONE) &&
      (adc_processing_buffer != buffer_index))
  {
    adc_deadline_miss_count++;
  }

  /* Only the most recently completed target is safe. At this point an older
   * unclaimed target is becoming active again, so discard its notification. */
  if (adc_ready_buffer != ADC_BUFFER_NONE)
  {
    adc_pending_drop_count++;
  }

  __DMB();
  adc_ready_buffer = buffer_index;
}

/* DMA memory target M0 (adc_buf_0) completed. */
static void adcDmaM0Cplt(DMA_HandleTypeDef *hdma)
{
  UNUSED(hdma);
  adcPublishCompletedBuffer(ADC_BUFFER_M0);
}

/* DMA memory target M1 (adc_buf_1) completed. */
static void adcDmaM1Cplt(DMA_HandleTypeDef *hdma)
{
  UNUSED(hdma);
  adcPublishCompletedBuffer(ADC_BUFFER_M1);
}

bool adcInit(void)
{
  bool ret = true;

  /* DWT gives cycle-accurate main-loop processing time for `adc status`. */
  CoreDebug->DEMCR |= CoreDebug_DEMCR_TRCENA_Msk;
  DWT->CYCCNT = 0UL;
  DWT->CTRL |= DWT_CTRL_CYCCNTENA_Msk;

  if (HAL_ADCEx_Calibration_Start(&hadc1, ADC_CALIB_OFFSET_LINEARITY, ADC_SINGLE_ENDED) != HAL_OK)
  {
    ret = false;
  }
  if (HAL_ADCEx_Calibration_Start(&hadc2, ADC_CALIB_OFFSET_LINEARITY, ADC_SINGLE_ENDED) != HAL_OK)
  {
    ret = false;
  }

  /* Enable both converters and arm the master's hardware-triggered regular
   * conversion; HAL_ADC_Start() handles the master/slave split correctly on
   * its own for dual-interleaved mode (see file header comment). Nothing
   * actually converts until TIM2 (the hardware trigger) is started via
   * timStart(). */
  if (HAL_ADC_Start(&hadc2) != HAL_OK)
  {
    ret = false;
  }
  if (HAL_ADC_Start(&hadc1) != HAL_OK)
  {
    ret = false;
  }
  __HAL_ADC_ENABLE_IT(&hadc1, ADC_IT_OVR);
  __HAL_ADC_ENABLE_IT(&hadc2, ADC_IT_OVR);

  hdma_adc1.XferCpltCallback       = adcDmaM0Cplt;
  hdma_adc1.XferM1CpltCallback     = adcDmaM1Cplt;
  hdma_adc1.XferHalfCpltCallback   = NULL;
  hdma_adc1.XferM1HalfCpltCallback = NULL;

  if (HAL_DMAEx_MultiBufferStart_IT(&hdma_adc1, (uint32_t)&ADC12_COMMON->CDR,
                                     (uint32_t)adc_buf_0, (uint32_t)adc_buf_1,
                                     ADC_DMA_WORDS) != HAL_OK)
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

void adcTask(void)
{
  uint8_t buffer_index;
  uint32_t primask;
  uint32_t start_cycles;
  uint32_t end_cycles;

  /* Atomically claim the one completed target published by the DMA ISR. */
  primask = __get_PRIMASK();
  __disable_irq();
  buffer_index = adc_ready_buffer;
  if (buffer_index != ADC_BUFFER_NONE)
  {
    adc_ready_buffer = ADC_BUFFER_NONE;
    adc_processing_buffer = buffer_index;
  }
  __set_PRIMASK(primask);

  if (buffer_index == ADC_BUFFER_NONE)
  {
    return;
  }

  start_cycles = DWT->CYCCNT;
  adcProcessBuffer((buffer_index == ADC_BUFFER_M0) ? adc_buf_0 : adc_buf_1);
  end_cycles = DWT->CYCCNT;

  /* Release the DBM target as soon as all reads are finished. Keeping the
   * processing marker set while updating diagnostics could otherwise report a
   * deadline miss in the few cycles between the algorithm and this store. */
  primask = __get_PRIMASK();
  __disable_irq();
  adc_processing_buffer = ADC_BUFFER_NONE;
  __set_PRIMASK(primask);

  adc_process_last_cycles = end_cycles - start_cycles;
  if (adc_process_last_cycles > adc_process_max_cycles)
  {
    adc_process_max_cycles = adc_process_last_cycles;
  }
}

void HAL_ADC_ErrorCallback(ADC_HandleTypeDef *hadc)
{
  if (((hadc == &hadc1) || (hadc == &hadc2)) &&
      ((hadc->ErrorCode & HAL_ADC_ERROR_OVR) != 0UL))
  {
    adc_overrun_count++;
  }
}

#ifdef _USE_HW_CLI
void cliADC(cli_args_t *args)
{
  bool ret = true;

  if (args->argc == 1 && args->isStr(0, "run") == true)
  {
    cliPrintf("ADC test: first %d raw samples, %lu.%03lu MSPS (120 ns/sample) (Ctrl+C to stop)\n",
              ADC_DEBUG_SAMPLE_COUNT,
              (unsigned long)(ADC_EFFECTIVE_SAMPLE_RATE_HZ / 1000000UL),
              (unsigned long)((ADC_EFFECTIVE_SAMPLE_RATE_HZ % 1000000UL) / 1000UL));

    while (cliKeepLoop())
    {
      adcTask();
      debug_data_ready = false;
      debug_capture_armed = true;

      uint32_t pre_time = millis();
      while (!debug_data_ready && (millis() - pre_time < 100))
      {
        adcTask();
      }

      if (debug_data_ready)
      {
        cliPrintf("-------------------------\n");
        for (int i = 0; i < ADC_DEBUG_SAMPLE_COUNT; i++)
        {
          uint64_t sample_time_ps = adcDebugSampleTimePs((uint32_t)i);
          cliPrintf("%5lu.%03lu   %u\n",
                    (unsigned long)(sample_time_ps / 1000ULL),
                    (unsigned long)(sample_time_ps % 1000ULL),
                    debug_snapshot[i]);
          adcTask();
        }
      }
      else
      {
        debug_capture_armed = false;
        cliPrintf("ADC capture timeout -- is the scan trigger running?\n");
      }

      pre_time = millis();
      while ((millis() - pre_time < 500) && cliKeepLoop())
      {
        adcTask();
      }
    }
  }
  else if (args->argc == 1 && args->isStr(0, "status") == true)
  {
    uint32_t tim2_clk_hz = adcTim2KernelClockHz();
    uint32_t pair_rate_hz = tim2_clk_hz /
                            ((TIM2->PSC + 1UL) * (TIM2->ARR + 1UL));
    uint32_t adc_src_hz = HAL_RCCEx_GetPeriphCLKFreq(RCC_PERIPHCLK_ADC);
    uint32_t adc_prog_div = adcProgrammableClockDivider();
    uint32_t adc_fixed_div = adcSiliconFixedDivider();
    uint32_t adc_actual_hz = (adc_prog_div == 0UL) ? 0UL :
                             adc_src_hz / adc_prog_div / adc_fixed_div;

    cliPrintf("adc init : %s\n", is_init ? "OK" : "NO");
    cliPrintf("silicon revision  : 0x%04lX (%s fixed /2)\n",
              (unsigned long)HAL_GetREVID(),
              (adc_fixed_div == 2UL) ? "with" : "without");
    cliPrintf("ADC source/actual : %lu / %lu Hz (programmable /%lu, fixed /%lu)\n",
              (unsigned long)adc_src_hz,
              (unsigned long)adc_actual_hz,
              (unsigned long)adc_prog_div,
              (unsigned long)adc_fixed_div);
    cliPrintf("TIM2 kernel/pair  : %lu / %lu Hz (PSC=%lu ARR=%lu)\n",
              (unsigned long)tim2_clk_hz,
              (unsigned long)pair_rate_hz,
              (unsigned long)TIM2->PSC,
              (unsigned long)TIM2->ARR);
    cliPrintf("aggregate/time   : %lu Hz / 120.000 ns\n",
              (unsigned long)(pair_rate_hz * 2UL));
    cliPrintf("ADC overrun      : %lu\n", (unsigned long)adc_overrun_count);
    cliPrintf("main drops/deadline: %lu / %lu\n",
              (unsigned long)adc_pending_drop_count,
              (unsigned long)adc_deadline_miss_count);
    cliPrintf("main process us  : last=%lu max=%lu (budget=10000)\n",
              (unsigned long)(adc_process_last_cycles / (SystemCoreClock / 1000000UL)),
              (unsigned long)(adc_process_max_cycles / (SystemCoreClock / 1000000UL)));
    cliPrintf("ADC12 CCR        : 0x%08lX\n", (unsigned long)ADC12_COMMON->CCR);
  }
  else if (args->argc == 0)
  {
    cliADCPrintHelp();
  }
  else
  {
    ret = false;
  }

  if (ret == false)
  {
    cliADCPrintHelp();
  }
}
#endif

#endif
