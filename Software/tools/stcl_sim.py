#!/usr/bin/env python3
"""
STCL device simulator - stands in for the STM32H747 cavity-lock board.

Speaks the UDP protocol of PROTOCOL_V2.md (v2 final): one complete CMD frame per
datagram, little-endian, CRC-16/BUYPASS over bytes 0..8+N.

    02 FD | type:u8 | cmd:u16 | err:u16 | len:u16 | payload | crc:u16

It answers every command in the spec with a correctly sized synthetic payload and,
while streaming, emits scan events at 100 Hz plus waveform events every N-th scan.

The synthetic scan is a physically plausible transfer-cavity trace: six
Gaussian-ish Fabry-Perot peaks on a small noise floor - up-ramp M1, S, M2 then the
mirrored down-ramp (found in time order M2, S, M1). Like the firmware, the
simulator reorders the down half into the uniform wire order
up M1, up S, up M2, down M1, down S, down M2 before filling the payload, and the
reported peak ticks and point counts are measured back out of that very trace, so
a PC chart puts its markers on the drawn peaks.

Acquisition model matches the real board:
    12-bit: 83334 samples/scan at 120000 ps  -> 10.00008 ms/scan
    16-bit: 66668 samples/scan at 150000 ps  -> 10.00020 ms/scan

Standard library only. Single-threaded on purpose: like the firmware, a flash write
stalls the whole loop.

    python3 stcl_sim.py [--port 5100] [--bins 512] [--drop-rate 0.0]
"""

import argparse
import math
import random
import socket
import struct
import sys
import time

# --------------------------------------------------------------------------- codec

STX0 = 0x02
STX1 = 0xFD

TYPE_CMD = 0
TYPE_RESP = 1
TYPE_EVENT = 2
TYPE_LOG = 3
TYPE_PING = 4

HEADER_SIZE = 9
CRC_SIZE = 2
MAX_PAYLOAD = 1024


def crc16_buypass(data):
    """CRC-16/BUYPASS: poly 0x8005, init 0x0000, no reflection, no final xor."""
    crc = 0x0000
    for byte in data:
        crc ^= byte << 8
        for _ in range(8):
            if crc & 0x8000:
                crc = ((crc << 1) ^ 0x8005) & 0xFFFF
            else:
                crc = (crc << 1) & 0xFFFF
    return crc


def encode(ptype, cmd, err, payload=b""):
    if len(payload) > MAX_PAYLOAD:
        raise ValueError("payload %d > %d" % (len(payload), MAX_PAYLOAD))
    head = struct.pack("<BBBHHH", STX0, STX1, ptype, cmd, err, len(payload))
    body = head + payload
    return body + struct.pack("<H", crc16_buypass(body))


def decode(datagram):
    """Returns (ptype, cmd, err, payload) or None if the datagram is not a valid frame."""
    if len(datagram) < HEADER_SIZE + CRC_SIZE:
        return None
    if datagram[0] != STX0 or datagram[1] != STX1:
        return None
    ptype = datagram[2]
    cmd, err, length = struct.unpack_from("<HHH", datagram, 3)
    if length > MAX_PAYLOAD:
        return None
    total = HEADER_SIZE + length + CRC_SIZE
    if len(datagram) < total:
        return None
    want = crc16_buypass(datagram[: HEADER_SIZE + length])
    (got,) = struct.unpack_from("<H", datagram, HEADER_SIZE + length)
    if want != got:
        return None
    return ptype, cmd, err, bytes(datagram[HEADER_SIZE : HEADER_SIZE + length])


# ------------------------------------------------------------------------ constants

CMD_GET_STATUS = 0x0001
CMD_SET_LOCK = 0x0002
CMD_SET_PI_GAINS = 0x0003
CMD_SET_REFERENCE = 0x0004
CMD_SET_DAC_MODE = 0x0005
CMD_SET_THRESHOLD = 0x0006
CMD_STREAM_START = 0x0007
CMD_STREAM_STOP = 0x0008
CMD_GET_SCAN_DATA = 0x0009
CMD_CAPTURE_REFERENCE = 0x000A
CMD_SAVE_SETTINGS = 0x000B
CMD_SET_SEARCH_CONFIG = 0x000C
CMD_RESTORE_DEFAULTS = 0x000D
CMD_GET_ADC_CONFIG = 0x000E
CMD_SET_ADC_RESOLUTION = 0x000F
CMD_SET_WAVEFORM_CONFIG = 0x0010
CMD_GET_DIAG = 0x0011
CMD_GET_WAVEFORM = 0x0012

EVT_SCAN = 0x8001
EVT_REFERENCE_DONE = 0x8002
EVT_WAVEFORM = 0x8003

ERR_OK = 0x0000
ERR_MAX_LENGTH = 0x0020
ERR_CRC = 0x0021
ERR_RX_TIMEOUT = 0x0022
ERR_NO_CMD = 0x0023
ERR_BAD_LENGTH = 0x0024
ERR_REJECTED = 0x0025

