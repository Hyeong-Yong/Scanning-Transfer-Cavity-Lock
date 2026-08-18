#include "tim.h"

extern TIM_HandleTypeDef htim2;

/* TIM2 init function */
void timInit(void)
{

}


/* TIM2 is dedicated as the 10 MHz ADC1 hardware trigger (TRGO=Update, ETR reset from
 * the scan-driver trigger). Starting its base counter here lets it free-run and
 * generate the trigger train consumed by ADC1/DMA1 in circular mode. */
void timStart(){
	HAL_TIM_Base_Start(&htim2);
}
