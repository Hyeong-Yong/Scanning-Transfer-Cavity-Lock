/*
 * stcl_settings_storage.c
 *
 * One versioned settings record occupies the CM7 bank-1 sector reserved by
 * stm32h747xx_flash_CM7.ld. A torn erase/program operation is detected by the
 * magic/version/length checks and CRC-32; the caller then uses safe defaults.
 */

#include "stcl_settings_storage.h"
#include <stddef.h>

#ifdef _USE_HW_STCL
#include "flash.h"

#define STCL_SETTINGS_MAGIC    0x4C435453UL  /* "STCL" in little-endian */
#define STCL_SETTINGS_VERSION  4U

/* Legacy records embedded the PI gain struct by value. laser_kd was added to
 * stcl_pi_gains_t in version 4, so every historical reader below needs its own
 * frozen 4-gain type: reusing the live struct would silently change the
 * on-flash layout the old readers are supposed to describe. */
typedef struct
{
  float cavity_kp;
  float cavity_ki;
  float laser_kp;
  float laser_ki;
} stcl_pi_gains_legacy_t;

extern uint8_t __stcl_settings_start__;
extern uint8_t __stcl_settings_end__;

typedef struct
{
  uint32_t magic;
  uint16_t version;
  uint16_t record_size;
  stcl_settings_t settings;
  uint32_t crc32;
} stcl_settings_record_t;

/* Version 3 stored one threshold per ADC resolution and four PI gains. Version
 * 4 adds the low (peak-edge) thresholds, laser_kd and the waveform config. */
typedef struct
{
  uint32_t stride;
  uint32_t roi_half_width;
  uint32_t fit_half_width;
  uint16_t threshold_12bit;
  uint16_t threshold_16bit;
  uint8_t dac_mode;
  uint8_t reference_valid;
  uint8_t adc_resolution_bits;
  uint8_t reserved;
  stcl_pi_gains_legacy_t gains;
  stcl_reference_t reference;
} stcl_settings_v3_t;

typedef struct
{
  uint32_t magic;
  uint16_t version;
  uint16_t record_size;
  stcl_settings_v3_t settings;
  uint32_t crc32;
} stcl_settings_record_v3_t;

/* Version 2 stored only a normalized 12-bit threshold. Version 3 stores the
 * synchronized raw thresholds for both ADC resolutions. */
typedef struct
{
  uint32_t stride;
  uint32_t roi_half_width;
  uint32_t fit_half_width;
  uint16_t threshold;
  uint8_t dac_mode;
  uint8_t reference_valid;
  uint8_t adc_resolution_bits;
  uint8_t reserved;
  stcl_pi_gains_legacy_t gains;
  stcl_reference_t reference;
} stcl_settings_v2_t;

typedef struct
{
  uint32_t magic;
  uint16_t version;
  uint16_t record_size;
  stcl_settings_v2_t settings;
  uint32_t crc32;
} stcl_settings_record_v2_t;

/* Version 1 had no ADC-resolution field. Keep readers for both previous
 * formats so existing boards retain their PI/search/reference configuration. */
typedef struct
{
  uint32_t stride;
  uint32_t roi_half_width;
  uint32_t fit_half_width;
  uint16_t threshold;
  uint8_t dac_mode;
  uint8_t reference_valid;
  stcl_pi_gains_legacy_t gains;
  stcl_reference_t reference;
} stcl_settings_v1_t;

typedef struct
{
  uint32_t magic;
  uint16_t version;
  uint16_t record_size;
  stcl_settings_v1_t settings;
  uint32_t crc32;
} stcl_settings_record_v1_t;

_Static_assert(sizeof(stcl_settings_t) == 56U,
               "Bump STCL_SETTINGS_VERSION when the persisted payload changes");
_Static_assert(sizeof(stcl_settings_record_t) == 68U,
               "Unexpected settings-record padding");
_Static_assert(sizeof(stcl_settings_record_v3_t) == 56U,
               "Unexpected version-3 record padding");
_Static_assert(sizeof(stcl_settings_record_v2_t) == 56U,
               "Unexpected version-2 record padding");
_Static_assert(sizeof(stcl_settings_record_v1_t) == 52U,
               "Unexpected version-1 record padding");

