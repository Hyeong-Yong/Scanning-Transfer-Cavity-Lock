#include "etnet.h"

#ifdef _USE_HW_ETNET
#include "cli.h"
#include "etnet_udp.h"
#include "lwip/dhcp.h"
#include "lwip/netif.h"
#include "lwip/timeouts.h"
#include "lwip.h"

#define ETNET_DHCP_TIMEOUT_MS 10000U

extern struct netif gnetif;

static bool g_init = false;
static bool g_has_ip = false;
static bool g_using_dhcp = true;
static bool g_link_previous = false;
static uint32_t g_link_up_time = 0U;

#ifdef _USE_HW_CLI
static void cliEtNet(cli_args_t *args);
#endif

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
}

bool etnetIsGetIP(void)
{
  return g_has_ip;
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
    return;
  }
  cliPrintf("etnet info\n");
}
#endif

#endif
