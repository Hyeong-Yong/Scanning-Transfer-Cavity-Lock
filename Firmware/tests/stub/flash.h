#pragma once
#include "hw_def.h"
#define FLASH_SECTOR_SIZE (128*1024)
bool flashRead(uint32_t addr, uint8_t *p_data, uint32_t length);
bool flashWrite(uint32_t addr, const uint8_t *p_data, uint32_t length);
bool flashErase(uint32_t addr, uint32_t length);
