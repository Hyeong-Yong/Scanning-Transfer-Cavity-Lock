#include "etnet.h"

#ifdef _USE_HW_ETNET
#include "cli.h"
#include "etnet_udp.h"
#include "lwip/dhcp.h"
#include "lwip/etharp.h"
#include "lwip/netif.h"
#include "lwip/timeouts.h"
#include "lwip.h"

#define ETNET_DHCP_TIMEOUT_MS 10000U

/* Address conflict detection for the static fallback, RFC 5227 style but cut
 * down to what a two-node lab link needs: announce the address, give a host
 * that already owns it time to defend, then look for the defence. */
#define ETNET_ACD_DEFEND_MS      750U
#define ETNET_ACD_RECHECK_MS   30000U

extern struct netif gnetif;

static bool g_init = false;
static bool g_has_ip = false;
static bool g_using_dhcp = true;
static bool g_link_previous = false;
static uint32_t g_link_up_time = 0U;

static bool g_ip_conflict = false;
static bool g_acd_pending = false;
static uint32_t g_acd_time = 0U;
static uint8_t g_conflict_mac[6] = {0};

#ifdef _USE_HW_CLI
static void cliEtNet(cli_args_t *args);
#endif

static void etnetAcdReset(void)
{
  g_ip_conflict = false;
  g_acd_pending = false;
  memset(g_conflict_mac, 0, sizeof(g_conflict_mac));
}

/* Gratuitous ARP: "who has <our address>? tell <our address>". Only a host that
 * already holds it answers, and because the reply names our own address as its
 * sender, LwIP files it in the ARP table under our own address. An entry there
 * is therefore proof that somebody else is using it -- we never ARP ourselves. */
static void etnetAcdProbe(void)
{
  etharp_gratuitous(&gnetif);
  g_acd_pending = true;
  g_acd_time = millis();
}

static void etnetAcdCheck(void)
{
  struct eth_addr *eth = NULL;
  const ip4_addr_t *ip = NULL;
  ssize_t entry = etharp_find_addr(&gnetif, netif_ip4_addr(&gnetif), &eth, &ip);

  /* Our own MAC in that slot would only mean the link echoed the announcement
   * back at us. Just a different MAC is somebody else holding the address. */
  bool conflict = entry >= 0 && eth != NULL &&
                  memcmp(eth->addr, gnetif.hwaddr, ETH_HWADDR_LEN) != 0;

  if (conflict)
  {
    memcpy(g_conflict_mac, eth->addr, sizeof(g_conflict_mac));
  }

  if (conflict == g_ip_conflict)
  {
    return;
  }
  g_ip_conflict = conflict;

  if (conflict)
  {
    logPrintf("[E_] IP conflict: %s is already used by %02X:%02X:%02X:%02X:%02X:%02X\n",
              ip4addr_ntoa(netif_ip4_addr(&gnetif)),
              g_conflict_mac[0], g_conflict_mac[1], g_conflict_mac[2],
              g_conflict_mac[3], g_conflict_mac[4], g_conflict_mac[5]);
    logPrintf("[E_] that host keeps every datagram local; UDP %u can never reach this board\n",
              HW_ETNET_UDP_PORT);
    logPrintf("[E_] give the PC a different address on 192.168.50.0/24, e.g. 192.168.50.10\n");
  }
  else
  {
    memset(g_conflict_mac, 0, sizeof(g_conflict_mac));
    logPrintf("[OK] IP conflict on %s cleared\n", ip4addr_ntoa(netif_ip4_addr(&gnetif)));
  }
}

/* The stale ARP entry left by a departed squatter ages out after ARP_MAXAGE
 * (5 min), so a cleared conflict is reported that late. A real one is reported
 * within ETNET_ACD_DEFEND_MS of taking the address. */
static void etnetAcdUpdate(void)
{
  if (g_acd_pending)
  {
    if ((millis() - g_acd_time) >= ETNET_ACD_DEFEND_MS)
    {
      g_acd_pending = false;
      g_acd_time = millis();
      etnetAcdCheck();
    }
  }
  else if ((millis() - g_acd_time) >= ETNET_ACD_RECHECK_MS)
  {
    etnetAcdProbe();
  }
}

static void etnetUseStaticFallback(void)
{
  ip4_addr_t ip;
  ip4_addr_t netmask;
  ip4_addr_t gateway;
  IP4_ADDR(&ip, 192, 168, 50, 200);
  IP4_ADDR(&netmask, 255, 255, 255, 0);
  IP4_ADDR(&gateway, 192, 168, 50, 1);
  dhcp_stop(&gnetif);
  netif_set_addr(&gnetif, &ip, &netmask, &gateway);
  g_using_dhcp = false;
  g_has_ip = true;
  logPrintf("[  ] DHCP timeout; static IP %s\n", ip4addr_ntoa(netif_ip4_addr(&gnetif)));
  etnetAcdReset();
  etnetAcdProbe();
}

