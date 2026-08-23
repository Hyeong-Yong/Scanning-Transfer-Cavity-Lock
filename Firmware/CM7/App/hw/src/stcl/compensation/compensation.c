/*
 * compensation.c
 *
 * See compensation.h for the physical motivation and important caveats about
 * the approximations made here.
 */
#include "compensation.h"

#ifdef _USE_HW_STCL
#include "cli.h"
#include <math.h>

// ---------------------------------------------------------------------------
// Ciddor (1996) dry-air dispersion (Edlen-type), water-vapor dispersion, and
// CO2 correction constants. Wavenumber sigma is in um^-1 (sigma = 1/lambda_um).
// ---------------------------------------------------------------------------
#define CIDDOR_K0   238.0185f
#define CIDDOR_K1   5792105.0f
#define CIDDOR_K2   57.362f
#define CIDDOR_K3   167917.0f

#define CIDDOR_W0   295.235f
#define CIDDOR_W1   2.6422f
#define CIDDOR_W2  -0.032380f
#define CIDDOR_W3   0.004028f

#define CIDDOR_CO2_REF_PPM       450.0f
#define CIDDOR_CO2_COEFF         0.534e-7f

// Standard reference conditions the two dispersion terms above are defined at.
#define STD_DRYAIR_TEMP_K        288.15f   // 15 degC
#define STD_DRYAIR_PRESSURE_PA   101325.0f
#define STD_WATERVAPOR_TEMP_K    293.15f   // 20 degC
#define STD_WATERVAPOR_PRESSURE_PA 1333.0f // 13.33 hPa

static bool             g_enabled = false;
static comp_config_t    g_config  = { .lambda_master_nm = 780.0f, .lambda_slave_nm = 798.0f,
                                       .co2_ppm = 450.0f, .scale = 1.0f };
static comp_env_t       g_env      = { .temperature_c = 20.0f, .pressure_pa = 101325.0f, .rh_percent = 40.0f };
static comp_env_t       g_baseline;
static bool             g_baseline_set = false;

#ifdef _USE_HW_CLI
static void cliComp(cli_args_t *args);
#endif

// Buck (1996) saturation vapor pressure of water, valid roughly -20..50 degC.
static float compSaturationVaporPressurePa(float temp_c)
{
  return 611.21f * expf((18.678f - temp_c / 234.5f) * (temp_c / (257.14f + temp_c)));
}

float compAirRefractiveIndex(float wavelength_nm, float temperature_c,
                              float pressure_pa, float rh_percent, float co2_ppm)
{
  float lambda_um = wavelength_nm / 1000.0f;
  float sigma  = 1.0f / lambda_um;
  float sigma2 = sigma * sigma;
  float sigma4 = sigma2 * sigma2;
  float sigma6 = sigma4 * sigma2;

  // Dry-air dispersion at standard conditions (450 ppm CO2), then CO2-corrected.
  float n_as_m1 = (CIDDOR_K1 / (CIDDOR_K0 - sigma2) + CIDDOR_K3 / (CIDDOR_K2 - sigma2)) * 1e-8f;
  float n_axs_m1 = n_as_m1 * (1.0f + CIDDOR_CO2_COEFF * (co2_ppm - CIDDOR_CO2_REF_PPM));

  // Water-vapor dispersion at standard conditions.
  float n_ws_m1 = 1.022f * (CIDDOR_W0 + CIDDOR_W1 * sigma2 + CIDDOR_W2 * sigma4 + CIDDOR_W3 * sigma6) * 1e-8f;

  // Actual partial pressures of water vapor / dry air at the given conditions.
  float svp_pa   = compSaturationVaporPressurePa(temperature_c);
  float p_water  = (rh_percent / 100.0f) * svp_pa;
  float p_dryair = pressure_pa - p_water;
  if (p_dryair < 0.0f) p_dryair = 0.0f;

  float temp_k = temperature_c + 273.15f;

  // Ideal-gas density ratios vs. each term's standard reference conditions
  // (see compensation.h caveat 2 for what this approximates away).
  float dryair_density_ratio = (p_dryair / temp_k) / (STD_DRYAIR_PRESSURE_PA / STD_DRYAIR_TEMP_K);
  float water_density_ratio  = (p_water  / temp_k) / (STD_WATERVAPOR_PRESSURE_PA / STD_WATERVAPOR_TEMP_K);

  float n_minus_1 = dryair_density_ratio * n_axs_m1 + water_density_ratio * n_ws_m1;

  return 1.0f + n_minus_1;
}

void compInit(void)
{
  g_baseline = g_env;

#ifdef _USE_HW_CLI
  cliAdd("comp", cliComp);
#endif
}

void compSetEnable(bool enable) { g_enabled = enable; }
bool compIsEnabled(void)        { return g_enabled; }

void compSetConfig(const comp_config_t *cfg) { g_config = *cfg; }
void compGetConfig(comp_config_t *cfg)       { *cfg = g_config; }

void compSetEnvironment(const comp_env_t *env) { g_env = *env; }
void compGetEnvironment(comp_env_t *env)       { *env = g_env; }

void compSetBaseline(void)
{
  g_baseline = g_env;
  g_baseline_set = true;
}

