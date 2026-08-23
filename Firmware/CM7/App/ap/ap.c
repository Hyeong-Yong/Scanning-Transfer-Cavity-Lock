

#include "ap.h"

void apInit(void)
{
  // CLI debug console lives on the physical USART1 ("USB-DBG"). The optional
  // UART2 binary protocol remains available in the source but is disabled by
  // default, just like the preserved USB device implementation.
  cliOpen(_DEF_UART1, 115200);
  cliLogo();

  //stclUartOpen(115200);
  if (!timStart())
  {
    logPrintf("[E_] TIM2 ADC trigger start failed\n");
  }
}

void apMain(void)
{
  uint32_t pre_time;


  pre_time = millis();
  while(1)
  {
    /* Keep the DMA ISR short: completed ADC buffers are processed here. This
     * task must run at least once within each 10.00008 ms DMA buffer period. */
    adcTask();
    /* Bare-metal LwIP has no worker thread: input frames and protocol timers
     * must be pumped on every main-loop pass. */
    etnetUpdate();
    /* Persists dirty STCL settings only while lock/reference capture is idle;
     * flash erase/program is intentionally kept out of ADC/DMA callbacks. */
    stclTask();
    /* Run this after stclTask(): a completed reference-capture event then
     * reports the result of its automatic flash save, not the previous save. */
    stclNetTask();

    if (millis()-pre_time >= 500)
    {
      pre_time = millis();
      ledToggle(_DEF_LED1);

    }

    //stclUartTask();
    cliMain();
  }
}
