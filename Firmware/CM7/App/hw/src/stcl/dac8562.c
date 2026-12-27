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
static float dac8562_sanitize(float millivolt);
static uint16_t dac8562_voltageConvert(float millivolt);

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



 void dac8562_writeVoltage_A(float millivolt) {
	 millivolt = dac8562_sanitize(millivolt);
	 dac8562_writeData(CMD_SETA_UPDATEA, dac8562_voltageConvert(millivolt));
     voltage_A = millivolt / 1000.0f;
 }

 void dac8562_writeVoltage_B(float millivolt) {
	 millivolt = dac8562_sanitize(millivolt);
     dac8562_writeData(CMD_SETB_UPDATEB, dac8562_voltageConvert(millivolt));
     voltage_B = millivolt / 1000.0f;
 }


 void dac8562_writeVoltage_AB(float millivolt) {
     dac8562_writeVoltage_A(millivolt);
     dac8562_writeVoltage_B(millivolt);
 }


 /* Out-of-range requests, and NaN, fall back to 0 V. */
 static float dac8562_sanitize(float millivolt) {
     return (millivolt >= -10000.0f && millivolt <= 10000.0f) ? millivolt : 0.0f;
 }

 static uint16_t dac8562_voltageConvert(float millivolt) {
     // Voltage = ResistorRatio * Vref * (2 * Din/65536 - 1)
     // 1 LSB is about 0.32 mV, so the value stays in float down to here and is
     // rounded to the nearest code. The +-10 V limit keeps it inside 16 bits.
     return (uint16_t)(32768.0f * (millivolt / 1000.0f) / (ResistorRatio * Vref) + 32768.5f);
 }


 #ifdef _USE_HW_CLI

 void cliDAC8562(cli_args_t *args) {
     bool ret = true;

     if (args->argc == 1) {
         if (args->isStr(0, "get_value") == true) {
             cliPrintf(
                     "dac8562, Vout of A channel: %.4f [V], Vout of B channel: %.4f [V]\n",
                     voltage_A, voltage_B);
         } else {
             ret = false;
         }
     }

     else if (args->argc == 3) {
         if (args->isStr(0, "set_value") == true) {
             char channel = *(char*) args->getStr(1);
             float f_voltage = args->getFloat(2);
             float millivolt = f_voltage * 1000.0f;
             if (f_voltage < -10.0f || f_voltage > 10.0f)
             {
                 ret = false;
             }
             else if (channel == 0x41) { //"A"
                 dac8562_writeVoltage_A(millivolt);
             } else if (channel == 0x42) { //"B"
                 dac8562_writeVoltage_B(millivolt);
             } else if (channel == 0x43) { //"C" A and B
                 dac8562_writeVoltage_AB(millivolt);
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
