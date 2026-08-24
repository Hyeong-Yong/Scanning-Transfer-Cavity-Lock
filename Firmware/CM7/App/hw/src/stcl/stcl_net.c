/*
 * stcl_net.c
 *
 * STCL control/telemetry server on UDP port HW_ETNET_UDP_PORT, protocol v2.
 *
 * Real-time contract: every function here runs in main-loop context (see
 * apMain()), the same context as stclProcessScan(). That is deliberate — it
 * means the scan result and the waveform snapshot can be read without locks,
 * and it also means nothing here may block: one waveform chunk is sent per
 * stclNetTask() call so a 1024-bin envelope never delays adcTask() past the
 * 10 ms DMA deadline.
 */
#include "stcl_net.h"

#if defined(_USE_HW_STCL) && defined(_USE_HW_CMD) && defined(_USE_HW_ETNET_UDP)
#include "adc.h"
#include "cmd.h"
#include "etnet.h"
#include "etnet_udp.h"
#include "stcl.h"

#define STCL_NET_STATUS_SIZE      96U
#define STCL_NET_ADC_CONFIG_SIZE  40U
#define STCL_NET_SCAN_SIZE        96U
#define STCL_NET_DIAG_SIZE        48U
#define STCL_NET_WAVE_HEADER_SIZE 28U
#define STCL_NET_WAVE_CHUNK_BINS  HW_STCL_WAVEFORM_CHUNK_BINS

/* The largest single payload the board ever emits. Keeping it under
 * HW_CMD_MAX_DATA_LENGTH also keeps the datagram inside one Ethernet frame. */
#define STCL_NET_WAVE_PAYLOAD_MAX (STCL_NET_WAVE_HEADER_SIZE + (2U * STCL_NET_WAVE_CHUNK_BINS))
_Static_assert(STCL_NET_WAVE_PAYLOAD_MAX <= HW_CMD_MAX_DATA_LENGTH,
               "Waveform chunk exceeds the CMD payload limit");

static cmd_t g_cmd;
static cmd_driver_t g_driver;
static bool g_stream_scan = false;
static uint32_t g_last_streamed_seq = 0U;
static uint32_t g_last_capture_completion_seq = 0U;

/* Waveform shipping state: which bin the next chunk starts at, and a counter
 * the PC can read through GET_DIAG to see the envelope path is alive. */
static uint16_t g_wave_tx_offset = 0U;
static uint32_t g_wave_tx_chunks = 0U;
static uint8_t  g_wave_payload[STCL_NET_WAVE_PAYLOAD_MAX];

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

static uint16_t stclNetStreamFlags(void)
{
  uint16_t flags = 0U;
  if (g_stream_scan)                     flags |= STCL_NET_STREAM_FLAG_SCAN;
  if (stclGetWaveformStreamEnabled())    flags |= STCL_NET_STREAM_FLAG_WAVEFORM;
  return flags;
}