STATUS_SIZE = 96
SCAN_SIZE = 96
ADC_CONFIG_SIZE = 40
DIAG_SIZE = 48
REFERENCE_DONE_SIZE = 16
WAVEFORM_HEADER_SIZE = 28
MAX_BINS_PER_CHUNK = 480          # 28 + 2*480 = 988 <= 1024

# Real acquisition model: {resolution_bits: (scan_samples, sample_period_ps)}.
ACQUISITION = {
    12: (83334, 120000),
    16: (66668, 150000),
}

TIMER_KERNEL_HZ = 200_000_000
FW_VERSION = (2 << 8) | 4         # "2.4"

# Peak layout expressed as fractions of scan_samples, in TIME order along the ramp:
#   up-ramp   M1, S, M2   (first half)
#   down-ramp M2, S, M1   (mirror of the first half)
# (label, centre fraction, sigma fraction, amplitude fraction of usable range)
_UP_SHAPE = [
    ("up M1", 0.087500, 0.0013750, 0.68),
    ("up S", 0.225000, 0.0011250, 0.80),
    ("up M2", 0.387500, 0.0015000, 0.58),
]
PEAK_SHAPE_TIME = _UP_SHAPE + [
    ("dn M2", 1.0 - 0.387500, 0.0015000, 0.57),
    ("dn S", 1.0 - 0.225000, 0.0011250, 0.78),
    ("dn M1", 1.0 - 0.087500, 0.0013750, 0.66),
]

# Uniform wire order is up M1, up S, up M2, down M1, down S, down M2, while the
# trace produces the down half in time order M2, S, M1 - so wire slot 3 comes from
# time slot 5, slot 4 from 4 and slot 5 from 3. The firmware does exactly this
# reordering before it fills the payload, and it applies to the tick fields, the
# peak_points array and the peaks_valid bits alike.
WIRE_FROM_TIME = [0, 1, 2, 5, 4, 3]

# Sub-sample phases of the pre-computed Gaussian kernels.
NPHASE = 8


def full_scale(bits):
    return 4095 if bits == 12 else 65535


def acquisition(bits):
    return ACQUISITION[12] if bits == 12 else ACQUISITION[16]


def scan_period_s(bits):
    samples, period_ps = acquisition(bits)
    return samples * period_ps / 1e12


def thresholds_to(bits_from, bits_to, value):
    """Firmware's exact threshold conversion between the two representations."""
    if bits_from == bits_to:
        return value
    if bits_to == 16:
        return value << 4               # x16 = x12 << 4
    return (value + 8) >> 4             # x12 = (x16 + 8) >> 4


# ---------------------------------------------------------------------- device state


class SimState(object):
    def __init__(self, bins, adc_bits=16):
        self.adc_bits = adc_bits
        self.lock = 0
        self.dac_mode = 1
        self.reference_valid = 0
        self.capture_active = 0
        self.settings_dirty = 0
        self.loaded_from_flash = 1
        self.last_save_ok = 1

        fs = full_scale(self.adc_bits)
        self.threshold_high = int(0.35 * fs)
        self.threshold_low = int(0.10 * fs)

        self.capture_collected = 0
        self.capture_target = 0
        self.capture_averaged = 0
        self.stream_flags = 0

        self.stride = 4
        self.roi_half_width = 40
        self.fit_half_width = 6

        self.cavity_kp = 0.35
        self.cavity_ki = 0.02
        self.laser_kp = 1.25
        self.laser_ki = 0.08
        self.laser_kd = 0.0

        self.cavity_ref = 0.0875 * self.scan_samples()
        self.laser_ref = 0.458

        self.waveform_bins = bins
        self.waveform_interval_scans = 10

        self.scan_seq = 0
        self.start_time = time.time()
        self.link_up = 1
        self.dhcp = 1

        # DIAG counters
        self.udp_rx_packets = 0
        self.udp_tx_packets = 0
        self.udp_drop_packets = 0
        self.waveform_tx_chunks = 0
        self.adc_overrun = 0
        self.adc_pending_drop = 0
        self.adc_deadline_miss = 0
        self.adc_process_last_cycles = 4200
        self.adc_process_max_cycles = 9100

        # Latest scan results, all in the uniform wire order
        # (up M1, up S, up M2, down M1, down S, down M2).
        self.ticks = [0.0] * 6
        self.points = [0] * 6
        self.peaks_valid = 0
        self.r_up = 0.0
        self.r_dn = 0.0
        self.r_final = 0.0
        self.cavity_pos = 0.0
        self.cavity_out_mv = 0.0
        self.laser_out_mv = 0.0
        self.cavity_integral = 0.0
        self.laser_integral = 0.0
        self.trace = []

        # Reference-capture accumulators
        self._cap_cavity_sum = 0.0
        self._cap_laser_sum = 0.0

    def scan_samples(self):
        return acquisition(self.adc_bits)[0]

    def sample_period_ps(self):
        return acquisition(self.adc_bits)[1]

    def aggregate_hz(self):
        return 10 ** 12 // self.sample_period_ps()

    def uptime_ms(self):
        return int((time.time() - self.start_time) * 1000.0) & 0xFFFFFFFF


