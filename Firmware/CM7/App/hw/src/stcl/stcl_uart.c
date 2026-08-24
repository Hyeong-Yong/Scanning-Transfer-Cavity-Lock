/*
 * stcl_uart.c
 *
 * PC <-> MCU protocol for STCL, bound directly to _DEF_UART2 (USB-CDC).
 *
 * Wire format (little-endian, STX/CRC16/ETX framing like ovtoct/galvano):
 *
 *   STX(1) | LEN_L(1) | LEN_H(1) | INST(1) | DATA(LEN bytes) | CRC_L(1) | CRC_H(1) | ETX(1)
 *
 *   LEN       = length of DATA only (0..HW_STCL_UART_PKT_BUF_MAX-7)
 *   CRC       = crc16_compute() over STX..DATA (i.e. the first 4+LEN bytes)
 *
 * Host -> MCU instructions:
 *   0x01 GET_STATUS        (no data)
 *   0x02 SET_LOCK_ENABLE   (1 byte:  0/1)
 *   0x03 SET_PI_GAINS      (16 bytes: f32 cavity_kp, cavity_ki, laser_kp, laser_ki)
 *   0x04 SET_REFERENCE     (8 bytes:  f32 cavity_ref, laser_ref)
 *   0x05 SET_DAC_MODE      (1 byte:   0=internal, 1=external DAC8562)
 *   0x06 SET_THRESHOLD     (2 bytes:  u16 threshold in active ADC-resolution LSB;
 *                                      paired 12/16-bit value updates automatically)
 *   0x07 STREAM_START      (no data)
 *   0x08 STREAM_STOP       (no data)
 *   0x09 GET_SCAN_DATA     (no data, one-shot)
 *   0x0A CAPTURE_REFERENCE (no data; average 10 complete scans, then save)
 *   0x0B SAVE_SETTINGS     (no data; rejected while lock/capture is active)
 *   0x0C SET_SEARCH_CONFIG (12 bytes: u32 stride, roi_half_width, fit_half_width)
 *   0x0D RESTORE_DEFAULTS  (no data; also invalidates the reference)
 *
 * MCU -> Host instructions:
 *   0x81 SCAN_DATA (50 bytes: f32 t_m1_up,t_s_up,t_m2_up,t_m1_dn,t_s_dn,t_m2_dn,
 *                              r_up,r_dn,r_final,cavity_out_mv,laser_out_mv (44),
 *                   u8 lock_enable (1), u8 peaks_valid (1, bit0..2=up M1/S/M2 found,
 *                   bit3..5=down M2/S/M1 found), u32 scan_seq (4))
 *   0x82 STATUS    (55 bytes: original 28-byte prefix, then u32 stride/roi/fit,
 *                   u8 ref_valid/capture_active/settings_dirty/flash_loaded/
 *                   last_save_ok, u16 collected/target/averaged, u32 completion_seq)
 *   0x83 REFERENCE_CAPTURED
 *                  (16 bytes: u8 ref_valid,last_save_ok,u16 averaged,
 *                   f32 cavity_ref,laser_ref,u32 completion_seq)
 *   0x8F ACK       (2 bytes: u8 orig_inst, u8 ok)
 */
#include "stcl_uart.h"

#ifdef _USE_HW_STCL
#include "stcl.h"
#include "uart.h"
#include "crc.h"
#include <stddef.h>

enum
{
  INST_GET_STATUS      = 0x01,
  INST_SET_LOCK_ENABLE  = 0x02,
  INST_SET_PI_GAINS     = 0x03,
  INST_SET_REFERENCE    = 0x04,
  INST_SET_DAC_MODE     = 0x05,
  INST_SET_THRESHOLD    = 0x06,
  INST_STREAM_START     = 0x07,
  INST_STREAM_STOP      = 0x08,
  INST_GET_SCAN_DATA    = 0x09,
  INST_CAPTURE_REFERENCE = 0x0A,
  INST_SAVE_SETTINGS     = 0x0B,
  INST_SET_SEARCH_CONFIG = 0x0C,
  INST_RESTORE_DEFAULTS  = 0x0D,

  INST_SCAN_DATA        = 0x81,
  INST_STATUS           = 0x82,
  INST_REFERENCE_CAPTURED = 0x83,
  INST_ACK              = 0x8F,
};

