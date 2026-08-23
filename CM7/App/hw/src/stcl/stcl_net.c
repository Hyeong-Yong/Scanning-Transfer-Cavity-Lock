#include "stcl_net.h"

#if defined(_USE_HW_STCL) && defined(_USE_HW_CMD) && defined(_USE_HW_ETNET_UDP)
#include "adc.h"
#include "cmd.h"
#include "etnet_udp.h"
#include "stcl.h"

#define STCL_NET_STATUS_SIZE 68U
#define STCL_NET_ADC_CONFIG_SIZE 40U
#define STCL_NET_SCAN_SIZE 56U

static cmd_t g_cmd;
static cmd_driver_t g_driver;
static bool g_streaming = false;
static uint32_t g_last_streamed_seq = 0U;
static uint32_t g_last_capture_completion_seq = 0U;

static bool netOpen(void *args)
{
  uint16_t port = (uint16_t)((uint32_t *)args)[0];
  return etnetUdpOpen(NULL, port);
}

static bool netClose(void *args)
{
  UNUSED(args);
  return etnetUdpClose();
}

static uint32_t netAvailable(void *args)
{
  UNUSED(args);
  return etnetUdpAvailable();
}

static bool netFlush(void *args)
{
  UNUSED(args);
  return etnetUdpFlush();
}

static uint8_t netRead(void *args)
{
  UNUSED(args);
  uint8_t data = 0U;
  etnetUdpRead(&data, 1U);
  return data;
}

static uint32_t netWrite(void *args, uint8_t *data, uint32_t length)
{
  UNUSED(args);
  int32_t written = etnetUdpWrite(data, length);
  return written > 0 ? (uint32_t)written : 0U;
}

static void putU16(uint8_t *data, uint32_t *index, uint16_t value)
{
  data[(*index)++] = (uint8_t)value;
  data[(*index)++] = (uint8_t)(value >> 8);
}

static void putU32(uint8_t *data, uint32_t *index, uint32_t value)
{
  for (uint32_t i = 0U; i < 4U; i++)
  {
    data[(*index)++] = (uint8_t)(value >> (8U * i));
  }
}

static void putU64(uint8_t *data, uint32_t *index, uint64_t value)
{
  for (uint32_t i = 0U; i < 8U; i++)
  {
    data[(*index)++] = (uint8_t)(value >> (8U * i));
  }
}

static void putFloat(uint8_t *data, uint32_t *index, float value)
{
  memcpy(&data[*index], &value, sizeof(value));
  *index += sizeof(value);
}

static void stclNetSendStatus(uint16_t command)
{
  uint8_t data[STCL_NET_STATUS_SIZE];
  uint32_t i = 0U;
  stcl_reference_capture_status_t capture;
  stcl_pi_gains_t gains;
  stcl_reference_t ref;
  adc_acquisition_config_t adc;
  uint32_t stride, roi, fit;
  stclGetReferenceCaptureStatus(&capture);
  stclGetPiGains(&gains);
  stclGetReference(&ref);
  adcGetAcquisitionConfig(&adc);
  stclGetPeakSearchConfig(&stride, &roi, &fit);

  data[i++] = adc.resolution_bits;
  data[i++] = stclGetLockEnable();
  data[i++] = stclGetDacMode();
  data[i++] = capture.reference_valid;
  data[i++] = capture.active;
  data[i++] = capture.settings_dirty;
  data[i++] = capture.loaded_from_flash;
  data[i++] = capture.last_save_ok;
  putU16(data, &i, stclGetThreshold());
  putU16(data, &i, capture.samples_collected);
  putU16(data, &i, capture.target_samples);
  putU16(data, &i, capture.samples_averaged);
  putU32(data, &i, adc.scan_sample_count);
  putU32(data, &i, adc.aggregate_sample_rate_hz);
  putU64(data, &i, adc.sample_period_ps);
  putU32(data, &i, stride);
  putU32(data, &i, roi);
  putU32(data, &i, fit);
  putFloat(data, &i, gains.cavity_kp);
  putFloat(data, &i, gains.cavity_ki);
  putFloat(data, &i, gains.laser_kp);
  putFloat(data, &i, gains.laser_ki);
  putFloat(data, &i, ref.cavity_ref);
  putFloat(data, &i, ref.laser_ref);

  if (i == sizeof(data))
  {
    cmdSendResp(&g_cmd, command, CMD_OK, data, i);
  }
}

