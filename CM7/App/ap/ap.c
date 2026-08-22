

#include "ap.h"

void apInit(void)
{
  // CLI debug console lives on the physical USART1 ("USB-DBG"), separate from
  // UART2 (USB-CDC): stclUartTask() greedily drains every byte available on
  // UART2 for the binary STCL protocol, which would otherwise starve cliMain()
  // if both shared the same channel.
  cliOpen(_DEF_UART1, 115200);
  cliLogo();

  //stclUartOpen(115200);
  timStart();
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
    /* Persists dirty STCL settings only while lock/reference capture is idle;
     * flash erase/program is intentionally kept out of ADC/DMA callbacks. */
    stclTask();

    if (millis()-pre_time >= 500)
    {
      pre_time = millis();
      ledToggle(_DEF_LED1);

    }

    //stclUartTask();
    cliMain();
  }
}