# ------------------------------------------------------------------- trace synthesis


class TraceMaker(object):
    """
    Builds one synthetic scan and measures the peaks back out of it.

    Tens of thousands of samples at 100 Hz rules out an exp() per sample, so the
    Gaussian for each peak is pre-computed once per resolution at NPHASE sub-sample
    phases and stamped into a copy of a fixed noise-floor template. Everything
    per-scan is either a C-speed list slice or a short list comprehension.
    """

    ROTATE = 64                      # noise-floor rotation depth, for variety

    def __init__(self, rng):
        self.rng = rng
        self.bits = None
        self.samples = 0
        self.floor2 = []             # floor + floor[:ROTATE], so one slice yields a scan
        self.kernels = []            # per peak: (sigma, half, [kernel per phase])

    def configure(self, bits):
        fs = full_scale(bits)
        n = acquisition(bits)[0]
        mean = 0.012 * fs
        sigma = 0.004 * fs

        floor = [
            max(0, min(fs, int(self.rng.gauss(mean, sigma))))
            for _ in range(n)
        ]
        self.floor2 = floor + floor[: self.ROTATE]

        usable = fs - 0.02 * fs
        self.kernels = []
        for _label, _cfrac, sfrac, amp in PEAK_SHAPE_TIME:
            sig = sfrac * n
            half = int(3.5 * sig) + 2
            peak = amp * usable
            inv = 1.0 / (2.0 * sig * sig)
            bank = []
            for phase in range(NPHASE):
                shift = phase / float(NPHASE)
                bank.append([
                    int(peak * math.exp(-((i - half - shift) ** 2) * inv))
                    for i in range(2 * half + 1)
                ])
            self.kernels.append((sig, half, bank))

        self.bits = bits
        self.samples = n

    def build(self, st, t_seconds):
        bits = st.adc_bits
        if bits != self.bits:
            self.configure(bits)

        fs = full_scale(bits)
        n = self.samples

        # One C-speed slice out of the doubled template: a different noise
        # realisation every scan for free.
        rot = (st.scan_seq * 37) % self.ROTATE
        trace = self.floor2[rot : rot + n]

        # Slow common-mode drift of the whole ramp plus an extra, opposite drift on
        # the transfer-cavity slave peaks, which is what the lock has to chase.
        common = 0.00325 * n * math.sin(2.0 * math.pi * t_seconds / 17.0)
        slave = 0.00175 * n * math.sin(2.0 * math.pi * t_seconds / 6.3)

        centres = []
        for index in range(6):
            sig, half, bank = self.kernels[index]
            cfrac = PEAK_SHAPE_TIME[index][1]

            drift = common
            if index == 1:
                drift += slave
            elif index == 4:
                drift -= slave

            c = cfrac * n + drift
            quant = int(round(c * NPHASE))
            base = quant // NPHASE
            phase = quant % NPHASE
            kernel = bank[phase]
            true_centre = quant / float(NPHASE)

            lo = base - half
            hi = lo + len(kernel)
            if lo < 0 or hi > n:
                # Drifted off the ramp: no peak drawn, so none can be found either.
                centres.append((true_centre, sig, False))
                continue

            trace[lo:hi] = [
                a + b if a + b < fs else fs
                for a, b in zip(trace[lo:hi], kernel)
            ]
            centres.append((true_centre, sig, True))

        st.trace = trace

        # ---- measure the peaks back out of the trace we just drew ----
        measured = [0.0] * 6
        points = [0] * 6
        valid_time = [False] * 6

        low = st.threshold_low
        high = st.threshold_high

        for index in range(6):
            centre, sig, drawn = centres[index]
            if not drawn:
                measured[index] = centre
                continue

            half = int(3.0 * sig) + 2
            lo = max(1, int(centre) - half)
            hi = min(n - 1, int(centre) + half + 1)
            if hi <= lo:
                measured[index] = centre
                continue

            segment = trace[lo:hi]
            best_v = max(segment)                        # C speed
            best_i = lo + segment.index(best_v)          # C speed
            points[index] = min(65535, sum(1 for v in segment if v >= low))

            tick = float(best_i)
            if best_v >= high:
                # Parabolic vertex through the three samples around the maximum,
                # the same sub-sample estimator the firmware uses.
                y0 = float(trace[best_i - 1])
                y1 = float(trace[best_i])
                y2 = float(trace[best_i + 1])
                denom = y0 - 2.0 * y1 + y2
                if denom != 0.0:
                    tick = best_i + 0.5 * (y0 - y2) / denom
                valid_time[index] = True

            measured[index] = tick

        # Reorder the down half into the uniform wire order, exactly as the firmware
        # does: ticks, point counts and validity bits all use the same permutation.
        st.ticks = [measured[src] for src in WIRE_FROM_TIME]
        st.points = [points[src] for src in WIRE_FROM_TIME]
        bits_valid = 0
        for wire_index, src in enumerate(WIRE_FROM_TIME):
            if valid_time[src]:
                bits_valid |= 1 << wire_index
        st.peaks_valid = bits_valid
        return trace