void compGetBaseline(comp_env_t *env) { *env = g_baseline; }

float compGetReferenceCorrection(void)
{
  if (!g_baseline_set)
  {
    return 0.0f;
  }

  float n_master_base = compAirRefractiveIndex(g_config.lambda_master_nm, g_baseline.temperature_c,
                                                 g_baseline.pressure_pa, g_baseline.rh_percent, g_config.co2_ppm);
  float n_slave_base  = compAirRefractiveIndex(g_config.lambda_slave_nm, g_baseline.temperature_c,
                                                 g_baseline.pressure_pa, g_baseline.rh_percent, g_config.co2_ppm);
  float n_master_now  = compAirRefractiveIndex(g_config.lambda_master_nm, g_env.temperature_c,
                                                 g_env.pressure_pa, g_env.rh_percent, g_config.co2_ppm);
  float n_slave_now   = compAirRefractiveIndex(g_config.lambda_slave_nm, g_env.temperature_c,
                                                 g_env.pressure_pa, g_env.rh_percent, g_config.co2_ppm);

  float dispersion_base = n_slave_base - n_master_base;
  float dispersion_now  = n_slave_now  - n_master_now;

  return g_config.scale * (dispersion_now - dispersion_base);
}

#ifdef _USE_HW_CLI
void cliComp(cli_args_t *args)
{
  bool ret = true;

  if (args->argc == 0 || (args->argc == 1 && args->isStr(0, "status") == true))
  {
    cliPrintf("comp     : %s%s\n", g_enabled ? "ON" : "OFF", g_baseline_set ? "" : " (baseline not set)");
    cliPrintf("wavelen  : master=%.2fnm slave=%.2fnm co2=%.1fppm scale=%.6g\n",
               g_config.lambda_master_nm, g_config.lambda_slave_nm, g_config.co2_ppm, g_config.scale);
    cliPrintf("env now  : T=%.2fC P=%.1fPa RH=%.1f%%\n", g_env.temperature_c, g_env.pressure_pa, g_env.rh_percent);
    cliPrintf("baseline : T=%.2fC P=%.1fPa RH=%.1f%%\n", g_baseline.temperature_c, g_baseline.pressure_pa, g_baseline.rh_percent);
    cliPrintf("n(master)=%.9f  n(slave)=%.9f  correction=%.6g\n",
               compAirRefractiveIndex(g_config.lambda_master_nm, g_env.temperature_c, g_env.pressure_pa, g_env.rh_percent, g_config.co2_ppm),
               compAirRefractiveIndex(g_config.lambda_slave_nm, g_env.temperature_c, g_env.pressure_pa, g_env.rh_percent, g_config.co2_ppm),
               compGetReferenceCorrection());
  }
  else if (args->argc == 4 && args->isStr(0, "env") == true)
  {
    comp_env_t env;
    env.temperature_c = args->getFloat(1);
    env.pressure_pa    = args->getFloat(2);
    env.rh_percent     = args->getFloat(3);
    compSetEnvironment(&env);
    cliPrintf("env set  : T=%.2fC P=%.1fPa RH=%.1f%%\n", env.temperature_c, env.pressure_pa, env.rh_percent);
  }
  else if (args->argc == 1 && args->isStr(0, "baseline") == true)
  {
    compSetBaseline();
    cliPrintf("baseline set to current environment\n");
  }
  else if (args->argc == 3 && args->isStr(0, "wavelengths") == true)
  {
    g_config.lambda_master_nm = args->getFloat(1);
    g_config.lambda_slave_nm  = args->getFloat(2);
    cliPrintf("wavelengths set : master=%.2fnm slave=%.2fnm\n", g_config.lambda_master_nm, g_config.lambda_slave_nm);
  }
  else if (args->argc == 2 && args->isStr(0, "co2") == true)
  {
    g_config.co2_ppm = args->getFloat(1);
    cliPrintf("co2 set : %.1fppm\n", g_config.co2_ppm);
  }
  else if (args->argc == 2 && args->isStr(0, "scale") == true)
  {
    g_config.scale = args->getFloat(1);
    cliPrintf("scale set : %.6g\n", g_config.scale);
  }
  else if (args->argc == 1 && args->isStr(0, "on") == true)
  {
    compSetEnable(true);
    cliPrintf("comp ON\n");
  }
  else if (args->argc == 1 && args->isStr(0, "off") == true)
  {
    compSetEnable(false);
    cliPrintf("comp OFF\n");
  }
  else
  {
    ret = false;
  }

  if (ret == false)
  {
    cliPrintf("comp                                    - show status\n");
    cliPrintf("comp env <temp_c> <pressure_pa> <rh_%%>   - manually enter current lab conditions\n");
    cliPrintf("comp baseline                           - capture current env as the reference point\n");
    cliPrintf("comp wavelengths <master_nm> <slave_nm>  - set laser wavelengths\n");
    cliPrintf("comp co2 <ppm>                          - set assumed CO2 concentration\n");
    cliPrintf("comp scale <value>                      - set calibration scale (see docs)\n");
    cliPrintf("comp on|off                             - enable/disable auto-correction of laser_ref\n");
  }
}
#endif

#endif