bool etnetInit(void)
{
  g_init = etnetUdpInit();
  g_link_previous = netif_is_link_up(&gnetif) != 0;
  g_link_up_time = millis();
#ifdef _USE_HW_CLI
  cliAdd("etnet", cliEtNet);
#endif
  logPrintf("[%s] etnetInit() bare-metal LwIP\n", g_init ? "OK" : "E_");
  return g_init;
}

bool etnetIsInit(void)
{
  return g_init;
}

bool etnetIsLink(void)
{
  return g_init && netif_is_link_up(&gnetif);
}

void etnetUpdate(void)
{
  if (!g_init)
  {
    return;
  }

  MX_LWIP_Process();
  bool link = netif_is_link_up(&gnetif) != 0;
  if (link != g_link_previous)
  {
    g_link_previous = link;
    g_has_ip = false;
    etnetAcdReset();
    if (link)
    {
      ip4_addr_t zero;
      ip4_addr_set_zero(&zero);
      netif_set_addr(&gnetif, &zero, &zero, &zero);
      g_using_dhcp = dhcp_start(&gnetif) == ERR_OK;
      g_link_up_time = millis();
      logPrintf("[  ] Ethernet link UP; DHCP started\n");
    }
    else
    {
      dhcp_stop(&gnetif);
      logPrintf("[  ] Ethernet link DOWN\n");
    }
  }

  if (link && !g_has_ip)
  {
    if (dhcp_supplied_address(&gnetif))
    {
      g_has_ip = true;
      g_using_dhcp = true;
      logPrintf("[OK] DHCP IP %s\n", ip4addr_ntoa(netif_ip4_addr(&gnetif)));
    }
    else if ((millis() - g_link_up_time) >= ETNET_DHCP_TIMEOUT_MS)
    {
      etnetUseStaticFallback();
    }
  }

  /* Only the static fallback is guessed at, so only it can collide. A DHCP
   * lease is the server's problem. */
  if (link && g_has_ip && !g_using_dhcp)
  {
    etnetAcdUpdate();
  }
}

bool etnetIsGetIP(void)
{
  return g_has_ip;
}

bool etnetHasIpConflict(void)
{
  return g_ip_conflict;
}

bool etnetGetInfo(etnet_info_t *info)
{
  if (!g_init || info == NULL)
  {
    return false;
  }

  memset(info, 0, sizeof(*info));
  memcpy(info->mac, gnetif.hwaddr, sizeof(info->mac));
  const ip4_addr_t *ip = netif_ip4_addr(&gnetif);
  const ip4_addr_t *mask = netif_ip4_netmask(&gnetif);
  const ip4_addr_t *gw = netif_ip4_gw(&gnetif);
  for (uint32_t i = 0U; i < 4U; i++)
  {
    info->ip[i] = ip4_addr_get_byte(ip, i);
    info->sn[i] = ip4_addr_get_byte(mask, i);
    info->gw[i] = ip4_addr_get_byte(gw, i);
  }
  info->dhcp = g_using_dhcp;
  info->ip_conflict = g_ip_conflict;
  memcpy(info->conflict_mac, g_conflict_mac, sizeof(info->conflict_mac));
  return true;
}

#ifdef _USE_HW_CLI
static void cliEtNet(cli_args_t *args)
{
  if (args->argc == 1 && args->isStr(0, "info"))
  {
    etnet_info_t info;
    etnetGetInfo(&info);
    cliPrintf("Ethernet init/link/IP: %u / %u / %u\n", g_init, etnetIsLink(), g_has_ip);
    cliPrintf("IPv4: %u.%u.%u.%u  mask: %u.%u.%u.%u  %s\n",
              info.ip[0], info.ip[1], info.ip[2], info.ip[3],
              info.sn[0], info.sn[1], info.sn[2], info.sn[3],
              info.dhcp ? "DHCP" : "static fallback");
    if (info.ip_conflict)
    {
      cliPrintf("IP CONFLICT   : %02X:%02X:%02X:%02X:%02X:%02X also uses this address\n",
                info.conflict_mac[0], info.conflict_mac[1], info.conflict_mac[2],
                info.conflict_mac[3], info.conflict_mac[4], info.conflict_mac[5]);
    }
    else
    {
      cliPrintf("IP conflict   : none\n");
    }
    return;
  }
  cliPrintf("etnet info\n");
}
#endif

#endif