def update_control(st):
    """Ratio metrics plus a toy PI so the reported outputs move like a real lock."""
    t_m1_up, t_s_up, t_m2_up, t_m1_dn, t_s_dn, t_m2_dn = st.ticks
    n = st.scan_samples()

    span_up = t_m2_up - t_m1_up
    st.r_up = (t_s_up - t_m1_up) / span_up if span_up != 0.0 else 0.0
    span_dn = t_m2_dn - t_m1_dn
    st.r_dn = (t_s_dn - t_m1_dn) / span_dn if span_dn != 0.0 else 0.0

    up_ok = (st.peaks_valid & 0x07) == 0x07
    dn_ok = (st.peaks_valid & 0x38) == 0x38
    if up_ok and dn_ok:
        st.r_final = 0.5 * (st.r_up + st.r_dn)
    elif up_ok:
        st.r_final = st.r_up
    elif dn_ok:
        st.r_final = st.r_dn

    # cavity_pos is the cavity M1 resonance in up-scan coordinates:
    # (t_m1_up + (scan_samples - t_m1_dn)) / 2, or whichever half is valid.
    up_m1 = (st.peaks_valid & 0x01) != 0
    dn_m1 = (st.peaks_valid & 0x08) != 0
    if up_m1 and dn_m1:
        st.cavity_pos = 0.5 * (t_m1_up + (n - t_m1_dn))
    elif up_m1:
        st.cavity_pos = t_m1_up
    elif dn_m1:
        st.cavity_pos = n - t_m1_dn

    cavity_error = st.cavity_ref - st.cavity_pos
    laser_error = st.laser_ref - st.r_final       # compensation off -> target == ref

    if st.lock:
        st.cavity_integral += cavity_error * st.cavity_ki
        st.laser_integral += laser_error * st.laser_ki
        st.cavity_integral = max(-5000.0, min(5000.0, st.cavity_integral))
        st.laser_integral = max(-5.0, min(5.0, st.laser_integral))
        st.cavity_out_mv = max(
            -10000.0, min(10000.0, st.cavity_kp * cavity_error + st.cavity_integral)
        )
        st.laser_out_mv = max(
            -10000.0, min(10000.0, 1000.0 * (st.laser_kp * laser_error + st.laser_integral))
        )
    else:
        st.cavity_integral = 0.0
        st.laser_integral = 0.0
        st.cavity_out_mv = 0.0
        st.laser_out_mv = 0.0

    return cavity_error, laser_error


# ----------------------------------------------------------------------- packers


def pack_status(st):
    b = bytearray(STATUS_SIZE)
    struct.pack_into("<B", b, 0, st.adc_bits)
    struct.pack_into("<B", b, 1, 1 if st.lock else 0)
    struct.pack_into("<B", b, 2, st.dac_mode)
    struct.pack_into("<B", b, 3, 1 if st.reference_valid else 0)
    struct.pack_into("<B", b, 4, 1 if st.capture_active else 0)
    struct.pack_into("<B", b, 5, 1 if st.settings_dirty else 0)
    struct.pack_into("<B", b, 6, 1 if st.loaded_from_flash else 0)
    struct.pack_into("<B", b, 7, 1 if st.last_save_ok else 0)
    struct.pack_into("<H", b, 8, st.threshold_high & 0xFFFF)
    struct.pack_into("<H", b, 10, st.threshold_low & 0xFFFF)
    struct.pack_into("<H", b, 12, st.capture_collected & 0xFFFF)
    struct.pack_into("<H", b, 14, st.capture_target & 0xFFFF)
    struct.pack_into("<H", b, 16, st.capture_averaged & 0xFFFF)
    struct.pack_into("<H", b, 18, st.stream_flags & 0xFFFF)
    struct.pack_into("<I", b, 20, st.scan_samples())
    struct.pack_into("<I", b, 24, st.aggregate_hz())
    struct.pack_into("<Q", b, 28, st.sample_period_ps())
    struct.pack_into("<I", b, 36, st.stride)
    struct.pack_into("<I", b, 40, st.roi_half_width)
    struct.pack_into("<I", b, 44, st.fit_half_width)
    struct.pack_into("<f", b, 48, st.cavity_kp)
    struct.pack_into("<f", b, 52, st.cavity_ki)
    struct.pack_into("<f", b, 56, st.laser_kp)
    struct.pack_into("<f", b, 60, st.laser_ki)
    struct.pack_into("<f", b, 64, st.laser_kd)
    struct.pack_into("<f", b, 68, st.cavity_ref)
    struct.pack_into("<f", b, 72, st.laser_ref)
    struct.pack_into("<H", b, 76, st.waveform_bins & 0xFFFF)
    struct.pack_into("<H", b, 78, st.waveform_interval_scans & 0xFFFF)
    struct.pack_into("<I", b, 80, st.scan_seq & 0xFFFFFFFF)
    struct.pack_into("<I", b, 84, st.uptime_ms())
    struct.pack_into("<H", b, 88, FW_VERSION)
    struct.pack_into("<B", b, 90, 1 if st.link_up else 0)
    struct.pack_into("<B", b, 91, 1 if st.dhcp else 0)
    struct.pack_into("<I", b, 92, 0)
    assert len(b) == STATUS_SIZE
    return bytes(b)


