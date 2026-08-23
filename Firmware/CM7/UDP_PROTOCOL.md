# STCL bare-metal UDP protocol

The CM7 firmware listens on UDP port `5100`. DHCP is attempted first; after 10
seconds without a lease it falls back to `192.168.50.200/24` with gateway
`192.168.50.1`. A reply is sent to the IP address and source port of the most
recent validly received UDP datagram.

## CMD frame

All multi-byte fields are little-endian.

| Offset | Size | Field |
|---:|---:|---|
| 0 | 1 | `0x02` |
| 1 | 1 | `0xFD` |
| 2 | 1 | type: command `0`, response `1`, event `2`, ping `4` |
| 3 | 2 | command/event ID |
| 5 | 2 | error (`0` means OK) |
| 7 | 2 | payload length, maximum 256 |
| 9 | N | payload |
| 9+N | 2 | CRC-16/BUYPASS, low byte first |

The CRC uses polynomial `0x8005`, initial value `0x0000`, no reflection and no
final XOR. It covers bytes `0..8+N`. This replaces the additive checksum in the
F407 reference firmware; old-checksum packets are deliberately rejected.
Each UDP datagram must contain exactly one complete CMD frame; partial or
concatenated frames are dropped.

## Commands

| ID | Name | Request payload | Successful response payload |
|---:|---|---|---|
| `0001` | GET_STATUS | none | 68-byte status below |
| `0002` | SET_LOCK | `u8` 0/1 | none |
| `0003` | SET_PI_GAINS | four `f32` | none |
| `0004` | SET_REFERENCE | two `f32` | none |
| `0005` | SET_DAC_MODE | `u8` 0 internal, 1 DAC8562 | none |
| `0006` | SET_THRESHOLD | `u16`, active ADC-resolution LSB | none |
| `0007` | STREAM_START | none | none |
| `0008` | STREAM_STOP | none | none |
| `0009` | GET_SCAN_DATA | none | 56-byte scan |
| `000A` | CAPTURE_REFERENCE | none | none |
| `000B` | SAVE_SETTINGS | none | none |
| `000C` | SET_SEARCH_CONFIG | three `u32`: stride, ROI half, fit half | none |
| `000D` | RESTORE_DEFAULTS | none | none |
| `000E` | GET_ADC_CONFIG | none | 40-byte ADC config |
| `000F` | SET_ADC_RESOLUTION | `u8` 12 or 16 | 40-byte ADC config |

Changing ADC resolution is rejected while lock or reference capture is active.
It updates ADC1/ADC2 resolution, interleave delay, TIM2 period, DMA length and
the sample time axis as one transaction. It also invalidates the sample-index
reference, so `CAPTURE_REFERENCE` must run again before enabling lock.

`SET_THRESHOLD` uses the currently active ADC resolution. Setting `500` in
12-bit mode also sets the 16-bit threshold to `8000`; setting a threshold in
16-bit mode updates the 12-bit value by rounded division by 16. Both values are
persisted together. The STATUS `threshold` field is the active-mode raw value.

## Payload layouts

STATUS (68 bytes): eight `u8` values (`adc_bits`, `lock`, `dac_mode`,
`reference_valid`, `capture_active`, `settings_dirty`, `loaded_from_flash`,
`last_save_ok`); four `u16` values (`active_threshold`, `capture_collected`,
`capture_target`, `capture_averaged`); `u32 scan_samples`; `u32 aggregate_hz`;
`u64 sample_period_ps`; three `u32` search values; four `f32` gains; two `f32`
references.

ADC_CONFIG (40 bytes): `u8 resolution_bits`; `u8 total_adc_cycles`; `u16 0`;
five `u32` values (`scan_samples`, `TIM2_period_ticks`, `TIM2_kernel_hz`,
`pair_trigger_hz`, `aggregate_hz`); `u64 pair_period_ps`; `u64 sample_period_ps`.

SCAN (56 bytes): twelve `f32` values (`t_m1_up`, `t_s_up`, `t_m2_up`,
`t_m1_dn`, `t_s_dn`, `t_m2_dn`, `r_up`, `r_dn`, `r_final`, `cavity_out_mv`,
`laser_out_mv`, `cavity_pos`); `u32 scan_seq`; `u8 lock`; `u8 peaks_valid`;
`u16 0`. Streaming uses event ID `0x8001`; reference completion uses `0x8002`.
