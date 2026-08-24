#include "adc.h"

#ifdef _USE_HW_ADC
#include "cli.h"
#include "stcl.h"
#include "tim.h"

extern ADC_HandleTypeDef hadc1;
extern ADC_HandleTypeDef hadc2;
extern DMA_HandleTypeDef hdma_adc1;

#define ADC_BUFFER_M0   0U
#define ADC_BUFFER_M1   1U
#define ADC_BUFFER_NONE 0xFFU
#define ADC_DEBUG_SAMPLE_COUNT 100U

typedef struct
{
  uint8_t bits;
  uint8_t total_cycles;
  uint32_t hal_resolution;
  uint32_t two_sampling_delay;
  uint32_t scan_samples;
} adc_mode_t;

/* LL/HAL delay names omit the fixed half clock. The actual delays are 2.5 and
 * 3.5 clocks. With the 1.5-clock sampling phase these place ADC2 at 4/5 clocks
 * respectively: exactly half of the 8/10-clock converter period. */
static const adc_mode_t g_modes[] =
{
  { ADC_RESOLUTION_BITS_12, 8U,  ADC_RESOLUTION_12B,
    ADC_TWOSAMPLINGDELAY_2CYCLES, HW_STCL_SCAN_BUF_SIZE_12BIT },
  { ADC_RESOLUTION_BITS_16, 10U, ADC_RESOLUTION_16B,
    ADC_TWOSAMPLINGDELAY_3CYCLES, HW_STCL_SCAN_BUF_SIZE_16BIT },
};

__attribute__((section(".dma_buffer"), aligned(32)))
static uint16_t adc_buf_0[ADC_SCAN_BUF_SIZE_MAX];
__attribute__((section(".dma_buffer"), aligned(32)))
static uint16_t adc_buf_1[ADC_SCAN_BUF_SIZE_MAX];

static const adc_mode_t *g_mode = &g_modes[0];
static bool g_init = false;
static bool g_timer_started = false;
static bool g_flash_suspended = false;

static volatile bool debug_capture_armed = false;
static volatile bool debug_data_ready = false;
static uint16_t debug_snapshot[ADC_DEBUG_SAMPLE_COUNT];
static volatile uint32_t adc_overrun_count = 0U;

static volatile uint8_t adc_ready_buffer = ADC_BUFFER_NONE;
static volatile uint8_t adc_processing_buffer = ADC_BUFFER_NONE;
static volatile uint32_t adc_pending_drop_count = 0U;
static volatile uint32_t adc_deadline_miss_count = 0U;
static uint32_t adc_process_last_cycles = 0U;
static uint32_t adc_process_max_cycles = 0U;

static void adcDmaM0Cplt(DMA_HandleTypeDef *hdma);
static void adcDmaM1Cplt(DMA_HandleTypeDef *hdma);

#ifdef _USE_HW_CLI
static void cliADC(cli_args_t *args);
#endif

static const adc_mode_t *adcFindMode(uint8_t bits)
{
  for (uint32_t i = 0U; i < sizeof(g_modes) / sizeof(g_modes[0]); i++)
  {
    if (g_modes[i].bits == bits)
    {
      return &g_modes[i];
    }
  }
  return NULL;
}

static uint32_t adcTim2KernelClockHz(void)
{
  uint32_t hclk_hz = HAL_RCC_GetHCLKFreq();
  uint32_t pclk1_hz = HAL_RCC_GetPCLK1Freq();
  uint32_t apb1_div = READ_BIT(RCC->D2CFGR, RCC_D2CFGR_D2PPRE1);

  if (READ_BIT(RCC->CFGR, RCC_CFGR_TIMPRE) == 0UL)
  {
    return ((apb1_div == RCC_APB1_DIV1) || (apb1_div == RCC_APB1_DIV2)) ?
           hclk_hz : (2UL * pclk1_hz);
  }
  return ((apb1_div == RCC_APB1_DIV1) || (apb1_div == RCC_APB1_DIV2) ||
          (apb1_div == RCC_APB1_DIV4)) ? hclk_hz : (4UL * pclk1_hz);
}

static uint32_t adcProgrammableClockDivider(void)
{
  switch (hadc1.Init.ClockPrescaler)
  {
    case ADC_CLOCK_ASYNC_DIV1: return 1U;
    case ADC_CLOCK_ASYNC_DIV2: return 2U;
    case ADC_CLOCK_ASYNC_DIV4: return 4U;
    case ADC_CLOCK_ASYNC_DIV6: return 6U;
    case ADC_CLOCK_ASYNC_DIV8: return 8U;
    default: return 0U;
  }
}

