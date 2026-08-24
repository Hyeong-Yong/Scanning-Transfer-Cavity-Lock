#include "etnet_udp.h"

#ifdef _USE_HW_ETNET_UDP
#include "cli.h"
#include "qbuffer.h"
#include "lwip/pbuf.h"
#include "lwip/udp.h"

#define ETNET_UDP_RX_LENGTH 2048U
#define ETNET_UDP_FRAME_HEADER_LENGTH 9U
#define ETNET_UDP_FRAME_CRC_LENGTH    2U

static void cliUdp(cli_args_t *args);
static void etnetUdpReceiveCallback(void *arg, struct udp_pcb *pcb, struct pbuf *p,
                                    const ip_addr_t *addr, u16_t port);

static struct udp_pcb *g_pcb = NULL;
static bool g_open = false;
static bool g_peer_valid = false;
static ip_addr_t g_peer_addr;
static uint16_t g_peer_port = 0U;
static uint8_t g_rx_buf[ETNET_UDP_RX_LENGTH];
static qbuffer_t g_rx_q;
static uint32_t g_rx_packets = 0U;
static uint32_t g_rx_drops = 0U;
static uint32_t g_tx_packets = 0U;

bool etnetUdpInit(void)
{
  qbufferCreate(&g_rx_q, g_rx_buf, sizeof(g_rx_buf));
#ifdef _USE_HW_CLI
  cliAdd("udp", cliUdp);
#endif
  logPrintf("[OK] etnetUdpInit()\n");
  return true;
}

bool etnetUdpOpen(const ip_addr_t *ip_addr, uint16_t port)
{
  if (port == 0U)
  {
    return false;
  }
  if (g_open)
  {
    return true;
  }

  g_pcb = udp_new_ip_type(IPADDR_TYPE_V4);
  if (g_pcb == NULL)
  {
    return false;
  }

  err_t err = udp_bind(g_pcb, IP4_ADDR_ANY, port);
  if (err != ERR_OK)
  {
    udp_remove(g_pcb);
    g_pcb = NULL;
    logPrintf("[E_] udp_bind(%u): %d\n", port, (int)err);
    return false;
  }

  g_peer_valid = false;
  g_peer_port = port;
  if (ip_addr != NULL && !ip_addr_isany(ip_addr))
  {
    ip_addr_copy(g_peer_addr, *ip_addr);
    g_peer_valid = true;
  }

  qbufferFlush(&g_rx_q);
  udp_recv(g_pcb, etnetUdpReceiveCallback, NULL);
  g_open = true;
  logPrintf("[OK] UDP listen port %u\n", port);
  return true;
}

bool etnetUdpIsOpen(void)
{
  return g_open;
}

bool etnetUdpClose(void)
{
  if (g_pcb != NULL)
  {
    udp_recv(g_pcb, NULL, NULL);
    udp_remove(g_pcb);
    g_pcb = NULL;
  }
  g_open = false;
  g_peer_valid = false;
  qbufferFlush(&g_rx_q);
  return true;
}

uint32_t etnetUdpAvailable(void)
{
  return qbufferAvailable(&g_rx_q);
}

bool etnetUdpFlush(void)
{
  qbufferFlush(&g_rx_q);
  return true;
}

bool etnetUdpRead(uint8_t *p_data, uint32_t length)
{
  return p_data != NULL && length <= qbufferAvailable(&g_rx_q) &&
         qbufferRead(&g_rx_q, p_data, length);
}

int32_t etnetUdpWrite(uint8_t *p_data, uint32_t length)
{
  if (!g_open || g_pcb == NULL || !g_peer_valid)
  {
    return -2;
  }
  if (p_data == NULL || length == 0U || length > UINT16_MAX)
  {
    return -1;
  }

  struct pbuf *p = pbuf_alloc(PBUF_TRANSPORT, (u16_t)length, PBUF_RAM);
  if (p == NULL)
  {
    return -1;
  }

  err_t err = pbuf_take(p, p_data, (u16_t)length);
  if (err == ERR_OK)
  {
    err = udp_sendto(g_pcb, p, &g_peer_addr, g_peer_port);
  }
  pbuf_free(p);

  if (err != ERR_OK)
  {
    return -1;
  }
  g_tx_packets++;
  return (int32_t)length;
}

