#ifndef EC63966E_CC55_4C69_8A18_C84DE57A8C27
#define EC63966E_CC55_4C69_8A18_C84DE57A8C27


#include "hw_def.h"

void timInit(void);
bool timStart(void);
bool timStop(void);
bool timSetPeriodTicks(uint32_t period_ticks);

#endif /* EC63966E_CC55_4C69_8A18_C84DE57A8C27 */
