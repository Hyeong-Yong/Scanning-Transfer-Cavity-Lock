/*
 * dac8562.c
 *
 *  Created on: 2023. 12. 9.
 *      Author: User
 */

 #include "spi.h"
 #include "dac8562.h"
 #include "gpio.h"
 #include "cli.h"

 #ifdef _USE_HW_DAC8562

#define _USE_DAC8562_DMA	1

 static const uint8_t spi_ch = _DEF_SPI1;
 float voltage_A;
 float voltage_B;

 __attribute__((section(".non_cache"))) uint8_t buf[3];

 const float ResistorRatio = 4.166667; // OPA2277 Circuit : 100 [k-ohm] / 24 [k-ohm] = 4.16667
 const float Vref = 2.5; // internal reference voltage : 2.5 [V]
 uint16_t DAC_in = 32768;

static void dac8562_writeReg(uint8_t cmd_byte, uint16_t data_byte );
static void dac8562_writeData(uint8_t cmd_byte, uint16_t input);
static uint16_t dac8562_voltageConvert(int32_t voltage);

 #ifdef _USE_HW_CLI
 static void cliDAC8562(cli_args_t *args);
 #endif

 #define _GPIO_DAC8562_SPI_SYNC     0



 void dac8562_init(void) {
    gpioPinWrite(_GPIO_DAC8562_SPI_SYNC, _DEF_RESET);
	dac8562_writeReg(CMD_RESET_ALL_REG, DATA_RESET_ALL_REG);      // reset
	dac8562_writeReg(CMD_PWR_UP_A_B, DATA_PWR_UP_A_B);    	      // power up
	dac8562_writeReg(CMD_INTERNAL_REF_EN, DATA_INTERNAL_REF_EN); // enable internal reference
	dac8562_writeReg(CMD_GAIN, DATA_GAIN_A1_B1);            // set multiplier
	dac8562_writeReg(CMD_LDAC_DIS, DATA_LDAC_DIS);          // update the caches

    voltage_A=0;
	voltage_B=0;

 #ifdef _USE_HW_CLI
     cliAdd("dac8562", cliDAC8562);
 #endif
 }

static void dac8562_writeReg(uint8_t cmd_byte, uint16_t data_byte) {
     gpioPinWrite(_GPIO_DAC8562_SPI_SYNC, _DEF_SET);
     spiTransfer8(spi_ch, cmd_byte);
     spiTransfer8(spi_ch, (data_byte >> 8) & 0xFF); // Mid_byte
     spiTransfer8(spi_ch, data_byte & 0xFF);  //Last
     gpioPinWrite(_GPIO_DAC8562_SPI_SYNC, _DEF_RESET);
 }

static void dac8562_writeData(uint8_t cmd_byte, uint16_t input) {

#ifdef _USE_DAC8562_DMA
	/* dac8562_writeVoltage_AB()/stclOnScanComplete() issue two back-to-back
	 * writes (channel A then B) with no gap. spiDmaTxStart() is fire-and-forget
	 * (HAL_SPI_Transmit_DMA() silently no-ops if the peripheral is still busy),
	 * and buf[]/CS are shared/reused here, so without waiting for the previous
	 * transfer to finish first, the second write can corrupt the first one's
	 * in-flight bytes or be dropped outright. This runs from ISR context
	 * (ADC_IRQn), so wait on a bounded spin count rather than millis()/SysTick,
	 * which does not advance while a higher-priority ISR is running. A 3-byte
	 * SPI transfer completes in about 1us at the configured baud rate, so this
	 * spin is negligible against the 10ms scan budget. */
	for (uint32_t spin = 0; spin < 100000 && !spiDmaTxIsDone(spi_ch); spin++)
	{
	}
#endif

	buf[0]= cmd_byte;
	buf[1] = (input >> 8) & 0xFF; // Mid_byte
	buf[2] = input & 0xFF;  //Last_byte
	gpioPinWrite(_GPIO_DAC8562_SPI_SYNC, _DEF_SET);
#ifdef _USE_DAC8562_DMA
	spiDmaTxStart(spi_ch, buf, 3);
#endif
#ifdef _USE_DAC8562_POLLING
	spiTransfer8(spi_ch, buf[0]);
	spiTransfer8(spi_ch, buf[1]);
	spiTransfer8(spi_ch, buf[2]);
	gpioPinWrite(_GPIO_DAC8562_SPI_SYNC, _DEF_RESET);
#endif
 }



 void dac8562_writeVoltage_A(int32_t voltage) {
	 dac8562_writeData(CMD_SETA_UPDATEA, dac8562_voltageConvert(voltage));
     //voltage_A = (float)voltage/1000.0f;
 }

 void dac8562_writeVoltage_B(int32_t voltage) {
     dac8562_writeData(CMD_SETB_UPDATEB, dac8562_voltageConvert(voltage));
     //voltage_B = (float)voltage/1000.0f;
 }


 void dac8562_writeVoltage_AB(int32_t voltage) {
     dac8562_writeVoltage_A(voltage);
     dac8562_writeVoltage_B(voltage);
 }



 uint16_t dac8562_voltageConvert(int32_t voltage) {

     if (voltage > 10*1000 || voltage < -10*1000) {
         return 32768;
     }
     float f_voltage = (float)voltage/1000;
     // float 연산시 소수점 에러를 없애기 위해 int 변환(*1000)을 했기 때문에, 여기서 계산기 원래 값 (/1000)
     //Voltage = Resistor * Vref * (2 * Din/65536 -1 )
     DAC_in = 32768 * f_voltage / (ResistorRatio * Vref) + 32768;

     return DAC_in;
 }


 #ifdef _USE_HW_CLI

 void cliDAC8562(cli_args_t *args) {
     bool ret = true;

     if (args->argc == 1) {
         if (args->isStr(0, "get_value") == true) {
             cliPrintf(
                     "dac8562, Vout of A channel: %.3f [V], Vout of B channel: %.3f [V]\n",
                     voltage_A, voltage_B);
         } else {
             ret = false;
         }
     }

     else if (args->argc == 3) {
         if (args->isStr(0, "set_value") == true) {
             char channel = *(char*) args->getStr(1);
             float f_voltage = (float) args->getData(2);
             int32_t voltage = (int) (f_voltage * 1000);
             if (channel == 0x41) { //"A"
                 dac8562_writeVoltage_A(voltage);
             } else if (channel == 0x42) { //"B"
                 dac8562_writeVoltage_B(voltage);
             } else if (channel == 0x43) { //"C" A and B
                 dac8562_writeVoltage_AB(voltage);
             } else {
                 ret = false;
             }
         } else {
             ret = false;
         }
     }
     else {
         ret = false;
     }

     if (ret == false) {
         cliPrintf("dac8562 get_value \n");
         cliPrintf(
                 "dac8562 set_value [channel] [voltage] \n [channel]: A, B, C(AB) \n [voltage]: -10~10V");
     }
 }

 #endif

 #endif
