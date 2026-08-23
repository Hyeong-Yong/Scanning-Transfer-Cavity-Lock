#ifndef SRC_COMMON_HW_INCLUDE_CMD_H_
#define SRC_COMMON_HW_INCLUDE_CMD_H_

#ifdef __cplusplus
extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_CMD

#define CMD_MAX_DATA_LENGTH       HW_CMD_MAX_DATA_LENGTH
#define CMD_FRAME_HEADER_LENGTH   9U
#define CMD_FRAME_CRC_LENGTH      2U
#define CMD_FRAME_MAX_LENGTH      (CMD_FRAME_HEADER_LENGTH + CMD_MAX_DATA_LENGTH + CMD_FRAME_CRC_LENGTH)

#define CMD_OK                    0x0000U
#define ERR_CMD_MAX_LENGTH        0x0020U
#define ERR_CMD_CRC               0x0021U
#define ERR_CMD_RX_TIMEOUT        0x0022U
#define ERR_CMD_NO_CMD            0x0023U
#define ERR_CMD_BAD_LENGTH        0x0024U
#define ERR_CMD_REJECTED          0x0025U

typedef enum
{
  PKT_TYPE_CMD   = 0x00,
  PKT_TYPE_RESP  = 0x01,
  PKT_TYPE_EVENT = 0x02,
  PKT_TYPE_LOG   = 0x03,
  PKT_TYPE_PING  = 0x04,
} CmdType_t;

/* Wire format, little-endian:
 *   02 FD | type:u8 | cmd:u16 | error:u16 | length:u16 | data | crc16:u16
 * CRC is this project's CRC-16/BUYPASS over every byte from 02 through the
 * final payload byte.  The old F407 additive checksum is not accepted. */
typedef struct
{
  CmdType_t type;
  uint16_t cmd;
  uint16_t err_code;
  uint16_t length;
  uint16_t crc;
  uint16_t crc_recv;
  uint16_t rx_error;
  uint8_t buffer[CMD_FRAME_MAX_LENGTH];
  uint8_t *data;
} cmd_packet_t;

typedef struct cmd_driver_t_
{
  uint32_t args[32];
  bool (*open)(void *args);
  bool (*close)(void *args);
  uint32_t (*available)(void *args);
  bool (*flush)(void *args);
  uint8_t (*read)(void *args);
  uint32_t (*write)(void *args, uint8_t *p_data, uint32_t length);
} cmd_driver_t;

typedef struct
{
  bool is_init;
  bool is_open;
  uint8_t state;
  uint32_t pre_time;
  uint32_t index;
  cmd_driver_t *p_driver;
  cmd_packet_t packet;
} cmd_t;

void cmdInit(cmd_t *p_cmd, cmd_driver_t *p_driver);
bool cmdOpen(cmd_t *p_cmd);
bool cmdClose(cmd_t *p_cmd);
bool cmdIsBusy(cmd_t *p_cmd);
bool cmdReceivePacket(cmd_t *p_cmd);
bool cmdSend(cmd_t *p_cmd, CmdType_t type, uint16_t cmd, uint16_t err_code,
             const uint8_t *p_data, uint32_t length);
bool cmdSendType(cmd_t *p_cmd, CmdType_t type, const uint8_t *p_data, uint32_t length);
bool cmdSendCmd(cmd_t *p_cmd, uint16_t cmd, const uint8_t *p_data, uint32_t length);
bool cmdSendResp(cmd_t *p_cmd, uint16_t cmd, uint16_t err_code,
                 const uint8_t *p_data, uint32_t length);
bool cmdSendCmdRxResp(cmd_t *p_cmd, uint16_t cmd, const uint8_t *p_data,
                      uint32_t length, uint32_t timeout);

#endif

#ifdef __cplusplus
}
#endif

#endif