void etnetUdpGetStats(uint32_t *rx_packets, uint32_t *tx_packets,
                      uint32_t *drop_packets)
{
  if (rx_packets != NULL)   *rx_packets = g_rx_packets;
  if (tx_packets != NULL)   *tx_packets = g_tx_packets;
  if (drop_packets != NULL) *drop_packets = g_rx_drops;
}

static void etnetUdpReceiveCallback(void *arg, struct udp_pcb *pcb, struct pbuf *p,
                                    const ip_addr_t *addr, u16_t port)
{
  UNUSED(arg);
  UNUSED(pcb);
  if (p == NULL)
  {
    return;
  }

  /* Keep one datagram at a time. The byte-stream CMD adapter has one peer
   * address slot; accepting a second sender before the first command is
   * consumed could send the first response to the wrong host. UDP clients can
   * retry a dropped burst, and the counter makes this visible. */
  uint8_t header[ETNET_UDP_FRAME_HEADER_LENGTH];
  bool complete_frame = p->tot_len >=
                        (ETNET_UDP_FRAME_HEADER_LENGTH + ETNET_UDP_FRAME_CRC_LENGTH) &&
                        pbuf_copy_partial(p, header, sizeof(header), 0U) == sizeof(header);
  if (complete_frame)
  {
    uint16_t payload_length = header[7] | ((uint16_t)header[8] << 8);
    complete_frame = header[0] == 0x02U && header[1] == 0xFDU &&
                     payload_length <= HW_CMD_MAX_DATA_LENGTH &&
                     p->tot_len == (ETNET_UDP_FRAME_HEADER_LENGTH + payload_length +
                                    ETNET_UDP_FRAME_CRC_LENGTH);
  }

  uint32_t queued = qbufferAvailable(&g_rx_q);
  uint32_t free_bytes = (ETNET_UDP_RX_LENGTH - 1U) - queued;
  if (complete_frame && queued == 0U && p->tot_len <= free_bytes)
  {
    uint16_t offset = 0U;
    uint8_t chunk[128];
    while (offset < p->tot_len)
    {
      uint16_t length = (uint16_t)(p->tot_len - offset);
      if (length > sizeof(chunk))
      {
        length = sizeof(chunk);
      }
      uint16_t copied = pbuf_copy_partial(p, chunk, length, offset);
      if (copied != length || !qbufferWrite(&g_rx_q, chunk, copied))
      {
        g_rx_drops++;
        qbufferFlush(&g_rx_q);
        break;
      }
      offset = (uint16_t)(offset + copied);
    }
    if (offset == p->tot_len)
    {
      ip_addr_copy(g_peer_addr, *addr);
      g_peer_port = port;
      g_peer_valid = true;
      g_rx_packets++;
    }
  }
  else
  {
    g_rx_drops++;
  }
  pbuf_free(p);
}

#ifdef _USE_HW_CLI
static void cliUdp(cli_args_t *args)
{
  if (args->argc == 1 && args->isStr(0, "info"))
  {
    cliPrintf("UDP open/peer : %u / %u\n", g_open, g_peer_valid);
    if (g_peer_valid)
    {
      cliPrintf("UDP peer      : %s:%u\n", ipaddr_ntoa(&g_peer_addr), g_peer_port);
    }
    cliPrintf("UDP rx/tx/drop: %lu / %lu / %lu\n",
              (unsigned long)g_rx_packets, (unsigned long)g_tx_packets,
              (unsigned long)g_rx_drops);
    return;
  }
  cliPrintf("udp info\n");
}
#endif

#endif
