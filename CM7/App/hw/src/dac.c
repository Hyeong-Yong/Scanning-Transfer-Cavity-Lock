/*
 * dac.c
 *
 * Internal DAC1 driver. Thin wrapper around HAL_DAC, mirroring the
 * dac8562_writeVoltage_A/B(int32_t millivolt) call shape so stcl.c can switch
 * between the internal DAC and the external DAC8562 without changing its call sites.
 *
 * Unlike DAC8562 (external op-amp stage gives a +-10V logical range), DAC1's two
 * channels (PA4/PA5) are unbuffered-to-buffered rail-to-rail outputs spanning
 * 0..VDDA (3.3V) with no external gain stage, so the millivolt input here is
 * unipolar and clamped to [0, 3300].
 */

#include "dac.h"

#ifdef _USE_HW_DAC

extern DAC_HandleTypeDef hdac1;

#define DAC_VDDA_MV      3300
#define DAC_FULL_SCALE   4095

static uint32_t dacVoltageConvert(int32_t millivolt)
{
  if (millivolt < 0)
  {
    millivolt = 0;
  }
  if (millivolt > DAC_VDDA_MV)
  {
    millivolt = DAC_VDDA_MV;
  }

  return ((uint32_t)millivolt * DAC_FULL_SCALE) / DAC_VDDA_MV;
}

void dacInit(void)
{
  HAL_DAC_Start(&hdac1, DAC_CHANNEL_1);
  HAL_DAC_Start(&hdac1, DAC_CHANNEL_2);

  dacWriteVoltage_A(0);
  dacWriteVoltage_B(0);
}

void dacWriteVoltage_A(int32_t millivolt)
{
  HAL_DAC_SetValue(&hdac1, DAC_CHANNEL_1, DAC_ALIGN_12B_R, dacVoltageConvert(millivolt));
}

void dacWriteVoltage_B(int32_t millivolt)
{
  HAL_DAC_SetValue(&hdac1, DAC_CHANNEL_2, DAC_ALIGN_12B_R, dacVoltageConvert(millivolt));
}

void dacWriteVoltage_AB(int32_t millivolt)
{
  dacWriteVoltage_A(millivolt);
  dacWriteVoltage_B(millivolt);
}

#endif
