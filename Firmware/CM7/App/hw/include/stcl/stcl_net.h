#ifndef SRC_COMMON_HW_INCLUDE_STCL_STCL_NET_H_
#define SRC_COMMON_HW_INCLUDE_STCL_STCL_NET_H_

#ifdef __cplusplus
extern "C" {
#endif

#include "hw_def.h"

#if defined(_USE_HW_STCL) && defined(_USE_HW_CMD) && defined(_USE_HW_ETNET_UDP)

/* Wire protocol v2. See CM7/UDP_PROTOCOL.md for the payload byte tables; the
 * PC client (Software/Protocol) is generated against that same document. */
#define STCL_NET_FW_VERSION       0x0200U   /* major<<8 | minor = 2.0 */

enum
{
  STCL_NET_CMD_GET_STATUS          = 0x0001,
  STCL_NET_CMD_SET_LOCK            = 0x0002,
  STCL_NET_CMD_SET_PI_GAINS        = 0x0003,
  STCL_NET_CMD_SET_REFERENCE       = 0x0004,
  STCL_NET_CMD_SET_DAC_MODE        = 0x0005,
  STCL_NET_CMD_SET_THRESHOLD       = 0x0006,
  STCL_NET_CMD_STREAM_START        = 0x0007,
  STCL_NET_CMD_STREAM_STOP         = 0x0008,
  STCL_NET_CMD_GET_SCAN_DATA       = 0x0009,
  STCL_NET_CMD_CAPTURE_REFERENCE   = 0x000A,
  STCL_NET_CMD_SAVE_SETTINGS       = 0x000B,
  STCL_NET_CMD_SET_SEARCH_CONFIG   = 0x000C,
  STCL_NET_CMD_RESTORE_DEFAULTS    = 0x000D,
  STCL_NET_CMD_GET_ADC_CONFIG      = 0x000E,
  STCL_NET_CMD_SET_ADC_RESOLUTION  = 0x000F,
  STCL_NET_CMD_SET_WAVEFORM_CONFIG = 0x0010,
  STCL_NET_CMD_GET_DIAG            = 0x0011,
  STCL_NET_CMD_GET_WAVEFORM        = 0x0012,

  STCL_NET_EVENT_SCAN_DATA         = 0x8001,
  STCL_NET_EVENT_REFERENCE_DONE    = 0x8002,
  STCL_NET_EVENT_WAVEFORM          = 0x8003,
};

/* STREAM_START flag bits (payload byte 0 of the 5-byte form). */
#define STCL_NET_STREAM_FLAG_SCAN      0x01U
#define STCL_NET_STREAM_FLAG_WAVEFORM  0x02U

bool stclNetInit(void);
void stclNetTask(void);

#endif

#ifdef __cplusplus
}
#endif

#endif
