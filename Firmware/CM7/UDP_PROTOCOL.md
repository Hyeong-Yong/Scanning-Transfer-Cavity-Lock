# STCL bare-metal UDP protocol (v2)

Implemented by `CM7/App/hw/src/stcl/stcl_net.c` on top of `cmd.c` framing and
`etnet_udp.c`. The PC client in `Software/Protocol` is written against this same
document, and `Software/tools/stcl_probe.py` checks every payload length against
it, so keep all three in step.

Changes from v1: payload limit 256 -> 1024 bytes, STATUS 68 -> 96 bytes, SCAN
56 -> 96 bytes (errors, integrals and per-peak sample counts added), the PI gain
payload gained `laser_kd`, SET_THRESHOLD accepts a high/low pair, and three
commands were added (SET_WAVEFORM_CONFIG, GET_DIAG, GET_WAVEFORM) together with
the waveform event `0x8003` that carries the display envelope.

Transport: UDP, board listens on port **5100**. DHCP first, static fallback
`192.168.50.200/24` after 10 s. Replies go to the source address/port of the
most recent valid datagram. All multi-byte fields are **little-endian**.
`f32` = IEEE-754 single. One complete CMD frame per datagram.

After taking the static fallback the board announces it with a gratuitous ARP and
re-announces every 30 s. If another host defends the address, the board keeps it
but reports the conflict on the debug UART and in `etnet info`; the PC must be
given a *different* address on `192.168.50.0/24`, e.g. `192.168.50.10`.

## Frame

| Offset | Size | Field |
|---:|---:|---|
| 0 | 1 | `0x02` |
| 1 | 1 | `0xFD` |
| 2 | 1 | type: cmd `0`, resp `1`, event `2`, log `3`, ping `4` |
| 3 | 2 | command / event id |
| 5 | 2 | error (`0` = OK) |
| 7 | 2 | payload length, max **1024** |
| 9 | N | payload |
| 9+N | 2 | CRC-16/BUYPASS over bytes `0..8+N`, low byte first |

CRC-16/BUYPASS: poly `0x8005`, init `0x0000`, no reflection, no final XOR.

Error codes: `0x0000` OK, `0x0020` MAX_LENGTH, `0x0021` CRC, `0x0022` RX_TIMEOUT,
`0x0023` NO_CMD, `0x0024` BAD_LENGTH, `0x0025` REJECTED.

## Commands

| ID | Name | Request payload | Response payload |
|---:|---|---|---|
| `0x0001` | GET_STATUS | – | STATUS, 96 B |
| `0x0002` | SET_LOCK | `u8` 0/1 | – |
| `0x0003` | SET_PI_GAINS | five `f32`: cavity_kp, cavity_ki, laser_kp, laser_ki, laser_kd (20 B) | – |
| `0x0004` | SET_REFERENCE | two `f32`: cavity_ref (sample ticks), laser_ref (ratio 0..1) | – |
| `0x0005` | SET_DAC_MODE | `u8` 0 internal / 1 DAC8562 | – |
| `0x0006` | SET_THRESHOLD | `u16` high **or** `u16` high + `u16` low (2 or 4 B) | – |
| `0x0007` | STREAM_START | empty (scan only) **or** 5 B: `u8` flags, `u16` bins, `u16` interval | – |
| `0x0008` | STREAM_STOP | – | – |
| `0x0009` | GET_SCAN_DATA | – | SCAN, 96 B |
| `0x000A` | CAPTURE_REFERENCE | – | – |
| `0x000B` | SAVE_SETTINGS | – | – |
| `0x000C` | SET_SEARCH_CONFIG | three `u32`: stride, roi_half, fit_half | – |
| `0x000D` | RESTORE_DEFAULTS | – | – |
| `0x000E` | GET_ADC_CONFIG | – | ADC_CONFIG, 40 B |
| `0x000F` | SET_ADC_RESOLUTION | `u8` 12 or 16 | ADC_CONFIG, 40 B |
| `0x0010` | SET_WAVEFORM_CONFIG | `u16` bins, `u16` interval_scans (4 B) | – |
| `0x0011` | GET_DIAG | – | DIAG, 48 B |
| `0x0012` | GET_WAVEFORM | – | – (waveform chunks follow as events) |

STREAM_START flags: bit0 = scan events (`0x8001`), bit1 = waveform events (`0x8003`).
`bins` 0 keeps the current value; valid range 64..1024, rounded down to a multiple of 8.
`interval` = send a waveform every N-th scan, 1..1000 (0 keeps current).
STREAM_STOP clears both flags. GET_WAVEFORM arms exactly one waveform capture
even when streaming is off.

Rejections (`0x0025`) are normal protocol answers, not faults:

* SET_LOCK 1 needs `reference_valid` and no active capture.
* SET_ADC_RESOLUTION is refused while lock or capture is active, and invalidates
  the reference on success (a new CAPTURE_REFERENCE is then required).