static void stclNetSendAdcConfig(uint16_t command)
{
  uint8_t data[STCL_NET_ADC_CONFIG_SIZE];
  uint32_t i = 0U;
  adc_acquisition_config_t adc;
  adcGetAcquisitionConfig(&adc);
  data[i++] = adc.resolution_bits;
  data[i++] = adc.total_cycles_per_adc;
  putU16(data, &i, 0U);
  putU32(data, &i, adc.scan_sample_count);
  putU32(data, &i, adc.timer_period_ticks);
  putU32(data, &i, adc.timer_kernel_hz);
  putU32(data, &i, adc.pair_trigger_hz);
  putU32(data, &i, adc.aggregate_sample_rate_hz);
  putU64(data, &i, adc.pair_period_ps);
  putU64(data, &i, adc.sample_period_ps);
  if (i == sizeof(data))
  {
    cmdSendResp(&g_cmd, command, CMD_OK, data, i);
  }
}

static bool stclNetBuildScan(uint8_t *data, const stcl_scan_result_t *result)
{
  if (data == NULL || result == NULL)
  {
    return false;
  }
  uint32_t i = 0U;
  putFloat(data, &i, result->t_m1_up);
  putFloat(data, &i, result->t_s_up);
  putFloat(data, &i, result->t_m2_up);
  putFloat(data, &i, result->t_m1_dn);
  putFloat(data, &i, result->t_s_dn);
  putFloat(data, &i, result->t_m2_dn);
  putFloat(data, &i, result->r_up);
  putFloat(data, &i, result->r_dn);
  putFloat(data, &i, result->r_final);
  putFloat(data, &i, result->cavity_out_mv);
  putFloat(data, &i, result->laser_out_mv);
  putFloat(data, &i, result->cavity_pos);
  putU32(data, &i, result->scan_seq);
  data[i++] = result->lock_enable;
  data[i++] = result->peaks_valid;
  putU16(data, &i, 0U);
  return i == STCL_NET_SCAN_SIZE;
}

static void stclNetSendScan(CmdType_t type, uint16_t command)
{
  stcl_scan_result_t result;
  uint8_t data[STCL_NET_SCAN_SIZE];
  if (!stclGetLastResult(&result) || !stclNetBuildScan(data, &result))
  {
    if (type == PKT_TYPE_RESP)
    {
      cmdSendResp(&g_cmd, command, ERR_CMD_REJECTED, NULL, 0U);
    }
    return;
  }
  cmdSend(&g_cmd, type, command, CMD_OK, data, sizeof(data));
}

static void stclNetAck(uint16_t command, bool accepted)
{
  cmdSendResp(&g_cmd, command, accepted ? CMD_OK : ERR_CMD_REJECTED, NULL, 0U);
}