def pack_scan(st, cavity_error, laser_error):
    b = bytearray(SCAN_SIZE)
    for i in range(6):
        struct.pack_into("<f", b, i * 4, st.ticks[i])
    struct.pack_into("<f", b, 24, st.r_up)
    struct.pack_into("<f", b, 28, st.r_dn)
    struct.pack_into("<f", b, 32, st.r_final)
    struct.pack_into("<f", b, 36, st.cavity_out_mv)
    struct.pack_into("<f", b, 40, st.laser_out_mv)
    struct.pack_into("<f", b, 44, st.cavity_pos)
    struct.pack_into("<I", b, 48, st.scan_seq & 0xFFFFFFFF)
    struct.pack_into("<B", b, 52, 1 if st.lock else 0)
    struct.pack_into("<B", b, 53, st.peaks_valid & 0xFF)
    struct.pack_into("<H", b, 54, 0)
    struct.pack_into("<f", b, 56, cavity_error)
    struct.pack_into("<f", b, 60, laser_error)
    struct.pack_into("<f", b, 64, st.cavity_integral)
    struct.pack_into("<f", b, 68, st.laser_integral)
    for i in range(6):
        struct.pack_into("<H", b, 72 + i * 2, st.points[i] & 0xFFFF)
    struct.pack_into("<I", b, 84, st.scan_samples())
    struct.pack_into("<Q", b, 88, st.sample_period_ps())
    assert len(b) == SCAN_SIZE
    return bytes(b)