* SAVE_SETTINGS / RESTORE_DEFAULTS need lock off and capture idle.
* SET_THRESHOLD needs `1 <= low < high <= (4095 | 65535)` for the active resolution.

## STATUS — 96 B

| Off | Type | Field |
|---:|---|---|
| 0 | u8 | adc_bits (12/16) |
| 1 | u8 | lock |
| 2 | u8 | dac_mode |
| 3 | u8 | reference_valid |
| 4 | u8 | capture_active |
| 5 | u8 | settings_dirty |
| 6 | u8 | loaded_from_flash |
| 7 | u8 | last_save_ok |
| 8 | u16 | threshold_high (active resolution LSB) |
| 10 | u16 | threshold_low |
| 12 | u16 | capture_collected |
| 14 | u16 | capture_target |
| 16 | u16 | capture_averaged |
| 18 | u16 | stream_flags |
| 20 | u32 | scan_samples |
| 24 | u32 | aggregate_hz |
| 28 | u64 | sample_period_ps |
| 36 | u32 | stride |
| 40 | u32 | roi_half_width |
| 44 | u32 | fit_half_width |
| 48 | f32 | cavity_kp |
| 52 | f32 | cavity_ki |
| 56 | f32 | laser_kp |
| 60 | f32 | laser_ki |
| 64 | f32 | laser_kd |
| 68 | f32 | cavity_ref |
| 72 | f32 | laser_ref |
| 76 | u16 | waveform_bins |
| 78 | u16 | waveform_interval_scans |
| 80 | u32 | scan_seq (latest) |
| 84 | u32 | uptime_ms |
| 88 | u16 | fw_version (major<<8 \| minor) |
| 90 | u8 | link_up |
| 91 | u8 | dhcp |
| 92 | u32 | reserved (0) |

## SCAN — 96 B (response to `0x0009`, event `0x8001`)

| Off | Type | Field |
|---:|---|---|
| 0 | f32 | t_m1_up (sample ticks) |
| 4 | f32 | t_s_up |
| 8 | f32 | t_m2_up |
| 12 | f32 | t_m1_dn |
| 16 | f32 | t_s_dn |
| 20 | f32 | t_m2_dn |
| 24 | f32 | r_up |
| 28 | f32 | r_dn |
| 32 | f32 | r_final |
| 36 | f32 | cavity_out_mv |
| 40 | f32 | laser_out_mv |
| 44 | f32 | cavity_pos |
| 48 | u32 | scan_seq |
| 52 | u8 | lock |
| 53 | u8 | peaks_valid (bit0..2 up M1/S/M2, bit3..5 down M1/S/M2 — same order as the tick fields) |
| 54 | u16 | reserved (0) |
| 56 | f32 | cavity_error (cavity_ref − cavity_pos) |
| 60 | f32 | laser_error (laser_target − r_final) |
| 64 | f32 | cavity_integral |
| 68 | f32 | laser_integral |
| 72 | u16 ×6 | peak_points: up M1,S,M2 then down M1,S,M2 — index i pairs with tick field i (samples above the low threshold around that peak) |
| 84 | u32 | scan_samples |
| 88 | u64 | sample_period_ps |

Peak time in µs = tick × sample_period_ps / 1e6.

## ADC_CONFIG — 40 B (unchanged from v1)

`u8 resolution_bits`, `u8 total_adc_cycles`, `u16 0`, then `u32` scan_samples,
timer_period_ticks, timer_kernel_hz, pair_trigger_hz, aggregate_hz, then
`u64 pair_period_ps`, `u64 sample_period_ps`.

## WAVEFORM chunk — event `0x8003`, 28 B header + 2 B per bin

| Off | Type | Field |
|---:|---|---|
| 0 | u32 | scan_seq |
| 4 | u16 | total_bins |
| 6 | u16 | bin_offset |
| 8 | u16 | bin_count (this chunk, ≤ 480) |
| 10 | u8 | resolution_bits |
| 11 | u8 | flags (bit0 = last chunk) |
| 12 | u32 | samples_per_bin (nominal, `scan_samples / total_bins`) |
| 16 | u64 | sample_period_ps |
| 24 | u32 | scan_samples (full scan length the bins tile) |
| 28 | u16 × bin_count | max-envelope ADC codes |

Bin *i* holds the **maximum** raw ADC code over samples
`[i*scan_samples/total_bins, (i+1)*scan_samples/total_bins)` — exact 64-bit
integer tiling, so the bins cover the whole scan with no uncovered tail even
when `scan_samples` is not a multiple of `total_bins`. Taking the maximum (not
a stride sample) is what keeps narrow Fabry-Pérot peaks visible after
decimation. Bin centre time (µs) =
`(i + 0.5) * scan_samples / total_bins * sample_period_ps / 1e6`.