enum
{
  STATE_HEADER = 0,
  STATE_LEN_L,
  STATE_LEN_H,
  STATE_INST,
  STATE_DATA,
  STATE_CRC_L,
  STATE_CRC_H,
  STATE_END,
};

#define STCL_UART_BUF_MAX   HW_STCL_UART_PKT_BUF_MAX
#define STCL_STATUS_DATA_SIZE  59U   /* +4: laser_kd was added to stcl_pi_gains_t */

_Static_assert(STCL_STATUS_DATA_SIZE + 7U <= STCL_UART_BUF_MAX,
               "STCL status frame exceeds the protocol buffer");
_Static_assert(offsetof(stcl_scan_result_t, lock_enable) == 11U * sizeof(float),
               "STCL scan wire prefix no longer matches stcl_scan_result_t");

static uint8_t  rx_state = STATE_HEADER;
static uint8_t  rx_buf[STCL_UART_BUF_MAX];   // STX, LEN_L, LEN_H, INST, DATA...
static uint16_t rx_head_len = 0;              // DATA length from LEN_L/LEN_H
static uint16_t rx_data_pos = 0;
static uint16_t rx_crc = 0;

static bool     g_streaming = false;
static uint32_t g_last_streamed_seq = 0xFFFFFFFF;
static uint32_t g_last_capture_completion_seq = 0U;

static void stclUartOnPacket(uint8_t inst, const uint8_t *data, uint16_t len);
static void stclUartSendAck(uint8_t orig_inst, bool ok);
static void stclUartSendStatus(void);
static void stclUartSendScanData(const stcl_scan_result_t *r);
static void stclUartSendReferenceCaptured(const stcl_reference_capture_status_t *capture);

static uint32_t stclUartBuildFrame(uint8_t *out, uint8_t inst, const uint8_t *data, uint16_t data_len)
{
  uint32_t i = 0;

  out[i++] = STX;
  out[i++] = (uint8_t)(data_len & 0xFF);
  out[i++] = (uint8_t)((data_len >> 8) & 0xFF);
  out[i++] = inst;
  memcpy(&out[i], data, data_len);
  i += data_len;

  uint16_t crc = crc16_compute(out, i);
  out[i++] = (uint8_t)(crc & 0xFF);
  out[i++] = (uint8_t)((crc >> 8) & 0xFF);
  out[i++] = ETX;

  return i;
}

static void stclUartProcessByte(uint8_t rx_data)
{
  switch (rx_state)
  {
  case STATE_HEADER:
    if (rx_data == STX)
    {
      rx_buf[0] = rx_data;
      rx_state = STATE_LEN_L;
    }
    break;

  case STATE_LEN_L:
    rx_buf[1] = rx_data;
    rx_state = STATE_LEN_H;
    break;

  case STATE_LEN_H:
    rx_buf[2] = rx_data;
    rx_head_len = rx_buf[1] | (rx_buf[2] << 8);
    if (rx_head_len > STCL_UART_BUF_MAX - 7)
    {
      rx_state = STATE_HEADER;   // malformed / too large, resync
      break;
    }
    rx_state = STATE_INST;
    break;

  case STATE_INST:
    rx_buf[3] = rx_data;
    rx_data_pos = 0;
    rx_state = (rx_head_len > 0) ? STATE_DATA : STATE_CRC_L;
    break;

  case STATE_DATA:
    rx_buf[4 + rx_data_pos] = rx_data;
    rx_data_pos++;
    if (rx_data_pos == rx_head_len)
    {
      rx_state = STATE_CRC_L;
    }
    break;

  case STATE_CRC_L:
    rx_crc = rx_data;
    rx_state = STATE_CRC_H;
    break;

  case STATE_CRC_H:
    rx_crc |= (uint16_t)rx_data << 8;
    rx_state = STATE_END;
    break;

  case STATE_END:
    if (rx_data == ETX)
    {
      uint16_t crc = crc16_compute(rx_buf, 4 + rx_head_len);
      if (crc == rx_crc)
      {
        stclUartOnPacket(rx_buf[3], &rx_buf[4], rx_head_len);
      }
    }
    rx_state = STATE_HEADER;
    break;

  default:
    rx_state = STATE_HEADER;
    break;
  }
}

