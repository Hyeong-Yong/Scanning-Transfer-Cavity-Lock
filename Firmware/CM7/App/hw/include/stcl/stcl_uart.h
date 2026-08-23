/*
 * stcl_uart.h
 *
 * PC <-> MCU binary protocol for STCL, carried over USB-CDC (_DEF_UART2), following
 * the same STX/CRC16/ETX framing style as ovtoct/galvano. See stcl_uart.c for the
 * full wire-format documentation.
 */
#ifndef SRC_COMMON_HW_INCLUDE_STCL_STCL_UART_H_
#define SRC_COMMON_HW_INCLUDE_STCL_STCL_UART_H_

#ifdef __cplusplus
extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_STCL

bool stclUartOpen(uint32_t baud);

// Poll for incoming commands and push out a streaming SCAN_DATA frame whenever a
// new scan result is ready and streaming is enabled. Call every apMain() iteration.
void stclUartTask(void);

#endif

#ifdef __cplusplus
}
#endif

#endif /* SRC_COMMON_HW_INCLUDE_STCL_STCL_UART_H_ */
