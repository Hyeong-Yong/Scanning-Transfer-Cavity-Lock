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
void timStart(){
	HAL_TIM_Base_Start(&htim2);
}