## DIAG — 48 B (response to `0x0011`)

| Off | Type | Field |
|---:|---|---|
| 0 | u32 | adc_overrun |
| 4 | u32 | adc_pending_drop |
| 8 | u32 | adc_deadline_miss |
| 12 | u32 | adc_process_last_cycles |
| 16 | u32 | adc_process_max_cycles |
| 20 | u32 | udp_rx_packets |
| 24 | u32 | udp_tx_packets |
| 28 | u32 | udp_drop_packets |
| 32 | u32 | waveform_tx_chunks |
| 36 | u32 | uptime_ms |
| 40 | u32 | scan_seq |
| 44 | u16 | fw_version |
| 46 | u8 | link_up |
| 47 | u8 | dhcp |

## REFERENCE_DONE — event `0x8002`, 16 B (unchanged)

`u8 reference_valid`, `u8 last_save_ok`, `u16 samples_averaged`,
`f32 cavity_ref`, `f32 laser_ref`, `u32 completion_seq`.

## Client rules

1. One request in flight at a time — the firmware queues exactly one datagram
   and silently drops anything that arrives while a frame is unconsumed.
2. Timeout 300 ms / 3 retries for normal commands; 2 s for SAVE_SETTINGS,
   RESTORE_DEFAULTS and SET_ADC_RESOLUTION (flash erase blocks the loop).
3. Events are fire-and-forget; use `scan_seq` to measure loss.
4. Discovery: broadcast GET_STATUS to `255.255.255.255:5100`.

## Clarifications (v2 final — these override any earlier reading)

* **Peak ordering is uniform.** Tick fields, `peaks_valid` bits and `peak_points`
  all use the order up M1, up S, up M2, down M1, down S, down M2. The firmware
  reorders the down half (found in time order M2, S, M1) before it fills the
  payload, so the PC never remaps anything.
* **`cavity_pos`** is the cavity M1 resonance expressed in up-scan coordinates:
  `(t_m1_up + (scan_samples - t_m1_dn)) / 2` when both halves are valid, else
  whichever single half is valid (`scan_samples - t_m1_dn` for a down-only scan).
  `cavity_error = cavity_ref - cavity_pos`, in sample ticks.
* **`laser_target`** is `laser_ref` plus the environmental-dispersion correction
  when compensation is enabled, otherwise exactly `laser_ref`.
  `laser_error = laser_target - r_final`.
* **Thresholds survive a resolution change.** The firmware keeps a 12-bit and a
  16-bit representation of the same input voltage and switches which pair is
  active; nothing is clamped or reset. Setting one representation updates the
  other (`x16 = x12 << 4`, `x12 = (x16 + 8) >> 4`).
* **`bins` is clamped, not rejected.** Values 1..63 clamp up to 64, >1024 clamp
  down to 1024, and the result is rounded down to a multiple of 8. `0` keeps the
  current value. Same for `interval`: clamped to 1..1000.
* **`GET_WAVEFORM` answers with an empty OK response first**, then sends the
  chunk events for the next completed scan.
* **Retry counts are total attempts.** Normal commands: 3 attempts at 300 ms.
  Flash-slow commands (SAVE_SETTINGS, RESTORE_DEFAULTS, SET_ADC_RESOLUTION):
  2 attempts at 2000 ms.
* **A frame that fails CRC is answered** with a response carrying error `0x0021`
  and whatever command id was parsed — treat it as a log line, not as an answer
  to the pending request. `0x0022 RX_TIMEOUT` cannot occur on UDP (one frame per
  datagram) and is reserved. Packet type `3` (log) is unused by the firmware;
  type `4` (ping) echoes its payload back as a response.

## Firmware notes

* Every handler runs in `apMain()` context (`stclNetTask()`), the same context as
  `stclProcessScan()`, so scan results and the waveform snapshot are read
  without locks. Nothing in the path may block: exactly one waveform chunk is
  sent per `stclNetTask()` call, so a 1024-bin envelope (three chunks) cannot
  push `adcTask()` past the 10 ms DMA deadline.
* The envelope itself is built inside `stclProcessScan()`, while the DMA buffer
  is still valid, and only on request or every `waveform_interval_scans`-th scan
  (default 10, i.e. 10 Hz). A full-scan max pass costs far more than the strided
  peak search, which is why it is not done on every scan.
* `waveform_bins`, `waveform_interval_scans`, both threshold pairs and
  `laser_kd` are persisted in the flash settings record, which is now version 4.
  Records from versions 1-3 are still read and migrated (missing low thresholds
  become half the high threshold, `laser_kd` becomes 0).
* `HW_CMD_MAX_DATA_LENGTH` is 1024, so one `cmd_t` costs about 1 KB of RAM.
* `stcl wave <bins> <interval>`, `stcl wave on|off|once` and
  `stcl threshold <high> <low>` expose the same controls on the UART CLI.
