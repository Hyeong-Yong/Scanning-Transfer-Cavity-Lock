#pragma once
#include <stdbool.h>
#include <stdint.h>
typedef struct cli_args_t_ {
  int argc;
  bool (*isStr)(uint8_t index, const char *p_str);
  float (*getFloat)(uint8_t index);
  uint32_t (*getData)(uint8_t index);
} cli_args_t;
bool cliOpen(uint8_t ch, uint32_t baud);
bool cliAdd(const char *cmd_str, void (*p_func)(cli_args_t *));
void cliPrintf(const char *fmt, ...);