static uint32_t adcSiliconFixedDivider(void)
{
  return (HAL_GetREVID() <= REV_ID_Y) ? 1U : 2U;
}

static uint32_t adcActualClockHz(void)
{
  uint32_t source_hz = HAL_RCCEx_GetPeriphCLKFreq(RCC_PERIPHCLK_ADC);
  uint32_t divider = adcProgrammableClockDivider() * adcSiliconFixedDivider();
  return divider == 0U ? 0U : source_hz / divider;
}

static uint32_t adcCalculateTimerTicks(const adc_mode_t *mode)
{
  uint32_t adc_hz = adcActualClockHz();
  uint32_t tim_hz = adcTim2KernelClockHz();
  if (mode == NULL || adc_hz == 0U || tim_hz == 0U)
  {
    return 0U;
  }
  uint64_t numerator = (uint64_t)tim_hz * mode->total_cycles;
  return (uint32_t)((numerator + (adc_hz / 2U)) / adc_hz);
}

void adcGetAcquisitionConfig(adc_acquisition_config_t *config)
{
  if (config == NULL)
  {
    return;
  }

  memset(config, 0, sizeof(*config));
  config->resolution_bits = g_mode->bits;
  config->total_cycles_per_adc = g_mode->total_cycles;
  config->scan_sample_count = g_mode->scan_samples;
  config->timer_period_ticks = TIM2->ARR + 1U;
  config->timer_kernel_hz = adcTim2KernelClockHz();
  uint64_t divider = (uint64_t)(TIM2->PSC + 1U) * (TIM2->ARR + 1U);
  if (divider != 0U && config->timer_kernel_hz != 0U)
  {
    config->pair_trigger_hz =
        (uint32_t)(((uint64_t)config->timer_kernel_hz + divider / 2U) / divider);
    config->aggregate_sample_rate_hz =
        (uint32_t)(((uint64_t)config->timer_kernel_hz * 2U + divider / 2U) /
                   divider);
    config->pair_period_ps = (divider * 1000000000000ULL +
                              config->timer_kernel_hz / 2U) /
                             config->timer_kernel_hz;
    config->sample_period_ps = config->pair_period_ps / 2U;
  }
}

uint64_t adcGetSampleTimePs(uint32_t sample_index)
{
  adc_acquisition_config_t config;
  adcGetAcquisitionConfig(&config);
  return (uint64_t)(sample_index / 2U) * config.pair_period_ps +
         ((sample_index & 1U) ? config.sample_period_ps : 0U);
}

uint8_t adcGetResolution(void)
{
  return g_mode->bits;
}

uint32_t adcGetScanSampleCount(void)
{
  return g_mode->scan_samples;
}

static void adcResetHandoff(void)
{
  uint32_t primask = __get_PRIMASK();
  __disable_irq();
  adc_ready_buffer = ADC_BUFFER_NONE;
  adc_processing_buffer = ADC_BUFFER_NONE;
  debug_capture_armed = false;
  debug_data_ready = false;
  __set_PRIMASK(primask);
}

static bool adcStopHardware(void)
{
  bool ret = true;
  ret = timStop() && ret;
  g_timer_started = false;
  if (hdma_adc1.State == HAL_DMA_STATE_BUSY)
  {
    ret = (HAL_DMA_Abort(&hdma_adc1) == HAL_OK) && ret;
  }
  ret = (HAL_ADC_Stop(&hadc1) == HAL_OK) && ret;
  ret = (HAL_ADC_Stop(&hadc2) == HAL_OK) && ret;
  adcResetHandoff();
  return ret;
}

static bool adcConfigureMode(const adc_mode_t *mode)
{
  if (mode == NULL)
  {
    return false;
  }

  /* Rev.Y has no hidden /2 while Rev.V does. Select the programmable divider
   * so both revisions operate at the same effective 33.333 MHz ADC clock. */
  uint32_t prescaler = adcSiliconFixedDivider() == 1U ?
                       ADC_CLOCK_ASYNC_DIV2 : ADC_CLOCK_ASYNC_DIV1;
  hadc1.Init.ClockPrescaler = prescaler;
  hadc2.Init.ClockPrescaler = prescaler;
  hadc1.Init.Resolution = mode->hal_resolution;
  hadc2.Init.Resolution = mode->hal_resolution;

  if (HAL_ADC_Init(&hadc1) != HAL_OK || HAL_ADC_Init(&hadc2) != HAL_OK)
  {
    return false;
  }

  ADC_MultiModeTypeDef multimode = {0};
  multimode.Mode = ADC_DUALMODE_INTERL;
  multimode.DualModeData = ADC_DUALMODEDATAFORMAT_32_10_BITS;
  multimode.TwoSamplingDelay = mode->two_sampling_delay;
  if (HAL_ADCEx_MultiModeConfigChannel(&hadc1, &multimode) != HAL_OK)
  {
    return false;
  }

  uint32_t timer_ticks = adcCalculateTimerTicks(mode);
  return timer_ticks > 0U && timSetPeriodTicks(timer_ticks);
}

