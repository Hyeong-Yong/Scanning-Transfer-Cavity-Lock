#include "tim.h"

extern TIM_HandleTypeDef htim2;

/* TIM2 init function */
void timInit(void)
{

}


/* TIM2 is dedicated as the 4.166667 MHz ADC-pair hardware trigger (TRGO=Update,
 * ETR reset from the scan-driver trigger). Each trigger starts one ADC1/ADC2
 * interleaved pair, giving 8.333333 MSPS aggregate. Starting its base counter here
 * lets it free-run and generate the trigger train consumed by ADC1/DMA1. */
bool timStart(void)
{
  return HAL_TIM_Base_Start(&htim2) == HAL_OK;
}

bool timStop(void)
{
  return HAL_TIM_Base_Stop(&htim2) == HAL_OK;
}

bool timSetPeriodTicks(uint32_t period_ticks)
{
  if (period_ticks < 2U)
  {
    return false;
  }

  __HAL_TIM_DISABLE(&htim2);
  __HAL_TIM_SET_AUTORELOAD(&htim2, period_ticks - 1U);
  __HAL_TIM_SET_COUNTER(&htim2, 0U);
  htim2.Instance->EGR = TIM_EGR_UG;
  __HAL_TIM_CLEAR_FLAG(&htim2, TIM_FLAG_UPDATE);
  return true;
}
