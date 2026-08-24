/*
 * hw_def.h
 *
 *  Created on: Dec 6, 2020
 *      Author: baram
 */

#ifndef E3B59A53_01D9_447A_A33C_91A0BE92EAD3
#define E3B59A53_01D9_447A_A33C_91A0BE92EAD3


#include "def.h"
#include "main.h"


#define _USE_HW_ADC

#define _USE_HW_STCL
#define      HW_STCL_SCAN_BUF_SIZE_12BIT 83334  /* 10.00008 ms at 8.333333 MSPS */
#define      HW_STCL_SCAN_BUF_SIZE_16BIT 66668  /* 10.00020 ms at 6.666667 MSPS */
#define      HW_STCL_SCAN_BUF_SIZE       HW_STCL_SCAN_BUF_SIZE_12BIT /* allocation maximum */
#define      HW_STCL_UART_PKT_BUF_MAX   96
/* Display-envelope decimation for the UDP waveform stream. A chunk carries at
 * most HW_STCL_WAVEFORM_CHUNK_BINS bins, keeping 28 + 2*480 = 988 bytes inside
 * the 1024-byte CMD payload and one datagram inside the Ethernet MTU. */
#define      HW_STCL_WAVEFORM_MAX_BINS  1024
#define      HW_STCL_WAVEFORM_CHUNK_BINS 480
#define      HW_STCL_WAVEFORM_DEFAULT_BINS 1024
#define      HW_STCL_WAVEFORM_DEFAULT_INTERVAL 10

#define _USE_HW_DAC
#define      HW_DAC_MAX_CH              2       /* internal DAC1: CH1=Cavity PZT(PA4), CH2=Slave laser(PA5) */

#define _USE_HW_LED
#define      HW_LED_MAX_CH          3


#ifndef STCL_ENABLE_USB
#define STCL_ENABLE_USB             0
#endif

#if STCL_ENABLE_USB
#define _USE_HW_USB
#define      HW_USB_MAX_CH          1
#define _USE_HW_CDC
#endif
#define      HW_USB_CDC             STCL_ENABLE_USB

#define _USE_HW_ETNET
#define _USE_HW_ETNET_UDP
#define _USE_HW_CMD
#define      HW_CMD_MAX_DATA_LENGTH 1024
#define      HW_ETNET_UDP_PORT      5100

#define _USE_HW_UART
#define      HW_UART_MAX_CH         2

#define _USE_HW_CLI
#define      HW_CLI_CMD_LIST_MAX    32
#define      HW_CLI_CMD_NAME_MAX    16
#define      HW_CLI_LINE_HIS_MAX    4
#define      HW_CLI_LINE_BUF_MAX    64

#define _USE_HW_GPIO
#define      HW_GPIO_MAX_CH         1

#define _USE_HW_FLASH
//#define _USE_HW_QSPI

#define _USE_HW_SPI
#define      HW_SPI_MAX_CH			1

#define _USE_HW_DAC8562


typedef enum
{
    DAC8562_SPI_SYNC,
} GpioPinName_t;


#define _USE_HW_SDRAM
#define      HW_SDRAM_MEM_ADDR      0xD0000000
#define      HW_SDRAM_MEM_SIZE      (32*1024*1024) // 32MB


#define logPrintf printf
void     delay(uint32_t ms);
uint32_t millis(void);


#endif /* E3B59A53_01D9_447A_A33C_91A0BE92EAD3 */