static bool adcStartHardware(bool calibrate)
{
  bool ret = true;
  if (calibrate)
  {
    ret = HAL_ADCEx_Calibration_Start(&hadc1, ADC_CALIB_OFFSET_LINEARITY,
                                      ADC_SINGLE_ENDED) == HAL_OK;
    ret = (HAL_ADCEx_Calibration_Start(&hadc2, ADC_CALIB_OFFSET_LINEARITY,
                                       ADC_SINGLE_ENDED) == HAL_OK) && ret;
  }

  hdma_adc1.XferCpltCallback = adcDmaM0Cplt;
  hdma_adc1.XferM1CpltCallback = adcDmaM1Cplt;
  hdma_adc1.XferHalfCpltCallback = NULL;
  hdma_adc1.XferM1HalfCpltCallback = NULL;

  uint32_t dma_words = g_mode->scan_samples / 2U;
  ret = (HAL_DMAEx_MultiBufferStart_IT(&hdma_adc1, (uint32_t)&ADC12_COMMON->CDR,
                                        (uint32_t)adc_buf_0, (uint32_t)adc_buf_1,
                                        dma_words) == HAL_OK) && ret;
  ret = (HAL_ADC_Start(&hadc2) == HAL_OK) && ret;
  ret = (HAL_ADC_Start(&hadc1) == HAL_OK) && ret;
  __HAL_ADC_CLEAR_FLAG(&hadc1, ADC_FLAG_OVR);
  __HAL_ADC_CLEAR_FLAG(&hadc2, ADC_FLAG_OVR);
  __HAL_ADC_ENABLE_IT(&hadc1, ADC_IT_OVR);
  __HAL_ADC_ENABLE_IT(&hadc2, ADC_IT_OVR);

  if (!ret)
  {
    adcStopHardware();
  }
  return ret;
}

static void adcProcessBuffer(uint16_t *buf)
{
  uint32_t sample_count = g_mode->scan_samples;
  SCB_InvalidateDCache_by_Addr((uint32_t *)buf, sample_count * sizeof(uint16_t));
  if (debug_capture_armed)
  {
    memcpy(debug_snapshot, buf, sizeof(debug_snapshot));
    __DMB();
    debug_capture_armed = false;
    debug_data_ready = true;
  }
  stclProcessScan(buf, sample_count);
}

static void adcPublishCompletedBuffer(uint8_t buffer_index)
{
  if (adc_processing_buffer != ADC_BUFFER_NONE && adc_processing_buffer != buffer_index)
  {
    adc_deadline_miss_count++;
  }
  if (adc_ready_buffer != ADC_BUFFER_NONE)
  {
    adc_pending_drop_count++;
  }
  __DMB();
  adc_ready_buffer = buffer_index;
}

static void adcDmaM0Cplt(DMA_HandleTypeDef *hdma)
{
  UNUSED(hdma);
  adcPublishCompletedBuffer(ADC_BUFFER_M0);
}

static void adcDmaM1Cplt(DMA_HandleTypeDef *hdma)
{
  UNUSED(hdma);
  adcPublishCompletedBuffer(ADC_BUFFER_M1);
}

bool adcInit(void)
{
  CoreDebug->DEMCR |= CoreDebug_DEMCR_TRCENA_Msk;
  DWT->CYCCNT = 0U;
  DWT->CTRL |= DWT_CTRL_CYCCNTENA_Msk;

  g_mode = adcFindMode(stclGetConfiguredAdcResolution());
  if (g_mode == NULL)
  {
    g_mode = &g_modes[0];
  }
  g_init = adcConfigureMode(g_mode) && adcStartHardware(true);
  logPrintf("[%s] adcInit() %u-bit\n", g_init ? "OK" : "E_", g_mode->bits);
#ifdef _USE_HW_CLI
  cliAdd("adc", cliADC);
#endif
  return g_init;
}

