

#include "ap.h"

void apInit(void)
{
  cliOpen(_DEF_UART2, 115200);
  cliLogo();

  stclUartOpen(115200);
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

    stclUartTask();
    cliMain();
  }
}
