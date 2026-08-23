/*
 * hw.h
 *
 *  Created on: Dec 6, 2020
 *      Author: baram
 */

#ifndef SRC_HW_HW_H_
#define SRC_HW_HW_H_

#ifdef __cplusplus
extern "C" {
#endif

#include "hw_def.h"

#include "adc.h"

#include "led.h"
#include "gpio.h"
#include "cli.h"
#include "uart.h"
#if STCL_ENABLE_USB
#include "usb.h"
#include "cdc.h"
#endif
#include "etnet.h"
#include "etnet_udp.h"
#include "cmd.h"
//#include "qspi.h"
#include "spi.h"

#include "dac8562.h"
#include "dac.h"
#include "stcl.h"
#include "stcl_uart.h"
#include "stcl_net.h"

#include "flash.h"
#include "sdram.h"
#include "tim.h"

void hwInit(void);

#ifdef __cplusplus
}
#endif

#endif /* SRC_HW_HW_H_ */