static void stclUartOnPacket(uint8_t inst, const uint8_t *data, uint16_t len)
{
  switch (inst)
  {
  case INST_GET_STATUS:
    stclUartSendStatus();
    break;

  case INST_SET_LOCK_ENABLE:
    if (len == 1U)
    {
      stclUartSendAck(inst, stclSetLockEnable(data[0] != 0U));
    }
    else
    {
      stclUartSendAck(inst, false);
    }
    break;

  case INST_SET_PI_GAINS:
    if (len == sizeof(stcl_pi_gains_t))
    {
      stcl_pi_gains_t gains;
      memcpy(&gains, data, sizeof(gains));
      stclUartSendAck(inst, stclSetPiGains(&gains));
    }
    else
    {
      stclUartSendAck(inst, false);
    }
    break;

  case INST_SET_REFERENCE:
    if (len == sizeof(stcl_reference_t))
    {
      stcl_reference_t ref;
      memcpy(&ref, data, sizeof(ref));
      stclUartSendAck(inst, stclSetReference(&ref));
    }
    else
    {
      stclUartSendAck(inst, false);
    }
    break;

  case INST_SET_DAC_MODE:
    if (len == 1U)
    {
      stclUartSendAck(inst, stclSetDacMode(data[0]));
    }
    else
    {
      stclUartSendAck(inst, false);
    }
    break;

  case INST_SET_THRESHOLD:
    if (len == 2U)
    {
      uint16_t threshold = data[0] | (data[1] << 8);
      stclUartSendAck(inst, stclSetThreshold(threshold));
    }
    else
    {
      stclUartSendAck(inst, false);
    }
    break;

  case INST_STREAM_START:
    g_streaming = true;
    stclUartSendAck(inst, true);
    break;

  case INST_STREAM_STOP:
    g_streaming = false;
    stclUartSendAck(inst, true);
    break;

  case INST_GET_SCAN_DATA:
  {
    stcl_scan_result_t r;
    if (stclGetLastResult(&r))
    {
      stclUartSendScanData(&r);
    }
    else
    {
      stclUartSendAck(inst, false);
    }
    break;
  }

  case INST_CAPTURE_REFERENCE:
    stclUartSendAck(inst, len == 0U && stclStartReferenceCapture());
    break;

  case INST_SAVE_SETTINGS:
    stclUartSendAck(inst, len == 0U && stclSaveSettings());
    break;

  case INST_SET_SEARCH_CONFIG:
    if (len == 3U * sizeof(uint32_t))
    {
      uint32_t values[3];
      memcpy(values, data, sizeof(values));
      stclUartSendAck(inst, stclSetPeakSearchConfig(values[0], values[1], values[2]));
    }
    else
    {
      stclUartSendAck(inst, false);
    }
    break;

  case INST_RESTORE_DEFAULTS:
    stclUartSendAck(inst, len == 0U && stclRestoreDefaultSettings());
    break;

  default:
    stclUartSendAck(inst, false);
    break;
  }
}

static void stclUartSendAck(uint8_t orig_inst, bool ok)
{
  uint8_t data[2] = { orig_inst, (uint8_t)(ok ? 1 : 0) };
  uint8_t frame[16];
  uint32_t len = stclUartBuildFrame(frame, INST_ACK, data, sizeof(data));
  uartWrite(_DEF_UART2, frame, len);
}