static uint32_t stclSettingsCrc32(const uint8_t *data, uint32_t length)
{
  uint32_t crc = 0xFFFFFFFFUL;

  for (uint32_t i = 0U; i < length; i++)
  {
    crc ^= data[i];
    for (uint32_t bit = 0U; bit < 8U; bit++)
    {
      uint32_t mask = 0U - (crc & 1U);
      crc = (crc >> 1U) ^ (0xEDB88320UL & mask);
    }
  }

  return ~crc;
}

/* Fields that did not exist before version 4. A migrated record must still
 * pass stclSettingsAreValid(), which requires 1 <= low < high and a waveform
 * config in range, so fill them from the same ratio the defaults use. */
static void stclSettingsFillVersion4Defaults(stcl_settings_t *settings)
{
  uint16_t low_12 = (uint16_t)(settings->threshold_12bit / 2U);
  if (low_12 == 0U)
  {
    low_12 = 1U;
  }
  settings->threshold_low_12bit = low_12;
  settings->threshold_low_16bit = (uint16_t)(low_12 << 4U);
  if (settings->threshold_low_16bit >= settings->threshold_16bit)
  {
    settings->threshold_low_16bit = (uint16_t)(settings->threshold_16bit > 1U ?
                                               settings->threshold_16bit - 1U : 1U);
  }
  settings->waveform_bins = HW_STCL_WAVEFORM_DEFAULT_BINS;
  settings->waveform_interval_scans = HW_STCL_WAVEFORM_DEFAULT_INTERVAL;
}

static uint32_t stclSettingsAddress(void)
{
  return (uint32_t)(uintptr_t)&__stcl_settings_start__;
}

static uint32_t stclSettingsSectorLength(void)
{
  return (uint32_t)((uintptr_t)&__stcl_settings_end__ -
                    (uintptr_t)&__stcl_settings_start__);
}

