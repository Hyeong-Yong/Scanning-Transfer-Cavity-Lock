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

 static const uint8_t spi_ch = _DEF_SPI1;
 float voltage_A;
 float voltage_B;

 const float ResistorRatio = 4.166667; // OPA2277 Circuit : 100 [k-ohm] / 24 [k-ohm] = 4.16667
 const float Vref = 2.5; // internal reference voltage : 2.5 [V]

static bool dac8562_writeFrame(uint8_t cmd_byte, uint16_t data_byte);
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

    /* DAC8562 reset is zero-scale. With the external bipolar OPA2277 stage,
     * zero-scale corresponds to about -10.4 V, not 0 V. Move both channels to
     * midscale immediately so boot never waits for the first ADC scan to make
     * the actuator outputs safe. */
    dac8562_writeVoltage_AB(0);

 #ifdef _USE_HW_CLI
     cliAdd("dac8562", cliDAC8562);
 #endif
 }

static bool dac8562_writeFrame(uint8_t cmd_byte, uint16_t data_byte) {
	uint8_t tx[3] = {
		cmd_byte,
		(uint8_t)((data_byte >> 8) & 0xFF),
		(uint8_t)(data_byte & 0xFF),
	};

	/* SPI2 is configured TX-only, so every register and DAC write must use the
	 * transmit-only HAL path. The former register path used TransmitReceive(),
	 * which can fail or time out on this bus configuration. */
	gpioPinWrite(_GPIO_DAC8562_SPI_SYNC, _DEF_SET);
	bool ok = spiTransfer(spi_ch, tx, NULL, sizeof(tx), 10U);
	gpioPinWrite(_GPIO_DAC8562_SPI_SYNC, _DEF_RESET);
	return ok;
 }

static void dac8562_writeReg(uint8_t cmd_byte, uint16_t data_byte) {
	(void)dac8562_writeFrame(cmd_byte, data_byte);
 }

static void dac8562_writeData(uint8_t cmd_byte, uint16_t input) {
	/* A frame is only three bytes. Polling guarantees that SYNC stays asserted
	 * through the complete frame and that channel B cannot overwrite channel
	 * A's shared DMA buffer or be silently dropped on HAL_BUSY. */
	(void)dac8562_writeFrame(cmd_byte, input);
 }



 void dac8562_writeVoltage_A(int32_t voltage) {
	 if (voltage > 10000 || voltage < -10000) voltage = 0;
	 dac8562_writeData(CMD_SETA_UPDATEA, dac8562_voltageConvert(voltage));
     voltage_A = (float)voltage / 1000.0f;
 }

 void dac8562_writeVoltage_B(int32_t voltage) {
	 if (voltage > 10000 || voltage < -10000) voltage = 0;
     dac8562_writeData(CMD_SETB_UPDATEB, dac8562_voltageConvert(voltage));
     voltage_B = (float)voltage / 1000.0f;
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
     return (uint16_t)(32768.0f * f_voltage / (ResistorRatio * Vref) + 32768.0f);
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
             float f_voltage = args->getFloat(2);
             int32_t voltage = (int32_t)(f_voltage * 1000.0f);
             if (f_voltage < -10.0f || f_voltage > 10.0f)
             {
                 ret = false;
             }
             else if (channel == 0x41) { //"A"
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