static void stclUartSendStatus(void)
{
  stcl_pi_gains_t  gains;
  stcl_reference_t ref;
  stclGetPiGains(&gains);
  stclGetReference(&ref);

  stcl_reference_capture_status_t capture;
  stclGetReferenceCaptureStatus(&capture);

  uint8_t  data[STCL_STATUS_DATA_SIZE];
  uint32_t i = 0;

  data[i++] = stclGetLockEnable() ? 1 : 0;
  data[i++] = stclGetDacMode();

  uint16_t threshold = stclGetThreshold();
  data[i++] = (uint8_t)(threshold & 0xFF);
  data[i++] = (uint8_t)((threshold >> 8) & 0xFF);

  memcpy(&data[i], &gains, sizeof(gains));
  i += sizeof(gains);
  memcpy(&data[i], &ref, sizeof(ref));
  i += sizeof(ref);

  uint32_t stride, roi, fit;
  stclGetPeakSearchConfig(&stride, &roi, &fit);
  memcpy(&data[i], &stride, sizeof(stride)); i += sizeof(stride);
  memcpy(&data[i], &roi, sizeof(roi));       i += sizeof(roi);
  memcpy(&data[i], &fit, sizeof(fit));       i += sizeof(fit);

  data[i++] = capture.reference_valid;
  data[i++] = capture.active;
  data[i++] = capture.settings_dirty;
  data[i++] = capture.loaded_from_flash;
  data[i++] = capture.last_save_ok;
  memcpy(&data[i], &capture.samples_collected, sizeof(capture.samples_collected));
  i += sizeof(capture.samples_collected);
  memcpy(&data[i], &capture.target_samples, sizeof(capture.target_samples));
  i += sizeof(capture.target_samples);
  memcpy(&data[i], &capture.samples_averaged, sizeof(capture.samples_averaged));
  i += sizeof(capture.samples_averaged);
  memcpy(&data[i], &capture.completion_seq, sizeof(capture.completion_seq));
  i += sizeof(capture.completion_seq);

  if (i != sizeof(data))
  {
    return;
  }

  uint8_t frame[STCL_UART_BUF_MAX];
  uint32_t len = stclUartBuildFrame(frame, INST_STATUS, data, (uint16_t)i);
  uartWrite(_DEF_UART2, frame, len);
}

static void stclUartSendReferenceCaptured(const stcl_reference_capture_status_t *capture)
{
  stcl_reference_t ref;
  stclGetReference(&ref);

  uint8_t data[16];
  uint32_t i = 0U;
  data[i++] = capture->reference_valid;
  data[i++] = capture->last_save_ok;
  memcpy(&data[i], &capture->samples_averaged, sizeof(capture->samples_averaged));
  i += sizeof(capture->samples_averaged);
  memcpy(&data[i], &ref, sizeof(ref));
  i += sizeof(ref);
  memcpy(&data[i], &capture->completion_seq, sizeof(capture->completion_seq));
  i += sizeof(capture->completion_seq);

  uint8_t frame[STCL_UART_BUF_MAX];
  uint32_t len = stclUartBuildFrame(frame, INST_REFERENCE_CAPTURED, data, (uint16_t)i);
  uartWrite(_DEF_UART2, frame, len);
}

static void stclUartSendScanData(const stcl_scan_result_t *r)
{
  // stcl_scan_result_t's leading 11 members are float, in wire order, so they
  // can be copied out directly without an intermediate array.
  #define STCL_SCAN_DATA_FLOATS_SIZE  (11 * sizeof(float))

  uint8_t  data[STCL_SCAN_DATA_FLOATS_SIZE + 1 + 1 + 4];
  uint32_t i = 0;

  memcpy(&data[i], r, STCL_SCAN_DATA_FLOATS_SIZE);
  i += STCL_SCAN_DATA_FLOATS_SIZE;
  data[i++] = r->lock_enable;
  data[i++] = r->peaks_valid;
  memcpy(&data[i], &r->scan_seq, sizeof(r->scan_seq));
  i += sizeof(r->scan_seq);

  uint8_t frame[STCL_UART_BUF_MAX];
  uint32_t len = stclUartBuildFrame(frame, INST_SCAN_DATA, data, (uint16_t)i);
  uartWrite(_DEF_UART2, frame, len);

  #undef STCL_SCAN_DATA_FLOATS_SIZE
}

bool stclUartOpen(uint32_t baud)
{
  rx_state = STATE_HEADER;
  stcl_reference_capture_status_t capture;
  stclGetReferenceCaptureStatus(&capture);
  g_last_capture_completion_seq = capture.completion_seq;
  return uartOpen(_DEF_UART2, baud);
}

void stclUartTask(void)
{
  while (uartAvailable(_DEF_UART2) > 0)
  {
    stclUartProcessByte(uartRead(_DEF_UART2));
  }

  if (g_streaming)
  {
    stcl_scan_result_t r;
    if (stclGetLastResult(&r) && r.scan_seq != g_last_streamed_seq)
    {
      g_last_streamed_seq = r.scan_seq;
      stclUartSendScanData(&r);
    }
  }

  stcl_reference_capture_status_t capture;
  stclGetReferenceCaptureStatus(&capture);
  if (capture.completion_seq != g_last_capture_completion_seq)
  {
    g_last_capture_completion_seq = capture.completion_seq;
    stclUartSendReferenceCaptured(&capture);
  }
}

#endif