void adcGetDiagnostics(adc_diag_t *diag)
{
  if (diag == NULL)
  {
    return;
  }

  /* Copied one field at a time from volatile counters: the DMA/ADC ISRs may
   * bump any of them between reads, and a torn snapshot of a monitoring
   * counter is harmless, whereas disabling interrupts here would not be. */
  diag->overrun_count       = adc_overrun_count;
  diag->pending_drop_count  = adc_pending_drop_count;
  diag->deadline_miss_count = adc_deadline_miss_count;
  diag->process_last_cycles = adc_process_last_cycles;
  diag->process_max_cycles  = adc_process_max_cycles;
}

bool adcIsInit(void)
{
  return g_init;
}

bool adcSetResolution(uint8_t bits)
{
  const adc_mode_t *next = adcFindMode(bits);
  if (!g_init || next == NULL)
  {
    return false;
  }
  if (next == g_mode)
  {
    return true;
  }

  stcl_reference_capture_status_t capture;
  stclGetReferenceCaptureStatus(&capture);
  if (stclGetLockEnable() || capture.active)
  {
    return false;
  }

  const adc_mode_t *previous = g_mode;
  g_init = false;
  adcStopHardware();
  g_mode = next;
  bool ret = adcConfigureMode(next) && adcStartHardware(true);
  if (ret)
  {
    g_timer_started = timStart();
    ret = g_timer_started;
  }

  if (!ret)
  {
    adcStopHardware();
    g_mode = previous;
    bool rollback = adcConfigureMode(previous) && adcStartHardware(true);
    if (rollback)
    {
      g_timer_started = timStart();
      rollback = g_timer_started;
    }
    g_init = rollback;
    return false;
  }

  g_init = true;
  adc_process_last_cycles = 0U;
  adc_process_max_cycles = 0U;
  stclOnAdcModeChanged(previous->bits, next->bits, next->scan_samples);
  logPrintf("[OK] ADC mode %u-bit, %lu samples/scan\n", next->bits,
            (unsigned long)next->scan_samples);
  return true;
}

bool adcSuspendForFlash(void)
{
  if (!g_init || g_flash_suspended)
  {
    return false;
  }
  if (!adcStopHardware())
  {
    /* A failed stop can be partial (for example, one ADC stopped after a DMA
     * abort error). Try to restore a complete acquisition before reporting the
     * failed suspension to the settings layer. */
    bool recovered = adcStartHardware(false);
    if (recovered)
    {
      g_timer_started = timStart();
      recovered = g_timer_started;
    }
    if (!recovered)
    {
      adcStopHardware();
      g_init = false;
    }
    return false;
  }
  g_flash_suspended = true;
  return true;
}

bool adcResumeAfterFlash(void)
{
  if (!g_init || !g_flash_suspended)
  {
    return false;
  }
  bool ret = adcStartHardware(false);
  if (ret)
  {
    g_timer_started = timStart();
    ret = g_timer_started;
  }
  g_flash_suspended = false;
  if (!ret)
  {
    adcStopHardware();
    g_init = false;
  }
  return ret;
}

void adcTask(void)
{
  uint32_t primask = __get_PRIMASK();
  __disable_irq();
  uint8_t buffer_index = adc_ready_buffer;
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

  uint32_t start_cycles = DWT->CYCCNT;
  adcProcessBuffer(buffer_index == ADC_BUFFER_M0 ? adc_buf_0 : adc_buf_1);
  uint32_t end_cycles = DWT->CYCCNT;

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
  if ((hadc == &hadc1 || hadc == &hadc2) &&
      (hadc->ErrorCode & HAL_ADC_ERROR_OVR) != 0U)
  {
    adc_overrun_count++;
  }
}

#ifdef _USE_HW_CLI
static void cliADCPrintHelp(void)
{
  cliPrintf("adc run       - print raw samples with their time axis\n");
  cliPrintf("adc status    - show clocks, timing and DMA diagnostics\n");
  cliPrintf("adc mode 12|16 - switch resolution and acquisition timing\n");
}

