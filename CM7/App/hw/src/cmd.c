#include "cmd.h"

#ifdef _USE_HW_CMD
#include "crc.h"

#define CMD_STX0 0x02U
#define CMD_STX1 0xFDU
#define CMD_RX_TIMEOUT_MS 100U

enum
{
  CMD_STATE_WAIT_STX0 = 0,
  CMD_STATE_WAIT_STX1,
  CMD_STATE_WAIT_TYPE,
  CMD_STATE_WAIT_CMD_L,
  CMD_STATE_WAIT_CMD_H,
  CMD_STATE_WAIT_ERR_L,
  CMD_STATE_WAIT_ERR_H,
  CMD_STATE_WAIT_LENGTH_L,
  CMD_STATE_WAIT_LENGTH_H,
  CMD_STATE_WAIT_DATA,
  CMD_STATE_WAIT_CRC_L,
  CMD_STATE_WAIT_CRC_H,
};

static void cmdResetRx(cmd_t *p_cmd)
{
  p_cmd->state = CMD_STATE_WAIT_STX0;
  p_cmd->index = 0U;
}

void cmdInit(cmd_t *p_cmd, cmd_driver_t *p_driver)
{
  if (p_cmd == NULL)
  {
    return;
  }

  memset(p_cmd, 0, sizeof(*p_cmd));
  p_cmd->p_driver = p_driver;
  p_cmd->packet.data = &p_cmd->packet.buffer[CMD_FRAME_HEADER_LENGTH];
  p_cmd->is_init = true;
  cmdResetRx(p_cmd);
}

bool cmdOpen(cmd_t *p_cmd)
{
  if (p_cmd == NULL || !p_cmd->is_init || p_cmd->p_driver == NULL ||
      p_cmd->p_driver->open == NULL)
  {
    return false;
  }

  p_cmd->is_open = p_cmd->p_driver->open(p_cmd->p_driver->args);
  cmdResetRx(p_cmd);
  p_cmd->pre_time = millis();
  return p_cmd->is_open;
}

bool cmdClose(cmd_t *p_cmd)
{
  if (p_cmd == NULL || p_cmd->p_driver == NULL)
  {
    return false;
  }

  bool ret = p_cmd->p_driver->close == NULL ||
             p_cmd->p_driver->close(p_cmd->p_driver->args);
  p_cmd->is_open = false;
  cmdResetRx(p_cmd);
  return ret;
}

bool cmdIsBusy(cmd_t *p_cmd)
{
  return p_cmd != NULL && p_cmd->state != CMD_STATE_WAIT_STX0;
}

bool cmdReceivePacket(cmd_t *p_cmd)
{
  if (p_cmd == NULL || !p_cmd->is_open || p_cmd->p_driver == NULL ||
      p_cmd->p_driver->available == NULL || p_cmd->p_driver->read == NULL)
  {
    return false;
  }

  while (p_cmd->p_driver->available(p_cmd->p_driver->args) > 0U)
  {
    uint8_t rx = p_cmd->p_driver->read(p_cmd->p_driver->args);

    if (p_cmd->state != CMD_STATE_WAIT_STX0 &&
        (millis() - p_cmd->pre_time) >= CMD_RX_TIMEOUT_MS)
    {
      cmdResetRx(p_cmd);
    }
    p_cmd->pre_time = millis();

    switch (p_cmd->state)
    {
      case CMD_STATE_WAIT_STX0:
        if (rx == CMD_STX0)
        {
          p_cmd->packet.buffer[0] = rx;
          p_cmd->packet.rx_error = CMD_OK;
          p_cmd->state = CMD_STATE_WAIT_STX1;
        }
        break;

      case CMD_STATE_WAIT_STX1:
        if (rx == CMD_STX1)
        {
          p_cmd->packet.buffer[1] = rx;
          p_cmd->state = CMD_STATE_WAIT_TYPE;
        }
        else
        {
          cmdResetRx(p_cmd);
        }
        break;

      case CMD_STATE_WAIT_TYPE:
        p_cmd->packet.buffer[2] = rx;
        p_cmd->packet.type = (CmdType_t)rx;
        p_cmd->state = CMD_STATE_WAIT_CMD_L;
        break;

      case CMD_STATE_WAIT_CMD_L:
        p_cmd->packet.buffer[3] = rx;
        p_cmd->packet.cmd = rx;
        p_cmd->state = CMD_STATE_WAIT_CMD_H;
        break;

      case CMD_STATE_WAIT_CMD_H:
        p_cmd->packet.buffer[4] = rx;
        p_cmd->packet.cmd |= (uint16_t)rx << 8;
        p_cmd->state = CMD_STATE_WAIT_ERR_L;
        break;

      case CMD_STATE_WAIT_ERR_L:
        p_cmd->packet.buffer[5] = rx;
        p_cmd->packet.err_code = rx;
        p_cmd->state = CMD_STATE_WAIT_ERR_H;
        break;

      case CMD_STATE_WAIT_ERR_H:
        p_cmd->packet.buffer[6] = rx;
        p_cmd->packet.err_code |= (uint16_t)rx << 8;
        p_cmd->state = CMD_STATE_WAIT_LENGTH_L;
        break;

      case CMD_STATE_WAIT_LENGTH_L:
        p_cmd->packet.buffer[7] = rx;
        p_cmd->packet.length = rx;
        p_cmd->state = CMD_STATE_WAIT_LENGTH_H;
        break;

      case CMD_STATE_WAIT_LENGTH_H:
        p_cmd->packet.buffer[8] = rx;
        p_cmd->packet.length |= (uint16_t)rx << 8;
        p_cmd->index = 0U;
        if (p_cmd->packet.length > CMD_MAX_DATA_LENGTH)
        {
          p_cmd->packet.rx_error = ERR_CMD_MAX_LENGTH;
          cmdResetRx(p_cmd);
          return true;
        }
        p_cmd->state = (p_cmd->packet.length == 0U) ?
                       CMD_STATE_WAIT_CRC_L : CMD_STATE_WAIT_DATA;
        break;

      case CMD_STATE_WAIT_DATA:
        p_cmd->packet.data[p_cmd->index++] = rx;
        if (p_cmd->index >= p_cmd->packet.length)
        {
          p_cmd->state = CMD_STATE_WAIT_CRC_L;
        }
        break;

      case CMD_STATE_WAIT_CRC_L:
        p_cmd->packet.crc_recv = rx;
        p_cmd->state = CMD_STATE_WAIT_CRC_H;
        break;

      case CMD_STATE_WAIT_CRC_H:
        p_cmd->packet.crc_recv |= (uint16_t)rx << 8;
        p_cmd->packet.crc = crc16_compute(p_cmd->packet.buffer,
                                          CMD_FRAME_HEADER_LENGTH + p_cmd->packet.length);
        if (p_cmd->packet.crc != p_cmd->packet.crc_recv)
        {
          p_cmd->packet.rx_error = ERR_CMD_CRC;
        }
        cmdResetRx(p_cmd);
        return true;

      default:
        cmdResetRx(p_cmd);
        break;
    }
  }

  return false;
}

