/*
 * flash.c
 *
 * STM32H747 internal-flash helpers plus the optional QSPI forwarding path.
 * The H747 has two 1 MiB banks, each containing eight 128 KiB sectors. Keep
 * this geometry exact: a one-entry "whole bank" table would translate every
 * erase request into sector 0 and could erase the running firmware.
 */

#include "flash.h"
#include "qspi.h"
#include "cli.h"

#define FLASH_INTERNAL_END_ADDR  (FLASH_BANK2_BASE + FLASH_BANK_SIZE)
#define FLASH_WORD_BYTES         32UL

#ifdef _USE_HW_CLI
static void cliFlash(cli_args_t *args);
#endif

static bool flashRangeIsValid(uint32_t addr, uint32_t length)
{
  if (length == 0U || addr < FLASH_BANK1_BASE)
  {
    return false;
  }

  uint32_t end = addr + length - 1U;
  if (end < addr || end >= FLASH_INTERNAL_END_ADDR)
  {
    return false;
  }

  return true;
}

static uint32_t flashBankFromAddress(uint32_t addr)
{
  return (addr < FLASH_BANK2_BASE) ? FLASH_BANK_1 : FLASH_BANK_2;
}

static uint32_t flashBankBase(uint32_t bank)
{
  return (bank == FLASH_BANK_1) ? FLASH_BANK1_BASE : FLASH_BANK2_BASE;
}

static void flashInvalidateDataCache(uint32_t addr, uint32_t length)
{
  uint32_t start = addr & ~31UL;
  uint32_t end = (addr + length + 31UL) & ~31UL;
  SCB_InvalidateDCache_by_Addr((uint32_t *)start, (int32_t)(end - start));
  __DSB();
  __ISB();
}

bool flashInit(void)
{
#ifdef _USE_HW_CLI
  cliAdd("flash", cliFlash);
#endif
  return true;
}

bool flashErase(uint32_t addr, uint32_t length)
{
#ifdef _USE_HW_QSPI
  if (addr >= qspiGetAddr() && addr < (qspiGetAddr() + qspiGetLength()))
  {
    return qspiErase(addr - qspiGetAddr(), length);
  }
#endif

  if (!flashRangeIsValid(addr, length))
  {
    return false;
  }

  uint32_t range_end = addr + length - 1U;
  bool ok = true;

  if (HAL_FLASH_Unlock() != HAL_OK)
  {
    return false;
  }

  for (uint32_t bank = flashBankFromAddress(addr);
       bank <= flashBankFromAddress(range_end);
       bank++)
  {
    uint32_t bank_base = flashBankBase(bank);
    uint32_t bank_end = bank_base + FLASH_BANK_SIZE - 1U;
    uint32_t erase_start = (addr > bank_base) ? addr : bank_base;
    uint32_t erase_end = (range_end < bank_end) ? range_end : bank_end;
    uint32_t first_sector = (erase_start - bank_base) / FLASH_SECTOR_SIZE;
    uint32_t last_sector = (erase_end - bank_base) / FLASH_SECTOR_SIZE;

    FLASH_EraseInitTypeDef erase = {0};
    uint32_t sector_error = 0U;
    erase.TypeErase = FLASH_TYPEERASE_SECTORS;
    erase.Banks = bank;
    erase.Sector = first_sector;
    erase.NbSectors = last_sector - first_sector + 1U;
    erase.VoltageRange = FLASH_VOLTAGE_RANGE_4;

    if (HAL_FLASHEx_Erase(&erase, &sector_error) != HAL_OK)
    {
      ok = false;
      break;
    }
  }

  HAL_FLASH_Lock();
  if (ok)
  {
    /* Erase operates on complete sectors even when the requested range only
     * intersects part of one. Invalidate every touched sector accordingly. */
    uint32_t first = addr & ~(FLASH_SECTOR_SIZE - 1U);
    uint32_t last = range_end & ~(FLASH_SECTOR_SIZE - 1U);
    flashInvalidateDataCache(first, last - first + FLASH_SECTOR_SIZE);
  }
  return ok;
}

