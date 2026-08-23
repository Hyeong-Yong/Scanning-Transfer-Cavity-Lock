/* CRC-protected internal-flash persistence for STCL user settings. */
#ifndef STCL_SETTINGS_STORAGE_H_
#define STCL_SETTINGS_STORAGE_H_

#include "stcl.h"

#ifdef _USE_HW_STCL

bool stclSettingsStorageLoad(stcl_settings_t *settings);
bool stclSettingsStorageSave(const stcl_settings_t *settings);

#endif

#endif /* STCL_SETTINGS_STORAGE_H_ */
