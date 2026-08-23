/*
 * compensation.h
 *
 * Environmental (temperature / pressure / humidity) compensation for the
 * slave-laser setpoint ratio, per the "frequency-scan calibration" /
 * environmental-drift discussion in Subhankar et al. 2018 (arXiv:1810.07256),
 * Sec. V.C. That section describes -- but does not publish -- using the
 * refractive index of air (Ciddor 1996, Appl. Opt. 35, 1566) to compensate
 * for cavity resonance drift caused by changing lab air conditions, since an
 * open-air Fabry-Perot cavity's optical path length is n(lambda)*L, not just
 * its mechanical length L.
 *
 * WHY THIS MATTERS: if air's refractive index were the same at both laser
 * wavelengths, an index change would shift every resonance by the same
 * fraction and R_final (a ratio of peak positions) would be completely
 * unaffected. It's specifically the DISPERSION -- n(lambda_slave) vs
 * n(lambda_master) being slightly different, and that difference drifting
 * with T/P/RH -- that shifts the ratio at a fixed physical lock point. This
 * module computes that dispersion drift and turns it into a correction added
 * to stcl.c's laser_ref setpoint.
 *
 * IMPORTANT CAVEATS (read before trusting this for precision work):
 *  1. There is no environmental sensor wired into this firmware. Temperature/
 *     pressure/humidity must be fed in manually via compSetEnvironment() (the
 *     "comp env" CLI command) or, later, by a PC-side script reading a lab
 *     thermometer/barometer/hygrometer over the UART protocol.
 *  2. The dry-air dispersion terms (Edlen-type k0..k3), the CO2 correction,
 *     and the water-vapor dispersion terms (w0..w3) below are the standard,
 *     widely-published Ciddor (1996) constants. The full Ciddor equations
 *     also include a real-gas compressibility factor Z(T,P,x_w); this
 *     implementation approximates that step with an ideal-gas partial-
 *     pressure density ratio instead, which differs from the rigorous
 *     treatment by roughly 1e-7 in refractive index under normal lab
 *     conditions (20-30 degC, ~1 atm) -- negligible for this application, but
 *     NOT metrology-grade. For anything requiring certified accuracy, verify
 *     against NIST's online calculator: https://emtoolbox.nist.gov/Wavelength/Ciddor.asp
 *  3. compScale (below) -- the constant that turns a dispersion change into a
 *     laser_ref correction -- depends on your specific cavity's mode numbers
 *     (N_master, N_slave in the paper's Eq. 2-3) and must be determined
 *     experimentally for your setup; it cannot be derived from wavelengths
 *     alone without also knowing those mode numbers.
 */
#ifndef SRC_COMMON_HW_INCLUDE_STCL_COMPENSATION_COMPENSATION_H_
#define SRC_COMMON_HW_INCLUDE_STCL_COMPENSATION_COMPENSATION_H_

#ifdef __cplusplus
extern "C" {
#endif

#include "hw_def.h"

#ifdef _USE_HW_STCL

typedef struct
{
  float lambda_master_nm;  // master (reference) laser vacuum wavelength, nm
  float lambda_slave_nm;   // slave (locked) laser vacuum wavelength, nm
  float co2_ppm;           // ambient CO2 concentration, ppm (typical indoor: ~450)
  float scale;             // calibration constant: laser_ref correction per unit of
                            // dispersion change (n_slave - n_master); determine
                            // experimentally for your cavity (see caveat 3 above)
} comp_config_t;

typedef struct
{
  float temperature_c;
  float pressure_pa;
  float rh_percent;        // relative humidity, 0..100
} comp_env_t;

void compInit(void);

void compSetEnable(bool enable);
bool compIsEnabled(void);

void compSetConfig(const comp_config_t *cfg);
void compGetConfig(comp_config_t *cfg);

// Manually-entered current lab conditions (no sensor hardware -- see caveat 1).
void compSetEnvironment(const comp_env_t *env);
void compGetEnvironment(comp_env_t *env);

// Captures the current environment (compSetEnvironment's last value) as the
// reference point the correction is measured against.
void compSetBaseline(void);
void compGetBaseline(comp_env_t *env);

// Ciddor-style refractive index of air (n, not n-1) at the given wavelength
// and conditions. See the file header for the approximation this makes.
float compAirRefractiveIndex(float wavelength_nm, float temperature_c,
                              float pressure_pa, float rh_percent, float co2_ppm);

// The correction to add to stcl's laser_ref, based on how much the
// (n_slave - n_master) dispersion has drifted from the baseline environment.
// Returns 0 if never configured/baselined.
float compGetReferenceCorrection(void);

#endif

#ifdef __cplusplus
}
#endif

#endif /* SRC_COMMON_HW_INCLUDE_STCL_COMPENSATION_COMPENSATION_H_ */