bool stclSettingsStorageLoad(stcl_settings_t *settings)
{
  if (settings == NULL)
  {
    return false;
  }

  struct
  {
    uint32_t magic;
    uint16_t version;
    uint16_t record_size;
  } header;
  if (!flashRead(stclSettingsAddress(), (uint8_t *)&header, sizeof(header)) ||
      header.magic != STCL_SETTINGS_MAGIC)
  {
    return false;
  }

  if (header.version == STCL_SETTINGS_VERSION &&
      header.record_size == sizeof(stcl_settings_record_t))
  {
    stcl_settings_record_t record;
    if (!flashRead(stclSettingsAddress(), (uint8_t *)&record, sizeof(record)))
    {
      return false;
    }
    uint32_t expected_crc = stclSettingsCrc32((const uint8_t *)&record,
                                               offsetof(stcl_settings_record_t, crc32));
    if (record.crc32 != expected_crc)
    {
      return false;
    }
    *settings = record.settings;
    return true;
  }

  if (header.version == 3U && header.record_size == sizeof(stcl_settings_record_v3_t))
  {
    stcl_settings_record_v3_t old_record;
    if (!flashRead(stclSettingsAddress(), (uint8_t *)&old_record, sizeof(old_record)))
    {
      return false;
    }
    uint32_t expected_crc = stclSettingsCrc32((const uint8_t *)&old_record,
                         offsetof(stcl_settings_record_v3_t, crc32));
    if (old_record.crc32 != expected_crc)
    {
      return false;
    }
    memset(settings, 0, sizeof(*settings));
    settings->stride = old_record.settings.stride;
    settings->roi_half_width = old_record.settings.roi_half_width;
    settings->fit_half_width = old_record.settings.fit_half_width;
    settings->threshold_12bit = old_record.settings.threshold_12bit;
    settings->threshold_16bit = old_record.settings.threshold_16bit;
    settings->dac_mode = old_record.settings.dac_mode;
    settings->reference_valid = old_record.settings.reference_valid;
    settings->adc_resolution_bits = old_record.settings.adc_resolution_bits;
    settings->gains.cavity_kp = old_record.settings.gains.cavity_kp;
    settings->gains.cavity_ki = old_record.settings.gains.cavity_ki;
    settings->gains.laser_kp = old_record.settings.gains.laser_kp;
    settings->gains.laser_ki = old_record.settings.gains.laser_ki;
    settings->gains.laser_kd = 0.0f;
    settings->reference = old_record.settings.reference;
    stclSettingsFillVersion4Defaults(settings);
    return true;
  }

  if (header.version == 2U && header.record_size == sizeof(stcl_settings_record_v2_t))
  {
    stcl_settings_record_v2_t old_record;
    if (!flashRead(stclSettingsAddress(), (uint8_t *)&old_record, sizeof(old_record)))
    {
      return false;
    }
    uint32_t expected_crc = stclSettingsCrc32((const uint8_t *)&old_record,
                         offsetof(stcl_settings_record_v2_t, crc32));
    if (old_record.crc32 != expected_crc)
    {
      return false;
    }
    memset(settings, 0, sizeof(*settings));
    settings->stride = old_record.settings.stride;
    settings->roi_half_width = old_record.settings.roi_half_width;
    settings->fit_half_width = old_record.settings.fit_half_width;
    settings->threshold_12bit = old_record.settings.threshold;
    settings->threshold_16bit = (uint16_t)(old_record.settings.threshold << 4U);
    settings->dac_mode = old_record.settings.dac_mode;
    settings->reference_valid = old_record.settings.reference_valid;
    settings->adc_resolution_bits = old_record.settings.adc_resolution_bits;
    settings->gains.cavity_kp = old_record.settings.gains.cavity_kp;
    settings->gains.cavity_ki = old_record.settings.gains.cavity_ki;
    settings->gains.laser_kp = old_record.settings.gains.laser_kp;
    settings->gains.laser_ki = old_record.settings.gains.laser_ki;
    settings->gains.laser_kd = 0.0f;
    settings->reference = old_record.settings.reference;
    stclSettingsFillVersion4Defaults(settings);
    return true;
  }

  if (header.version == 1U && header.record_size == sizeof(stcl_settings_record_v1_t))
  {
    stcl_settings_record_v1_t old_record;
    if (!flashRead(stclSettingsAddress(), (uint8_t *)&old_record, sizeof(old_record)))
    {
      return false;
    }
    uint32_t expected_crc = stclSettingsCrc32((const uint8_t *)&old_record,
                         offsetof(stcl_settings_record_v1_t, crc32));
    if (old_record.crc32 != expected_crc)
    {
      return false;
    }
    memset(settings, 0, sizeof(*settings));
    settings->stride = old_record.settings.stride;
    settings->roi_half_width = old_record.settings.roi_half_width;
    settings->fit_half_width = old_record.settings.fit_half_width;
    settings->threshold_12bit = old_record.settings.threshold;
    settings->threshold_16bit = (uint16_t)(old_record.settings.threshold << 4U);
    settings->dac_mode = old_record.settings.dac_mode;
    settings->reference_valid = old_record.settings.reference_valid;
    settings->adc_resolution_bits = 12U;
    settings->gains.cavity_kp = old_record.settings.gains.cavity_kp;
    settings->gains.cavity_ki = old_record.settings.gains.cavity_ki;
    settings->gains.laser_kp = old_record.settings.gains.laser_kp;
    settings->gains.laser_ki = old_record.settings.gains.laser_ki;
    settings->gains.laser_kd = 0.0f;
    settings->reference = old_record.settings.reference;
    stclSettingsFillVersion4Defaults(settings);
    return true;
  }

  return false;
}

bool stclSettingsStorageSave(const stcl_settings_t *settings)
{
  if (settings == NULL || stclSettingsSectorLength() != FLASH_SECTOR_SIZE)
  {
    return false;
  }

  stcl_settings_record_t record = {0};
  record.magic = STCL_SETTINGS_MAGIC;
  record.version = STCL_SETTINGS_VERSION;
  record.record_size = (uint16_t)sizeof(record);
  record.settings = *settings;
  record.crc32 = stclSettingsCrc32((const uint8_t *)&record,
                                    offsetof(stcl_settings_record_t, crc32));

  uint32_t address = stclSettingsAddress();
  if (!flashErase(address, stclSettingsSectorLength()))
  {
    return false;
  }
  if (!flashWrite(address, (const uint8_t *)&record, sizeof(record)))
  {
    return false;
  }

  stcl_settings_record_t verify;
  if (!flashRead(address, (uint8_t *)&verify, sizeof(verify)))
  {
    return false;
  }

  return memcmp(&record, &verify, sizeof(record)) == 0;
}

#endif