bool cmdSend(cmd_t *p_cmd, CmdType_t type, uint16_t command, uint16_t err_code,
             const uint8_t *p_data, uint32_t length)
{
  if (p_cmd == NULL || !p_cmd->is_open || p_cmd->p_driver == NULL ||
      p_cmd->p_driver->write == NULL || length > CMD_MAX_DATA_LENGTH ||
      (length > 0U && p_data == NULL))
  {
    return false;
  }

  uint8_t *out = p_cmd->packet.buffer;
  uint32_t i = 0U;
  out[i++] = CMD_STX0;
  out[i++] = CMD_STX1;
  out[i++] = (uint8_t)type;
  out[i++] = (uint8_t)command;
  out[i++] = (uint8_t)(command >> 8);
  out[i++] = (uint8_t)err_code;
  out[i++] = (uint8_t)(err_code >> 8);
  out[i++] = (uint8_t)length;
  out[i++] = (uint8_t)(length >> 8);
  if (length > 0U)
  {
    memcpy(&out[i], p_data, length);
    i += length;
  }

  uint16_t crc = crc16_compute(out, i);
  out[i++] = (uint8_t)crc;
  out[i++] = (uint8_t)(crc >> 8);
  return p_cmd->p_driver->write(p_cmd->p_driver->args, out, i) == i;
}

bool cmdSendType(cmd_t *p_cmd, CmdType_t type, const uint8_t *p_data, uint32_t length)
{
  return cmdSend(p_cmd, type, 0U, CMD_OK, p_data, length);
}

bool cmdSendCmd(cmd_t *p_cmd, uint16_t command, const uint8_t *p_data, uint32_t length)
{
  return cmdSend(p_cmd, PKT_TYPE_CMD, command, CMD_OK, p_data, length);
}

bool cmdSendResp(cmd_t *p_cmd, uint16_t command, uint16_t err_code,
                 const uint8_t *p_data, uint32_t length)
{
  return cmdSend(p_cmd, PKT_TYPE_RESP, command, err_code, p_data, length);
}

bool cmdSendCmdRxResp(cmd_t *p_cmd, uint16_t command, const uint8_t *p_data,
                      uint32_t length, uint32_t timeout)
{
  if (!cmdSendCmd(p_cmd, command, p_data, length))
  {
    return false;
  }

  uint32_t start = millis();
  while ((millis() - start) < timeout)
  {
    if (cmdReceivePacket(p_cmd))
    {
      return p_cmd->packet.rx_error == CMD_OK;
    }
  }
  p_cmd->packet.rx_error = ERR_CMD_RX_TIMEOUT;
  return false;
}

#endif