static void stclNetLinkInfo(uint8_t *link_up, uint8_t *dhcp)
{
  etnet_info_t info;
  *link_up = etnetIsLink() ? 1U : 0U;
  *dhcp = (etnetGetInfo(&info) && info.dhcp) ? 1U : 0U;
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
  uint16_t wave_bins, wave_interval;
  uint8_t link_up, dhcp;

  stclGetReferenceCaptureStatus(&capture);
  stclGetPiGains(&gains);
  stclGetReference(&ref);
  adcGetAcquisitionConfig(&adc);
  stclGetPeakSearchConfig(&stride, &roi, &fit);
  stclGetWaveformConfig(&wave_bins, &wave_interval);
  stclNetLinkInfo(&link_up, &dhcp);

  data[i++] = adc.resolution_bits;
  data[i++] = stclGetLockEnable() ? 1U : 0U;
  data[i++] = stclGetDacMode();
  data[i++] = capture.reference_valid;
  data[i++] = capture.active;
  data[i++] = capture.settings_dirty;
  data[i++] = capture.loaded_from_flash;
  data[i++] = capture.last_save_ok;
  putU16(data, &i, stclGetThreshold());
  putU16(data, &i, stclGetThresholdLow());
  putU16(data, &i, capture.samples_collected);
  putU16(data, &i, capture.target_samples);
  putU16(data, &i, capture.samples_averaged);
  putU16(data, &i, stclNetStreamFlags());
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
  putFloat(data, &i, gains.laser_kd);
  putFloat(data, &i, ref.cavity_ref);
  putFloat(data, &i, ref.laser_ref);
  putU16(data, &i, wave_bins);
  putU16(data, &i, wave_interval);
  putU32(data, &i, stclGetScanSeq());
  putU32(data, &i, millis());
  putU16(data, &i, STCL_NET_FW_VERSION);
  data[i++] = link_up;
  data[i++] = dhcp;
  putU32(data, &i, 0U);           /* reserved */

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

static void stclNetSendDiag(uint16_t command)
{
  uint8_t data[STCL_NET_DIAG_SIZE];
  uint32_t i = 0U;
  adc_diag_t adc_diag;
  uint32_t udp_rx = 0U, udp_tx = 0U, udp_drop = 0U;
  uint8_t link_up, dhcp;

  adcGetDiagnostics(&adc_diag);
  etnetUdpGetStats(&udp_rx, &udp_tx, &udp_drop);
  stclNetLinkInfo(&link_up, &dhcp);

  putU32(data, &i, adc_diag.overrun_count);
  putU32(data, &i, adc_diag.pending_drop_count);
  putU32(data, &i, adc_diag.deadline_miss_count);
  putU32(data, &i, adc_diag.process_last_cycles);
  putU32(data, &i, adc_diag.process_max_cycles);
  putU32(data, &i, udp_rx);
  putU32(data, &i, udp_tx);
  putU32(data, &i, udp_drop);
  putU32(data, &i, g_wave_tx_chunks);
  putU32(data, &i, millis());
  putU32(data, &i, stclGetScanSeq());
  putU16(data, &i, STCL_NET_FW_VERSION);
  data[i++] = link_up;
  data[i++] = dhcp;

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

  adc_acquisition_config_t adc;
  adcGetAcquisitionConfig(&adc);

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
  putFloat(data, &i, result->cavity_error);
  putFloat(data, &i, result->laser_error);
  putFloat(data, &i, result->cavity_integral);
  putFloat(data, &i, result->laser_integral);
  for (uint32_t p = 0U; p < 6U; p++)
  {
    putU16(data, &i, result->peak_points[p]);
  }
  putU32(data, &i, adc.scan_sample_count);
  putU64(data, &i, adc.sample_period_ps);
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

/* Sends at most one waveform chunk. Returns true when a chunk went out, so the
 * caller knows the snapshot is still in flight. */
static bool stclNetSendWaveformChunk(void)
{
  uint16_t total_bins = 0U;
  uint32_t scan_seq = 0U;
  uint32_t samples_per_bin = 0U;
  uint32_t scan_samples = 0U;
  uint8_t resolution_bits = 0U;

  const uint16_t *bins = stclWaveformSnapshotGet(&total_bins, &scan_seq,
                                                 &samples_per_bin, &scan_samples,
                                                 &resolution_bits);
  if (bins == NULL || total_bins == 0U)
  {
    g_wave_tx_offset = 0U;
    return false;
  }

  if (g_wave_tx_offset >= total_bins)
  {
    /* Config changed under us (bin count shrank): drop the rest. */
    g_wave_tx_offset = 0U;
    stclWaveformSnapshotRelease();
    return false;
  }

  uint16_t remaining = (uint16_t)(total_bins - g_wave_tx_offset);
  uint16_t count = (remaining > STCL_NET_WAVE_CHUNK_BINS) ?
                   (uint16_t)STCL_NET_WAVE_CHUNK_BINS : remaining;
  bool last = (uint16_t)(g_wave_tx_offset + count) >= total_bins;

  adc_acquisition_config_t adc;
  adcGetAcquisitionConfig(&adc);

  uint32_t i = 0U;
  putU32(g_wave_payload, &i, scan_seq);
  putU16(g_wave_payload, &i, total_bins);
  putU16(g_wave_payload, &i, g_wave_tx_offset);
  putU16(g_wave_payload, &i, count);
  g_wave_payload[i++] = resolution_bits;
  g_wave_payload[i++] = last ? 0x01U : 0x00U;
  putU32(g_wave_payload, &i, samples_per_bin);
  putU64(g_wave_payload, &i, adc.sample_period_ps);
  putU32(g_wave_payload, &i, scan_samples);
  for (uint16_t b = 0U; b < count; b++)
  {
    putU16(g_wave_payload, &i, bins[g_wave_tx_offset + b]);
  }

  bool sent = cmdSend(&g_cmd, PKT_TYPE_EVENT, STCL_NET_EVENT_WAVEFORM, CMD_OK,
                      g_wave_payload, i);
  if (!sent)
  {
    /* No peer yet, or LwIP is out of pbufs. Drop the whole snapshot rather than
     * retrying forever: the next interval produces a fresher one anyway. */
    g_wave_tx_offset = 0U;
    stclWaveformSnapshotRelease();
    return false;
  }

  g_wave_tx_chunks++;
  g_wave_tx_offset = (uint16_t)(g_wave_tx_offset + count);
  if (last)
  {
    g_wave_tx_offset = 0U;
    stclWaveformSnapshotRelease();
  }
  return true;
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
      /* 2 bytes = high only (v1 clients), 4 bytes = the high/low pair. */
      if (packet->length == 2U)
      {
        uint16_t threshold = packet->data[0] | ((uint16_t)packet->data[1] << 8);
        stclNetAck(packet->cmd, stclSetThreshold(threshold));
      }
      else if (packet->length == 4U)
      {
        uint16_t high = packet->data[0] | ((uint16_t)packet->data[1] << 8);
        uint16_t low  = packet->data[2] | ((uint16_t)packet->data[3] << 8);
        stclNetAck(packet->cmd, stclSetThresholdPair(high, low));
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_STREAM_START:
      /* The PC toggles telemetry with this one command pair: empty payload =
       * scan events only, 5-byte payload = flags + waveform bins + interval. */
      if (packet->length == 0U)
      {
        g_stream_scan = true;
        stclSetWaveformStreamEnabled(false);
        stclNetAck(packet->cmd, true);
      }
      else if (packet->length == 5U)
      {
        uint8_t flags = packet->data[0];
        uint16_t bins = packet->data[1] | ((uint16_t)packet->data[2] << 8);
        uint16_t interval = packet->data[3] | ((uint16_t)packet->data[4] << 8);
        stclSetWaveformConfig(bins, interval);
        g_stream_scan = (flags & STCL_NET_STREAM_FLAG_SCAN) != 0U;
        stclSetWaveformStreamEnabled((flags & STCL_NET_STREAM_FLAG_WAVEFORM) != 0U);
        g_wave_tx_offset = 0U;
        stclNetAck(packet->cmd, true);
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_STREAM_STOP:
      if (packet->length == 0U)
      {
        g_stream_scan = false;
        stclSetWaveformStreamEnabled(false);
        g_wave_tx_offset = 0U;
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
        g_wave_tx_offset = 0U;
        stclNetSendAdcConfig(packet->cmd);
      }
      else
      {
        cmdSendResp(&g_cmd, packet->cmd,
                    packet->length == 1U ? ERR_CMD_REJECTED : ERR_CMD_BAD_LENGTH,
                    NULL, 0U);
      }
      break;

    case STCL_NET_CMD_SET_WAVEFORM_CONFIG:
      if (packet->length == 4U)
      {
        uint16_t bins = packet->data[0] | ((uint16_t)packet->data[1] << 8);
        uint16_t interval = packet->data[2] | ((uint16_t)packet->data[3] << 8);
        g_wave_tx_offset = 0U;
        stclNetAck(packet->cmd, stclSetWaveformConfig(bins, interval));
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_GET_DIAG:
      if (packet->length == 0U) stclNetSendDiag(packet->cmd);
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
      break;

    case STCL_NET_CMD_GET_WAVEFORM:
      /* Answer first, then arm: the client must see the OK before the chunks,
       * and a single request works even with streaming off. */
      if (packet->length == 0U)
      {
        cmdSendResp(&g_cmd, packet->cmd, CMD_OK, NULL, 0U);
        stclRequestWaveformOnce();
      }
      else cmdSendResp(&g_cmd, packet->cmd, ERR_CMD_BAD_LENGTH, NULL, 0U);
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
  logPrintf("[%s] stclNetInit() UDP/%u CRC16 protocol v%u.%u\n", ret ? "OK" : "E_",
            HW_ETNET_UDP_PORT, STCL_NET_FW_VERSION >> 8,
            STCL_NET_FW_VERSION & 0xFFU);
  return ret;
}

void stclNetTask(void)
{
  while (cmdReceivePacket(&g_cmd))
  {
    stclNetProcessPacket();
  }

  if (g_stream_scan)
  {
    stcl_scan_result_t result;
    if (stclGetLastResult(&result) && result.scan_seq != g_last_streamed_seq)
    {
      g_last_streamed_seq = result.scan_seq;
      stclNetSendScan(PKT_TYPE_EVENT, STCL_NET_EVENT_SCAN_DATA);
    }
  }

  /* One chunk per pass. The main loop turns over far faster than the 10 ms scan
   * period, so a 1024-bin envelope (3 chunks) still leaves the DMA deadline
   * untouched, and a slow link cannot starve adcTask(). */
  if (stclWaveformSnapshotReady())
  {
    (void)stclNetSendWaveformChunk();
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
