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
 * A single combined circular buffer (process one half while DMA fills the
 * other) is NOT possible here: DMA1/DMA2 stream NDTR is only 16 bits wide, so
 * one transfer is capped at 65,535 words -- and one scan alone is already
 * ADC_SCAN_BUF_SIZE/2 = 50,000 words, leaving no room to combine two full
 * scans into a single transfer's Length.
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
 * HAL_DMA_IRQHandler()'s DBM transfer-complete handling fires
 * hdma->XferM1CpltCallback when M0's transfer just finished (DMA has moved on
 * to M1), and hdma->XferCpltCallback when M1's transfer just finished (DMA has
 * moved back to M0) -- the callback names are a half-cycle "behind" which
 * buffer they report on; mapped explicitly below instead of relied on by name. */
#define ADC_DMA_WORDS   (ADC_SCAN_BUF_SIZE / 2)   /* one scan, in 32-bit CDR words */

__attribute__((section(".dma_buffer"), aligned(32)))
static uint16_t adc_buf_0[ADC_SCAN_BUF_SIZE];
__attribute__((section(".dma_buffer"), aligned(32)))
static uint16_t adc_buf_1[ADC_SCAN_BUF_SIZE];

static bool is_init = false;

/* CLI debug capture: a short snapshot of raw samples from the start of one
 * scan, for eyeballing over the terminal -- printing all 100,000 samples per
 * scan would be useless to read. Runs alongside the normal stcl pipeline
 * without disturbing it. */
#define ADC_DEBUG_SAMPLE_COUNT   16

static volatile bool debug_capture_armed = false;
static volatile bool debug_data_ready    = false;
static uint16_t       debug_snapshot[ADC_DEBUG_SAMPLE_COUNT];

#ifdef _USE_HW_CLI
static void cliADC(cli_args_t *args);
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

  stclOnScanComplete(buf, ADC_SCAN_BUF_SIZE);
}

/* M0 (adc_buf_0) just completed -- DMA has moved on to M1 */
static void adcDmaM1Cplt(DMA_HandleTypeDef *hdma)
{
  UNUSED(hdma);
  adcProcessBuffer(adc_buf_0);
}

/* M1 (adc_buf_1) just completed -- DMA has moved back to M0 */
static void adcDmaM0Cplt(DMA_HandleTypeDef *hdma)
{
  UNUSED(hdma);
  adcProcessBuffer(adc_buf_1);
}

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

  hdma_adc1.XferM1CpltCallback     = adcDmaM1Cplt;
  hdma_adc1.XferCpltCallback       = adcDmaM0Cplt;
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

#ifdef _USE_HW_CLI
void cliADC(cli_args_t *args)
{
  bool ret = true;

  if (args->argc == 1 && args->isStr(0, "run") == true)
  {
    cliPrintf("ADC test: first %d raw samples of each scan (Ctrl+C to stop)\n", ADC_DEBUG_SAMPLE_COUNT);

    while (cliKeepLoop())
    {
      debug_data_ready = false;
      debug_capture_armed = true;

      uint32_t pre_time = millis();
      while (!debug_data_ready && (millis() - pre_time < 100))
      {
      }

      if (debug_data_ready)
      {
        cliPrintf("-------------------------\n");
        for (int i = 0; i < ADC_DEBUG_SAMPLE_COUNT; i++)
        {
          cliPrintf("[%2d] %u\n", i, debug_snapshot[i]);
        }
      }
      else
      {
        debug_capture_armed = false;
        cliPrintf("ADC capture timeout -- is the scan trigger running?\n");
      }

      delay(500);
    }
  }
  else if (args->argc == 0)
  {
    cliPrintf("adc init : %s\n", is_init ? "OK" : "NO");
  }
  else
  {
    ret = false;
  }

  if (ret == false)
  {
    cliPrintf("adc          - show init status\n");
    cliPrintf("adc run      - print a short raw-sample snapshot per scan\n");
  }
}
#endif

#endif
