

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
  stclStart();
}

void apMain(void)
{
  uint32_t pre_time;


  pre_time = millis();
  while(1)
  {

    if (millis()-pre_time >= 500)
    {
      pre_time = millis();
      ledToggle(_DEF_LED1);

    }

    //stclUartTask();
    cliMain();
  }
}