def pack_adc_config(st):
    b = bytearray(ADC_CONFIG_SIZE)
    aggregate_hz = st.aggregate_hz()
    pair_trigger_hz = aggregate_hz // 2
    struct.pack_into("<B", b, 0, st.adc_bits)
    struct.pack_into("<B", b, 1, 20 if st.adc_bits == 16 else 14)
    struct.pack_into("<H", b, 2, 0)
    struct.pack_into("<I", b, 4, st.scan_samples())
    struct.pack_into("<I", b, 8, TIMER_KERNEL_HZ // pair_trigger_hz)
    struct.pack_into("<I", b, 12, TIMER_KERNEL_HZ)
    struct.pack_into("<I", b, 16, pair_trigger_hz)
    struct.pack_into("<I", b, 20, aggregate_hz)
    struct.pack_into("<Q", b, 24, st.sample_period_ps() * 2)
    struct.pack_into("<Q", b, 32, st.sample_period_ps())
    assert len(b) == ADC_CONFIG_SIZE
    return bytes(b)


def pack_diag(st):
    b = bytearray(DIAG_SIZE)
    struct.pack_into("<I", b, 0, st.adc_overrun)
    struct.pack_into("<I", b, 4, st.adc_pending_drop)
    struct.pack_into("<I", b, 8, st.adc_deadline_miss)
    struct.pack_into("<I", b, 12, st.adc_process_last_cycles)
    struct.pack_into("<I", b, 16, st.adc_process_max_cycles)
    struct.pack_into("<I", b, 20, st.udp_rx_packets & 0xFFFFFFFF)
    struct.pack_into("<I", b, 24, st.udp_tx_packets & 0xFFFFFFFF)
    struct.pack_into("<I", b, 28, st.udp_drop_packets & 0xFFFFFFFF)
    struct.pack_into("<I", b, 32, st.waveform_tx_chunks & 0xFFFFFFFF)
    struct.pack_into("<I", b, 36, st.uptime_ms())
    struct.pack_into("<I", b, 40, st.scan_seq & 0xFFFFFFFF)
    struct.pack_into("<H", b, 44, FW_VERSION)
    struct.pack_into("<B", b, 46, 1 if st.link_up else 0)
    struct.pack_into("<B", b, 47, 1 if st.dhcp else 0)
    assert len(b) == DIAG_SIZE
    return bytes(b)


def pack_reference_done(st):
    b = bytearray(REFERENCE_DONE_SIZE)
    struct.pack_into("<B", b, 0, 1 if st.reference_valid else 0)
    struct.pack_into("<B", b, 1, 1 if st.last_save_ok else 0)
    struct.pack_into("<H", b, 2, st.capture_averaged & 0xFFFF)
    struct.pack_into("<f", b, 4, st.cavity_ref)
    struct.pack_into("<f", b, 8, st.laser_ref)
    struct.pack_into("<I", b, 12, st.scan_seq & 0xFFFFFFFF)
    assert len(b) == REFERENCE_DONE_SIZE
    return bytes(b)


def build_waveform_chunks(st):
    """
    Max-envelope decimation of the current trace into >=1 event payloads.

    Exact 64-bit tiling: bin i covers [i*n/total, (i+1)*n/total), so the bins cover
    the whole scan with no uncovered tail even when n is not a multiple of total.
    The header's samples_per_bin is the nominal floor value n // total.
    """
    total_bins = st.waveform_bins
    if total_bins <= 0:
        return []

    trace = st.trace
    n = len(trace)
    if n <= 0:
        return []

    nominal = n // total_bins
    if nominal < 1:
        nominal = 1

    bins = []
    for i in range(total_bins):
        lo = (i * n) // total_bins
        hi = ((i + 1) * n) // total_bins
        if hi <= lo:
            hi = lo + 1
        if lo >= n:
            bins.append(0)
            continue
        if hi > n:
            hi = n
        # Maximum, not a stride sample: narrow Fabry-Perot peaks must survive.
        bins.append(max(trace[lo:hi]))

    chunks = []
    offset = 0
    while offset < total_bins:
        count = min(MAX_BINS_PER_CHUNK, total_bins - offset)
        last = 1 if (offset + count) >= total_bins else 0
        head = bytearray(WAVEFORM_HEADER_SIZE)
        struct.pack_into("<I", head, 0, st.scan_seq & 0xFFFFFFFF)
        struct.pack_into("<H", head, 4, total_bins & 0xFFFF)
        struct.pack_into("<H", head, 6, offset & 0xFFFF)
        struct.pack_into("<H", head, 8, count & 0xFFFF)
        struct.pack_into("<B", head, 10, st.adc_bits)
        struct.pack_into("<B", head, 11, last)
        struct.pack_into("<I", head, 12, nominal)
        struct.pack_into("<Q", head, 16, st.sample_period_ps())
        struct.pack_into("<I", head, 24, n)
        body = struct.pack("<%dH" % count, *bins[offset : offset + count])
        chunks.append(bytes(head) + body)
        offset += count
    return chunks


# ------------------------------------------------------------------------ simulator


class Simulator(object):
    def __init__(self, port, bins, drop_rate, bind_host, quiet):
        self.st = SimState(bins)
        self.drop_rate = drop_rate
        self.quiet = quiet
        self.rng = random.Random(0xC0FFEE)
        self.maker = TraceMaker(self.rng)

        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        try:
            self.sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
        except OSError:
            pass
        self.sock.bind((bind_host, port))
        self.port = self.sock.getsockname()[1]

        # Replies go to the source of the most recent valid datagram (spec).
        self.client = None
        self.waveform_armed = False
        self.cavity_error = 0.0
        self.laser_error = 0.0

    # -- plumbing ----------------------------------------------------------

    def log(self, message):
        if not self.quiet:
            sys.stdout.write(message + "\n")
            sys.stdout.flush()

    def send_to(self, addr, datagram):
        if addr is None:
            return
        if self.drop_rate > 0.0 and self.rng.random() < self.drop_rate:
            self.st.udp_drop_packets += 1
            return
        try:
            self.sock.sendto(datagram, addr)
            self.st.udp_tx_packets += 1
        except OSError as exc:
            self.log("send failed: %s" % exc)

    def reply(self, addr, cmd, err, payload=b""):
        self.send_to(addr, encode(TYPE_RESP, cmd, err, payload))

    def event(self, cmd, payload):
        self.send_to(self.client, encode(TYPE_EVENT, cmd, ERR_OK, payload))

    # -- scan engine -------------------------------------------------------

    def step_scan(self):
        st = self.st
        st.scan_seq = (st.scan_seq + 1) & 0xFFFFFFFF
        self.maker.build(st, time.time() - st.start_time)
        self.cavity_error, self.laser_error = update_control(st)

        if st.capture_active:
            st.capture_collected += 1
            st._cap_cavity_sum += st.cavity_pos
            st._cap_laser_sum += st.r_final
            if st.capture_collected >= st.capture_target:
                count = max(1, st.capture_collected)
                st.cavity_ref = st._cap_cavity_sum / count
                st.laser_ref = st._cap_laser_sum / count
                st.capture_averaged = st.capture_collected
                st.capture_active = 0
                st.reference_valid = 1
                st.settings_dirty = 1
                st._cap_cavity_sum = 0.0
                st._cap_laser_sum = 0.0
                self.event(EVT_REFERENCE_DONE, pack_reference_done(st))
                self.log("capture done: cavity_ref=%.2f laser_ref=%.4f"
                         % (st.cavity_ref, st.laser_ref))

        if st.stream_flags & 0x01:
            self.event(EVT_SCAN, pack_scan(st, self.cavity_error, self.laser_error))

        interval = st.waveform_interval_scans if st.waveform_interval_scans > 0 else 1
        due = (st.stream_flags & 0x02) and (st.scan_seq % interval == 0)
        if due or self.waveform_armed:
            self.waveform_armed = False
            for chunk in build_waveform_chunks(st):
                self.event(EVT_WAVEFORM, chunk)
                st.waveform_tx_chunks += 1

    # -- command handling --------------------------------------------------

    def handle(self, datagram, addr):
        self.st.udp_rx_packets += 1
        frame = decode(datagram)
        if frame is None:
            # A real board answers a bad CRC only if it can parse the header; a
            # corrupt datagram is simply dropped here.
            self.st.udp_drop_packets += 1
            return

        ptype, cmd, _err, payload = frame
        self.client = addr

        if ptype == TYPE_PING:
            # Ping echoes its payload back as a response.
            self.send_to(addr, encode(TYPE_PING, cmd, ERR_OK, payload))
            return

        if ptype != TYPE_CMD:
            return

        st = self.st

        # ---- helpers used by the length checks below ----
        def bad_length():
            self.reply(addr, cmd, ERR_BAD_LENGTH)

        def rejected():
            self.reply(addr, cmd, ERR_REJECTED)

        def ok(pl=b""):
            self.reply(addr, cmd, ERR_OK, pl)

        if cmd == CMD_GET_STATUS:
            ok(pack_status(st))

        elif cmd == CMD_SET_LOCK:
            if len(payload) != 1:
                bad_length()
            elif payload[0] and not (st.reference_valid and not st.capture_active):
                # SET_LOCK 1 needs a valid reference and no active capture.
                rejected()
            else:
                st.lock = 1 if payload[0] else 0
                st.settings_dirty = 1
                ok()

        elif cmd == CMD_SET_PI_GAINS:
            if len(payload) != 20:
                bad_length()
            else:
                (st.cavity_kp, st.cavity_ki, st.laser_kp,
                 st.laser_ki, st.laser_kd) = struct.unpack("<5f", payload)
                st.settings_dirty = 1
                ok()

        elif cmd == CMD_SET_REFERENCE:
            if len(payload) != 8:
                bad_length()
            else:
                st.cavity_ref, st.laser_ref = struct.unpack("<2f", payload)
                st.reference_valid = 1
                st.settings_dirty = 1
                ok()

        elif cmd == CMD_SET_DAC_MODE:
            if len(payload) != 1:
                bad_length()
            elif payload[0] > 1:
                rejected()
            else:
                st.dac_mode = payload[0]
                st.settings_dirty = 1
                ok()

        elif cmd == CMD_SET_THRESHOLD:
            if len(payload) == 2:
                (high,) = struct.unpack("<H", payload)
                low = st.threshold_low
            elif len(payload) == 4:
                high, low = struct.unpack("<2H", payload)
            else:
                bad_length()
                return
            limit = full_scale(st.adc_bits)
            if not (1 <= low < high <= limit):
                rejected()
            else:
                st.threshold_high = high
                st.threshold_low = low
                st.settings_dirty = 1
                ok()

        elif cmd == CMD_STREAM_START:
            if len(payload) == 0:
                st.stream_flags = 0x01
            elif len(payload) == 5:
                flags, bins, interval = struct.unpack("<BHH", payload)
                st.stream_flags = flags & 0x03
                if bins:
                    st.waveform_bins = clamp_bins(bins)
                if interval:
                    st.waveform_interval_scans = max(1, min(1000, interval))
            else:
                bad_length()
                return
            ok()
            self.log("stream flags=0x%02X bins=%d interval=%d"
                     % (st.stream_flags, st.waveform_bins, st.waveform_interval_scans))

        elif cmd == CMD_STREAM_STOP:
            if len(payload) != 0:
                bad_length()
            else:
                st.stream_flags = 0
                ok()
                self.log("stream stopped")

        elif cmd == CMD_GET_SCAN_DATA:
            ok(pack_scan(st, self.cavity_error, self.laser_error))

        elif cmd == CMD_CAPTURE_REFERENCE:
            if st.capture_active:
                rejected()
            else:
                st.capture_active = 1
                st.capture_collected = 0
                st.capture_target = 64
                st._cap_cavity_sum = 0.0
                st._cap_laser_sum = 0.0
                ok()

        elif cmd == CMD_SAVE_SETTINGS:
            if st.lock or st.capture_active:
                rejected()
            else:
                self.flash_stall()
                st.settings_dirty = 0
                st.last_save_ok = 1
                ok()

        elif cmd == CMD_SET_SEARCH_CONFIG:
            if len(payload) != 12:
                bad_length()
            else:
                st.stride, st.roi_half_width, st.fit_half_width = struct.unpack("<3I", payload)
                st.settings_dirty = 1
                ok()

        elif cmd == CMD_RESTORE_DEFAULTS:
            if st.lock or st.capture_active:
                rejected()
            else:
                self.flash_stall()
                keep_bins = st.waveform_bins
                fresh = SimState(keep_bins)
                fresh.start_time = st.start_time
                fresh.scan_seq = st.scan_seq
                fresh.udp_rx_packets = st.udp_rx_packets
                fresh.udp_tx_packets = st.udp_tx_packets
                fresh.stream_flags = st.stream_flags
                self.st = fresh
                self.st.loaded_from_flash = 1
                ok()

        elif cmd == CMD_GET_ADC_CONFIG:
            ok(pack_adc_config(st))

        elif cmd == CMD_SET_ADC_RESOLUTION:
            if len(payload) != 1:
                bad_length()
            elif payload[0] not in (12, 16):
                rejected()
            elif st.lock or st.capture_active:
                # Refused while lock or capture is active.
                rejected()
            else:
                self.flash_stall()
                old_bits = st.adc_bits
                new_bits = payload[0]
                # Thresholds survive: the firmware keeps both representations of the
                # same input voltage and switches which pair is active. Nothing is
                # clamped or reset.
                st.threshold_high = thresholds_to(old_bits, new_bits, st.threshold_high)
                st.threshold_low = thresholds_to(old_bits, new_bits, st.threshold_low)
                # cavity_ref is in sample ticks, and the tick count per scan changes
                # with the resolution, so rescale it into the new coordinate system.
                old_n = acquisition(old_bits)[0]
                new_n = acquisition(new_bits)[0]
                if old_n:
                    st.cavity_ref = st.cavity_ref * new_n / float(old_n)
                st.adc_bits = new_bits
                # A resolution change invalidates the reference.
                st.reference_valid = 0
                st.settings_dirty = 1
                ok(pack_adc_config(st))

        elif cmd == CMD_SET_WAVEFORM_CONFIG:
            if len(payload) != 4:
                bad_length()
            else:
                bins, interval = struct.unpack("<2H", payload)
                if bins:
                    st.waveform_bins = clamp_bins(bins)
                if interval:
                    st.waveform_interval_scans = max(1, min(1000, interval))
                st.settings_dirty = 1
                ok()

        elif cmd == CMD_GET_DIAG:
            ok(pack_diag(st))

        elif cmd == CMD_GET_WAVEFORM:
            # Answers with an empty OK first, then arms exactly one capture.
            ok()
            self.waveform_armed = True

        else:
            self.reply(addr, cmd, ERR_NO_CMD)

    def flash_stall(self):
        """Flash erase blocks the firmware main loop - so it blocks ours too."""
        time.sleep(0.25)

    # -- main loop ---------------------------------------------------------

    def run(self):
        self.log("STCL simulator on UDP %d (bins=%d, drop-rate=%.3f, %d-bit: %d samples @ %d ps)"
                 % (self.port, self.st.waveform_bins, self.drop_rate, self.st.adc_bits,
                    self.st.scan_samples(), self.st.sample_period_ps()))
        next_scan = time.perf_counter()
        while True:
            period = scan_period_s(self.st.adc_bits)
            now = time.perf_counter()
            if now >= next_scan:
                next_scan += period
                if next_scan < now:
                    next_scan = now + period
                self.step_scan()

            wait = next_scan - time.perf_counter()
            if wait < 0.0:
                wait = 0.0
            self.sock.settimeout(wait)
            try:
                datagram, addr = self.sock.recvfrom(2048)
            except socket.timeout:
                continue
            except OSError as exc:
                self.log("recv failed: %s" % exc)
                continue
            self.handle(datagram, addr)


def clamp_bins(bins):
    """1..63 clamps up to 64, >1024 down to 1024, then down to a multiple of 8."""
    bins = max(64, min(1024, bins))
    return bins - (bins % 8)


def main(argv=None):
    parser = argparse.ArgumentParser(description="STCL UDP device simulator")
    parser.add_argument("--port", type=int, default=5100, help="UDP port (default 5100)")
    parser.add_argument("--bins", type=int, default=512, help="waveform bins (default 512)")
    parser.add_argument("--drop-rate", type=float, default=0.0,
                        help="fraction of outgoing datagrams to drop, 0..1")
    parser.add_argument("--bind", default="", help="bind address (default all interfaces)")
    parser.add_argument("--quiet", action="store_true", help="suppress log lines")
    args = parser.parse_args(argv)

    drop = max(0.0, min(1.0, args.drop_rate))

    sim = Simulator(args.port, clamp_bins(args.bins), drop, args.bind, args.quiet)
    try:
        sim.run()
    except KeyboardInterrupt:
        sim.log("stopped")
    return 0


if __name__ == "__main__":
    sys.exit(main())