static void cliADC(cli_args_t *args)
{
  if (args->argc == 1 && args->isStr(0, "run"))
  {
    adc_acquisition_config_t config;
    adcGetAcquisitionConfig(&config);
    cliPrintf("ADC: %u-bit, first %u samples, %lu.%03lu MSPS, %lu.%03lu ns/sample\n",
              config.resolution_bits, ADC_DEBUG_SAMPLE_COUNT,
              (unsigned long)(config.aggregate_sample_rate_hz / 1000000U),
              (unsigned long)((config.aggregate_sample_rate_hz % 1000000U) / 1000U),
              (unsigned long)(config.sample_period_ps / 1000U),
              (unsigned long)(config.sample_period_ps % 1000U));
    while (cliKeepLoop())
    {
      adcTask();
      debug_data_ready = false;
      debug_capture_armed = true;
      uint32_t start = millis();
      while (!debug_data_ready && (millis() - start) < 100U)
      {
        adcTask();
      }
      if (!debug_data_ready)
      {
        debug_capture_armed = false;
        cliPrintf("ADC capture timeout -- is TIM2 running?\n");
      }
      else
      {
        cliPrintf("-------------------------\n");
        for (uint32_t i = 0U; i < ADC_DEBUG_SAMPLE_COUNT; i++)
        {
          uint64_t ps = adcGetSampleTimePs(i);
          cliPrintf("%5lu.%03lu   %u\n", (unsigned long)(ps / 1000U),
                    (unsigned long)(ps % 1000U), debug_snapshot[i]);
          adcTask();
        }
      }
      start = millis();
      while ((millis() - start) < 500U && cliKeepLoop())
      {
        adcTask();
      }
    }
    return;
  }

  if (args->argc == 1 && args->isStr(0, "status"))
  {
    adc_acquisition_config_t config;
    adcGetAcquisitionConfig(&config);
    uint32_t source_hz = HAL_RCCEx_GetPeriphCLKFreq(RCC_PERIPHCLK_ADC);
    cliPrintf("adc init/mode     : %s / %u-bit\n", g_init ? "OK" : "NO", config.resolution_bits);
    cliPrintf("silicon revision  : 0x%04lX (fixed /%lu)\n",
              (unsigned long)HAL_GetREVID(), (unsigned long)adcSiliconFixedDivider());
    cliPrintf("ADC source/actual : %lu / %lu Hz (programmable /%lu)\n",
              (unsigned long)source_hz, (unsigned long)adcActualClockHz(),
              (unsigned long)adcProgrammableClockDivider());
    cliPrintf("ADC total/delay   : %u clocks / %s clocks\n", config.total_cycles_per_adc,
              config.resolution_bits == 12U ? "2.5" : "3.5");
    cliPrintf("TIM2 kernel/pair  : %lu / %lu Hz (PSC=%lu ARR=%lu)\n",
              (unsigned long)config.timer_kernel_hz, (unsigned long)config.pair_trigger_hz,
              (unsigned long)TIM2->PSC, (unsigned long)TIM2->ARR);
    cliPrintf("aggregate/time    : %lu Hz / %lu.%03lu ns\n",
              (unsigned long)config.aggregate_sample_rate_hz,
              (unsigned long)(config.sample_period_ps / 1000U),
              (unsigned long)(config.sample_period_ps % 1000U));
    cliPrintf("scan samples/time : %lu / %lu.%03lu us\n",
              (unsigned long)config.scan_sample_count,
              (unsigned long)((config.scan_sample_count * config.sample_period_ps) / 1000000U),
              (unsigned long)(((config.scan_sample_count * config.sample_period_ps) / 1000U) % 1000U));
    cliPrintf("overrun/drop/deadline: %lu / %lu / %lu\n",
              (unsigned long)adc_overrun_count, (unsigned long)adc_pending_drop_count,
              (unsigned long)adc_deadline_miss_count);
    cliPrintf("main process us   : last=%lu max=%lu (budget~10000)\n",
              (unsigned long)(adc_process_last_cycles / (SystemCoreClock / 1000000U)),
              (unsigned long)(adc_process_max_cycles / (SystemCoreClock / 1000000U)));
    cliPrintf("ADC12 CCR         : 0x%08lX\n", (unsigned long)ADC12_COMMON->CCR);
    return;
  }

  if (args->argc == 2 && args->isStr(0, "mode"))
  {
    uint32_t bits = (uint32_t)args->getData(1);
    bool ret = adcSetResolution((uint8_t)bits);
    cliPrintf("ADC mode %lu-bit: %s%s\n", (unsigned long)bits, ret ? "OK" : "REJECTED",
              ret ? "" : " (use 12/16 and turn lock/reference capture OFF)");
    return;
  }

  cliADCPrintHelp();
}
#endif

#endif