static void stclNetProcessPacket(void)
{
  cmd_packet_t *packet = &g_cmd.packet;
  if (packet->rx_error != CMD_OK)
  {
    cmdSendResp(&g_cmd, packet->cmd, packet->rx_error, NULL, 0U);
    return;
  }
  if (packet->type == PKT_TYPE_PING)
  {
    cmdSend(&g_cmd, PKT_TYPE_RESP, packet->cmd, CMD_OK, packet->data, packet->length);
    return;
  }
  if (packet->type != PKT_TYPE_CMD)
  {
    cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_REJECTED, NULL, 0U);
    return;
  }

  switch (packet->cmd)
  {
    case STCL_NET_CMD_GET_STATUS:
      if (packet->length == 0U) stclNetSendStatus(packet->cmd);
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_SET_LOCK:
      stclNetAck(packet->cmd, packet->length == 1U &&
                 stclSetLockEnable(packet->data[0] != 0U));
      break;

    case STCL_NET_CMD_SET_PI_GAINS:
      if (packet->length == sizeof(stcl_pi_gains_t))
      {
        stcl_pi_gains_t gains;
        memcpy(&gains, packet->data, sizeof(gains));
        stclNetAck(packet->cmd, stclSetPiGains(&gains));
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_SET_REFERENCE:
      if (packet->length == sizeof(stcl_reference_t))
      {
        stcl_reference_t ref;
        memcpy(&ref, packet->data, sizeof(ref));
        stclNetAck(packet->cmd, stclSetReference(&ref));
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_SET_DAC_MODE:
      stclNetAck(packet->cmd, packet->length == 1U && stclSetDacMode(packet->data[0]));
      break;

    case STCL_NET_CMD_SET_THRESHOLD:
      if (packet->length == 2U)
      {
        uint16_t threshold = packet->data[0] | ((uint16_t)packet->data[1] << 8);
        stclNetAck(packet->cmd, stclSetThreshold(threshold));
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_STREAM_START:
      if (packet->length == 0U)
      {
        g_streaming = true;
        stclNetAck(packet->cmd, true);
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_STREAM_STOP:
      if (packet->length == 0U)
      {
        g_streaming = false;
        stclNetAck(packet->cmd, true);
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_GET_SCAN_DATA:
      if (packet->length == 0U) stclNetSendScan(PKT_TYPE_RESP, packet->cmd);
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_CAPTURE_REFERENCE:
      stclNetAck(packet->cmd, packet->length == 0U && stclStartReferenceCapture());
      break;

    case STCL_NET_CMD_SAVE_SETTINGS:
      stclNetAck(packet->cmd, packet->length == 0U && stclSaveSettings());
      break;

    case STCL_NET_CMD_SET_SEARCH_CONFIG:
      if (packet->length == 12U)
      {
        uint32_t values[3];
        memcpy(values, packet->data, sizeof(values));
        stclNetAck(packet->cmd, stclSetPeakSearchConfig(values[0], values[1], values[2]));
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_RESTORE_DEFAULTS:
      stclNetAck(packet->cmd, packet->length == 0U && stclRestoreDefaultSettings());
      break;

    case STCL_NET_CMD_GET_ADC_CONFIG:
      if (packet->length == 0U) stclNetSendAdcConfig(packet->cmd);
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_SET_ADC_RESOLUTION:
      if (packet->length == 1U && adcSetResolution(packet->data[0]))
      {
        stclNetSendAdcConfig(packet->cmd);
      }
      else
      {
        cmdSendResp(&g_cmd, packet->cmd,
                    packet->length == 1U ? ERR_CMD_REJECTED : ERR_CMD_BAD_LENGTH,
                    NULL, 0U);
      }
      break;

    default:
      cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_NO_CMD, NULL, 0U);
      break;
  }
}

bool stclNetInit(void)
{
  memset(&g_driver, 0, sizeof(g_driver));
  g_driver.args[0] = HW_ETNET_UDP_PORT;
  g_driver.open = netOpen;
  g_driver.close = netClose;
  g_driver.available = netAvailable;
  g_driver.flush = netFlush;
  g_driver.read = netRead;
  g_driver.write = netWrite;
  cmdInit(&g_cmd, &g_driver);

  stcl_reference_capture_status_t capture;
  stclGetReferenceCaptureStatus(&capture);
  g_last_capture_completion_seq = capture.completion_seq;
  bool ret = cmdOpen(&g_cmd);
  logPrintf("[%s] stclNetInit() UDP/%u CRC16\n", ret ? "OK" : "E_",
            HW_ETNET_UDP_PORT);
  return ret;
}

void stclNetTask(void)
{
  while (cmdReceivePacket(&g_cmd))
  {
    stclNetProcessPacket();
  }

  if (g_streaming)
  {
    stcl_scan_result_t result;
    if (stclGetLastResult(&result) && result.scan_seq != g_last_streamed_seq)
    {
      g_last_streamed_seq = result.scan_seq;
      stclNetSendScan(PKT_TYPE_EVENT, STCL_NET_EVENT_SCAN_DATA);
    }
  }

  stcl_reference_capture_status_t capture;
  stclGetReferenceCaptureStatus(&capture);
  if (capture.completion_seq != g_last_capture_completion_seq)
  {
    g_last_capture_completion_seq = capture.completion_seq;
    uint8_t data[16];
    uint32_t i = 0U;
    stcl_reference_t ref;
    stclGetReference(&ref);
    data[i++] = capture.reference_valid;
    data[i++] = capture.last_save_ok;
    putU16(data, &i, capture.samples_averaged);
    putFloat(data, &i, ref.cavity_ref);
    putFloat(data, &i, ref.laser_ref);
    putU32(data, &i, capture.completion_seq);
    cmdSend(&g_cmd, PKT_TYPE_EVENT, STCL_NET_EVENT_REFERENCE_DONE, CMD_OK, data, i);
  }
}

#endif