bool flashWrite(uint32_t addr, const uint8_t *p_data, uint32_t length)
{
#ifdef _USE_HW_QSPI
  if (addr >= qspiGetAddr() && addr < (qspiGetAddr() + qspiGetLength()))
  {
    return qspiWrite(addr - qspiGetAddr(), (uint8_t *)p_data, length);
  }
#endif

  if (p_data == NULL || !flashRangeIsValid(addr, length))
  {
    return false;
  }

  bool ok = true;
  uint32_t consumed = 0U;
  uint32_t word_addr = addr & ~(FLASH_WORD_BYTES - 1U);

  if (HAL_FLASH_Unlock() != HAL_OK)
  {
    return false;
  }

  while (consumed < length)
  {
    uint32_t word[FLASH_WORD_BYTES / sizeof(uint32_t)];
    memcpy(word, (const void *)(uintptr_t)word_addr, sizeof(word));

    uint32_t offset = (addr + consumed) - word_addr;
    uint32_t copy_len = FLASH_WORD_BYTES - offset;
    if (copy_len > (length - consumed))
    {
      copy_len = length - consumed;
    }

    uint8_t *word_bytes = (uint8_t *)word;
    for (uint32_t i = 0U; i < copy_len; i++)
    {
      uint8_t old_value = word_bytes[offset + i];
      uint8_t new_value = p_data[consumed + i];
      if ((new_value | old_value) != old_value)
      {
        ok = false;  /* Flash cannot change a programmed 0 bit back to 1. */
        break;
      }
      word_bytes[offset + i] = new_value;
    }

    if (!ok || HAL_FLASH_Program(FLASH_TYPEPROGRAM_FLASHWORD,
                                 word_addr, (uint32_t)(uintptr_t)word) != HAL_OK)
    {
      ok = false;
      break;
    }

    consumed += copy_len;
    word_addr += FLASH_WORD_BYTES;
  }

  HAL_FLASH_Lock();
  if (ok)
  {
    flashInvalidateDataCache(addr, length);
  }
  return ok;
}

bool flashRead(uint32_t addr, uint8_t *p_data, uint32_t length)
{
#ifdef _USE_HW_QSPI
  if (addr >= qspiGetAddr() && addr < (qspiGetAddr() + qspiGetLength()))
  {
    return qspiRead(addr - qspiGetAddr(), p_data, length);
  }
#endif

  if (p_data == NULL || !flashRangeIsValid(addr, length))
  {
    return false;
  }

  memcpy(p_data, (const void *)(uintptr_t)addr, length);
  return true;
}

#ifdef _USE_HW_CLI
void cliFlash(cli_args_t *args)
{
  bool ret = true;

  if (args->argc == 1 && args->isStr(0, "info") == true)
  {
    cliPrintf("flash bank1 : 0x%08lX..0x%08lX (%lu-byte sectors)\n",
              (unsigned long)FLASH_BANK1_BASE,
              (unsigned long)(FLASH_BANK2_BASE - 1U),
              (unsigned long)FLASH_SECTOR_SIZE);
    cliPrintf("flash bank2 : 0x%08lX..0x%08lX\n",
              (unsigned long)FLASH_BANK2_BASE,
              (unsigned long)(FLASH_INTERNAL_END_ADDR - 1U));
#ifdef _USE_HW_QSPI
    cliPrintf("qspi        : 0x%08lX..0x%08lX\n",
              (unsigned long)qspiGetAddr(),
              (unsigned long)(qspiGetAddr() + qspiGetLength() - 1U));
#endif
  }
  else if (args->argc == 3 && args->isStr(0, "read") == true)
  {
    uint32_t addr = (uint32_t)args->getData(1);
    uint32_t length = (uint32_t)args->getData(2);
    uint8_t data;
    for (uint32_t i = 0U; i < length; i++)
    {
      if (flashRead(addr + i, &data, 1U))
      {
        cliPrintf("addr : 0x%08lX  0x%02X\n",
                  (unsigned long)(addr + i), data);
      }
      else
      {
        cliPrintf("addr : 0x%08lX  FAIL\n", (unsigned long)(addr + i));
        break;
      }
    }
  }
  else if (args->argc == 3 && args->isStr(0, "erase") == true)
  {
    uint32_t addr = (uint32_t)args->getData(1);
    uint32_t length = (uint32_t)args->getData(2);
    uint32_t pre_time = millis();
    bool flash_ret = flashErase(addr, length);
    cliPrintf("addr : 0x%08lX  len : %lu  %lums  %s\n",
              (unsigned long)addr, (unsigned long)length,
              (unsigned long)(millis() - pre_time), flash_ret ? "OK" : "FAIL");
  }
  else if (args->argc == 3 && args->isStr(0, "write") == true)
  {
    uint32_t addr = (uint32_t)args->getData(1);
    uint8_t data = (uint8_t)args->getData(2);
    uint32_t pre_time = millis();
    bool flash_ret = flashWrite(addr, &data, 1U);
    cliPrintf("addr : 0x%08lX  0x%02X  %lums  %s\n",
              (unsigned long)addr, data,
              (unsigned long)(millis() - pre_time), flash_ret ? "OK" : "FAIL");
  }
  else
  {
    ret = false;
  }

  if (!ret)
  {
    cliPrintf("flash info\n");
    cliPrintf("flash read  <addr> <length>\n");
    cliPrintf("flash erase <addr> <length>\n");
    cliPrintf("flash write <addr> <data>\n");
  }
}
#endif
