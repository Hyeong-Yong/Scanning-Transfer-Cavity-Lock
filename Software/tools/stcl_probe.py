#!/usr/bin/env python3
"""
STCL probe - a small command-line client for a real board or for stcl_sim.py.

    python3 stcl_probe.py <ip> status|adc|diag|scan|stream|discover

It frames requests exactly as PROTOCOL_V2.md specifies, decodes the reply, prints
the fields, and checks every payload length against the spec - a mismatch is
reported loudly instead of being decoded into garbage.

The codec block below is deliberately a copy of the one in stcl_sim.py so that each
script stays runnable on its own with no shared module.

Examples
    python3 stcl_probe.py 192.168.50.200 status
    python3 stcl_probe.py 127.0.0.1 stream --port 5111 --seconds 2 --bins 256
    python3 stcl_probe.py 255.255.255.255 discover
"""

import argparse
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
CMD_STREAM_START = 0x0007
CMD_STREAM_STOP = 0x0008
CMD_GET_SCAN_DATA = 0x0009
CMD_GET_ADC_CONFIG = 0x000E
CMD_GET_DIAG = 0x0011
CMD_GET_WAVEFORM = 0x0012

EVT_SCAN = 0x8001
EVT_REFERENCE_DONE = 0x8002
EVT_WAVEFORM = 0x8003

ERR_TEXT = {
    0x0000: "OK",
    0x0020: "MAX_LENGTH",
    0x0021: "CRC",
    0x0022: "RX_TIMEOUT",
    0x0023: "NO_CMD",
    0x0024: "BAD_LENGTH",
    0x0025: "REJECTED",
}

CMD_NAME = {
    CMD_GET_STATUS: "GET_STATUS",
    CMD_SET_LOCK: "SET_LOCK",
    CMD_STREAM_START: "STREAM_START",
    CMD_STREAM_STOP: "STREAM_STOP",
    CMD_GET_SCAN_DATA: "GET_SCAN_DATA",
    CMD_GET_ADC_CONFIG: "GET_ADC_CONFIG",
    CMD_GET_DIAG: "GET_DIAG",
    CMD_GET_WAVEFORM: "GET_WAVEFORM",
    EVT_SCAN: "EVENT_SCAN",
    EVT_REFERENCE_DONE: "EVENT_REFERENCE_DONE",
    EVT_WAVEFORM: "EVENT_WAVEFORM",
}

# Payload sizes the spec fixes exactly.
STATUS_SIZE = 96
SCAN_SIZE = 96
ADC_CONFIG_SIZE = 40
DIAG_SIZE = 48
REFERENCE_DONE_SIZE = 16
WAVEFORM_HEADER_SIZE = 28
MAX_BINS_PER_CHUNK = 480

PROBLEMS = []
UNREACHABLE_REPORTED = False


def note_problem(text):
    PROBLEMS.append(text)
    print("  !! %s" % text)


def note_unreachable(addr):
    """Reports an ICMP port-unreachable once per run.

    Windows delivers it as a ConnectionResetError on the *next* recv of the same
    UDP socket. It means a host at that address is alive but has nothing bound to
    that port, which is worth telling apart from a board that simply never speaks.
    It is not a spec mismatch, so it stays out of PROBLEMS.
    """
    global UNREACHABLE_REPORTED
    if UNREACHABLE_REPORTED:
        return
    UNREACHABLE_REPORTED = True
    print("  !! ICMP port unreachable from %s:%d - a host answered, but nothing is "
          "listening on that UDP port." % (addr[0], addr[1]))


def check_size(name, payload, expected):
    """Verifies a fixed-size payload against the spec; returns False on mismatch."""
    if len(payload) == expected:
        return True
    note_problem("%s payload is %d B, spec says %d B" % (name, len(payload), expected))
    return len(payload) > expected


def err_text(code):
    return ERR_TEXT.get(code, "0x%04X" % code)


def cmd_name(code):
    return CMD_NAME.get(code, "0x%04X" % code)


# ----------------------------------------------------------------------- transport


def is_own_address(host):
    """True when `host` is one of this machine's addresses.

    Only a local address can be bound, so a successful bind is the answer, and it
    sees manually configured addresses that gethostbyname() alone can miss. A
    datagram sent to such an address never reaches the wire, so the board stays
    silent and every request just times out.
    """
    try:
        probe = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    except OSError:
        return False
    try:
        probe.bind((host, 0))
        return True
    except OSError:
        return False
    finally:
        probe.close()


def open_socket(broadcast=False):
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    if broadcast:
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
    sock.bind(("", 0))
    return sock


def request(sock, addr, cmd, payload=b"", timeout=0.3, retries=3):
    """One request, retried on timeout. Events arriving meanwhile are ignored."""
    datagram = encode(TYPE_CMD, cmd, 0, payload)
    for attempt in range(1, retries + 1):
        sock.sendto(datagram, addr)
        deadline = time.time() + timeout
        while True:
            remaining = deadline - time.time()
            if remaining <= 0.0:
                break
            sock.settimeout(remaining)
            try:
                data, _src = sock.recvfrom(2048)
            except socket.timeout:
                break
            except ConnectionResetError:
                note_unreachable(addr)
                break
            frame = decode(data)
            if frame is None:
                note_problem("undecodable datagram (%d B) while waiting for %s"
                             % (len(data), cmd_name(cmd)))
                continue
            ptype, rcmd, rerr, rpayload = frame
            if ptype == TYPE_EVENT:
                continue                      # fire-and-forget, never a reply
            if rcmd == cmd:
                return ptype, rerr, rpayload
        print("  .. timeout %d/%d on %s" % (attempt, retries, cmd_name(cmd)))
    return None


def require(reply, cmd):
    if reply is None:
        print("no reply to %s" % cmd_name(cmd))
        return None
    ptype, err, payload = reply
    if ptype != TYPE_RESP:
        note_problem("%s answered with frame type %d, expected 1 (resp)" % (cmd_name(cmd), ptype))
    if err != 0:
        print("%s -> error %s" % (cmd_name(cmd), err_text(err)))
        return None
    return payload


# ------------------------------------------------------------------------ decoders


def show_status(p):
    ok = check_size("STATUS", p, STATUS_SIZE)
    if not ok:
        return None
    (adc_bits, lock, dac_mode, ref_valid, cap_active, dirty,
     from_flash, save_ok) = struct.unpack_from("<8B", p, 0)
    (th_high, th_low, cap_collected, cap_target,
     cap_averaged, stream_flags) = struct.unpack_from("<6H", p, 8)
    scan_samples, aggregate_hz = struct.unpack_from("<2I", p, 20)
    (sample_period_ps,) = struct.unpack_from("<Q", p, 28)
    stride, roi_half, fit_half = struct.unpack_from("<3I", p, 36)
    gains = struct.unpack_from("<7f", p, 48)
    bins, interval = struct.unpack_from("<2H", p, 76)
    scan_seq, uptime_ms = struct.unpack_from("<2I", p, 80)
    (fw,) = struct.unpack_from("<H", p, 88)
    link_up, dhcp = struct.unpack_from("<2B", p, 90)
    (reserved,) = struct.unpack_from("<I", p, 92)

    print("STATUS")
    print("  adc_bits          %d" % adc_bits)
    print("  lock              %d      dac_mode %d" % (lock, dac_mode))
    print("  reference_valid   %d      capture_active %d" % (ref_valid, cap_active))
    print("  settings_dirty    %d      loaded_from_flash %d   last_save_ok %d"
          % (dirty, from_flash, save_ok))
    print("  threshold         high=%d low=%d" % (th_high, th_low))
    print("  capture           collected=%d target=%d averaged=%d"
          % (cap_collected, cap_target, cap_averaged))
    print("  stream_flags      0x%04X (scan=%d waveform=%d)"
          % (stream_flags, stream_flags & 1, (stream_flags >> 1) & 1))
    print("  scan_samples      %d" % scan_samples)
    print("  aggregate_hz      %d" % aggregate_hz)
    print("  sample_period     %d ps (%.4f us)" % (sample_period_ps, sample_period_ps / 1e6))
    print("  search            stride=%d roi_half=%d fit_half=%d" % (stride, roi_half, fit_half))
    print("  cavity_kp/ki      %.6g / %.6g" % (gains[0], gains[1]))
    print("  laser_kp/ki/kd    %.6g / %.6g / %.6g" % (gains[2], gains[3], gains[4]))
    print("  cavity_ref        %.4f ticks" % gains[5])
    print("  laser_ref         %.6f" % gains[6])
    print("  waveform          bins=%d interval_scans=%d" % (bins, interval))
    print("  scan_seq          %d" % scan_seq)
    print("  uptime_ms         %d" % uptime_ms)
    print("  fw_version        %d.%d" % (fw >> 8, fw & 0xFF))
    print("  link_up           %d      dhcp %d" % (link_up, dhcp))
    if reserved != 0:
        note_problem("STATUS reserved word at offset 92 is 0x%08X, spec says 0" % reserved)
    return {"bins": bins, "interval": interval, "sample_period_ps": sample_period_ps,
            "scan_samples": scan_samples, "adc_bits": adc_bits,
            "threshold_high": th_high, "threshold_low": th_low}


def decode_scan(p):
    if not check_size("SCAN", p, SCAN_SIZE):
        return None
    ticks = struct.unpack_from("<6f", p, 0)
    r_up, r_dn, r_final, cav_mv, las_mv, cav_pos = struct.unpack_from("<6f", p, 24)
    (scan_seq,) = struct.unpack_from("<I", p, 48)
    lock, peaks_valid = struct.unpack_from("<2B", p, 52)
    (reserved,) = struct.unpack_from("<H", p, 54)
    cav_err, las_err, cav_int, las_int = struct.unpack_from("<4f", p, 56)
    points = struct.unpack_from("<6H", p, 72)
    (scan_samples,) = struct.unpack_from("<I", p, 84)
    (sample_period_ps,) = struct.unpack_from("<Q", p, 88)
    return {
        "ticks": ticks, "r_up": r_up, "r_dn": r_dn, "r_final": r_final,
        "cavity_out_mv": cav_mv, "laser_out_mv": las_mv, "cavity_pos": cav_pos,
        "scan_seq": scan_seq, "lock": lock, "peaks_valid": peaks_valid,
        "reserved": reserved, "cavity_error": cav_err, "laser_error": las_err,
        "cavity_integral": cav_int, "laser_integral": las_int, "points": points,
        "scan_samples": scan_samples, "sample_period_ps": sample_period_ps,
    }


def show_scan(p):
    s = decode_scan(p)
    if s is None:
        return None
    us = s["sample_period_ps"] / 1e6
    labels = ["t_m1_up", "t_s_up", "t_m2_up", "t_m1_dn", "t_s_dn", "t_m2_dn"]
    point_labels = ["up M1", "up S", "up M2", "dn M2", "dn S", "dn M1"]
    print("SCAN  seq=%d lock=%d peaks_valid=0x%02X (up=%s down=%s)"
          % (s["scan_seq"], s["lock"], s["peaks_valid"],
             "yes" if (s["peaks_valid"] & 0x07) == 0x07 else "no",
             "yes" if (s["peaks_valid"] & 0x38) == 0x38 else "no"))
    for i in range(6):
        print("  %-8s %10.3f ticks  %10.3f us" % (labels[i], s["ticks"][i], s["ticks"][i] * us))
    print("  peak_points     " + "  ".join(
        "%s=%d" % (point_labels[i], s["points"][i]) for i in range(6)))
    print("  r_up/r_dn/final %.6f / %.6f / %.6f" % (s["r_up"], s["r_dn"], s["r_final"]))
    print("  cavity_pos      %.4f ticks" % s["cavity_pos"])
    print("  cavity_error    %.6g      laser_error %.6g" % (s["cavity_error"], s["laser_error"]))
    print("  integrals       cavity=%.6g laser=%.6g" % (s["cavity_integral"], s["laser_integral"]))
    print("  outputs         cavity=%.2f mV laser=%.2f mV" % (s["cavity_out_mv"], s["laser_out_mv"]))
    print("  scan_samples    %d   sample_period %d ps" % (s["scan_samples"], s["sample_period_ps"]))
    if s["reserved"] != 0:
        note_problem("SCAN reserved word at offset 54 is 0x%04X, spec says 0" % s["reserved"])
    return s


def show_adc(p):
    if not check_size("ADC_CONFIG", p, ADC_CONFIG_SIZE):
        return None
    bits, cycles = struct.unpack_from("<2B", p, 0)
    (reserved,) = struct.unpack_from("<H", p, 2)
    scan_samples, timer_period, timer_kernel, pair_hz, aggregate_hz = struct.unpack_from("<5I", p, 4)
    pair_period_ps, sample_period_ps = struct.unpack_from("<2Q", p, 24)
    print("ADC_CONFIG")
    print("  resolution_bits   %d" % bits)
    print("  total_adc_cycles  %d" % cycles)
    print("  scan_samples      %d" % scan_samples)
    print("  timer_period_tick %d" % timer_period)
    print("  timer_kernel_hz   %d" % timer_kernel)
    print("  pair_trigger_hz   %d" % pair_hz)
    print("  aggregate_hz      %d" % aggregate_hz)
    print("  pair_period_ps    %d" % pair_period_ps)
    print("  sample_period_ps  %d (%.4f us)" % (sample_period_ps, sample_period_ps / 1e6))
    if reserved != 0:
        note_problem("ADC_CONFIG reserved word at offset 2 is 0x%04X, spec says 0" % reserved)
    return True


def show_diag(p):
    if not check_size("DIAG", p, DIAG_SIZE):
        return None
    values = struct.unpack_from("<11I", p, 0)
    (fw,) = struct.unpack_from("<H", p, 44)
    link_up, dhcp = struct.unpack_from("<2B", p, 46)
    names = ["adc_overrun", "adc_pending_drop", "adc_deadline_miss",
             "adc_process_last_cycles", "adc_process_max_cycles",
             "udp_rx_packets", "udp_tx_packets", "udp_drop_packets",
             "waveform_tx_chunks", "uptime_ms", "scan_seq"]
    print("DIAG")
    for name, value in zip(names, values):
        print("  %-24s %d" % (name, value))
    print("  %-24s %d.%d" % ("fw_version", fw >> 8, fw & 0xFF))
    print("  %-24s %d" % ("link_up", link_up))
    print("  %-24s %d" % ("dhcp", dhcp))
    return True


def decode_waveform_chunk(p):
    if len(p) < WAVEFORM_HEADER_SIZE:
        note_problem("WAVEFORM chunk is %d B, shorter than the %d B header"
                     % (len(p), WAVEFORM_HEADER_SIZE))
        return None
    (scan_seq,) = struct.unpack_from("<I", p, 0)
    total_bins, bin_offset, bin_count = struct.unpack_from("<3H", p, 4)
    bits, flags = struct.unpack_from("<2B", p, 10)
    (samples_per_bin,) = struct.unpack_from("<I", p, 12)
    (sample_period_ps,) = struct.unpack_from("<Q", p, 16)
    (scan_samples,) = struct.unpack_from("<I", p, 24)

    expected = WAVEFORM_HEADER_SIZE + 2 * bin_count
    if len(p) != expected:
        note_problem("WAVEFORM chunk is %d B, spec says 28 + 2*bin_count = %d B"
                     % (len(p), expected))
        if len(p) < expected:
            return None
    if bin_count > MAX_BINS_PER_CHUNK:
        note_problem("WAVEFORM bin_count %d exceeds the 480 ceiling" % bin_count)
    if bin_offset + bin_count > total_bins:
        note_problem("WAVEFORM chunk spans past total_bins (%d + %d > %d)"
                     % (bin_offset, bin_count, total_bins))
        return None
    bins = struct.unpack_from("<%dH" % bin_count, p, WAVEFORM_HEADER_SIZE)
    return {"scan_seq": scan_seq, "total_bins": total_bins, "bin_offset": bin_offset,
            "bin_count": bin_count, "resolution_bits": bits, "flags": flags,
            "scan_samples": scan_samples,
            "samples_per_bin": samples_per_bin, "sample_period_ps": sample_period_ps,
            "bins": bins}


# ----------------------------------------------------------------------- commands


def do_status(sock, addr):
    p = require(request(sock, addr, CMD_GET_STATUS), CMD_GET_STATUS)
    return show_status(p) if p is not None else None


def do_adc(sock, addr):
    p = require(request(sock, addr, CMD_GET_ADC_CONFIG), CMD_GET_ADC_CONFIG)
    return show_adc(p) if p is not None else None


def do_diag(sock, addr):
    p = require(request(sock, addr, CMD_GET_DIAG), CMD_GET_DIAG)
    return show_diag(p) if p is not None else None


def do_scan(sock, addr):
    p = require(request(sock, addr, CMD_GET_SCAN_DATA), CMD_GET_SCAN_DATA)
    return show_scan(p) if p is not None else None


def do_stream(sock, addr, seconds, bins, interval, want_waveform):
    """STREAM_START, listen, reassemble, report, STREAM_STOP."""
    flags = 1 | (2 if want_waveform else 0)
    payload = struct.pack("<BHH", flags, bins, interval)
    if require(request(sock, addr, CMD_STREAM_START, payload), CMD_STREAM_START) is None:
        return None
    print("streaming for %.1f s (flags=0x%02X bins=%d interval=%d)"
          % (seconds, flags, bins, interval))

    scan_count = 0
    waveform_chunks = 0
    waveform_frames = 0
    gaps = 0
    last_seq = None
    first_scan = None
    last_scan = None
    partial = {}
    completed = None

    deadline = time.time() + seconds
    while True:
        remaining = deadline - time.time()
        if remaining <= 0.0:
            break
        sock.settimeout(remaining)
        try:
            data, _src = sock.recvfrom(2048)
        except socket.timeout:
            break
        except ConnectionResetError:
            note_unreachable(addr)
            break
        frame = decode(data)
        if frame is None:
            note_problem("undecodable event datagram (%d B)" % len(data))
            continue
        ptype, cmd, err, p = frame
        if ptype != TYPE_EVENT:
            continue
        if err != 0:
            note_problem("event %s carries error %s" % (cmd_name(cmd), err_text(err)))

        if cmd == EVT_SCAN:
            s = decode_scan(p)
            if s is None:
                continue
            scan_count += 1
            if first_scan is None:
                first_scan = s
            last_scan = s
            if last_seq is not None and s["scan_seq"] > last_seq:
                gaps += s["scan_seq"] - last_seq - 1
            last_seq = s["scan_seq"]

        elif cmd == EVT_WAVEFORM:
            chunk = decode_waveform_chunk(p)
            if chunk is None:
                continue
            waveform_chunks += 1
            seq = chunk["scan_seq"]
            entry = partial.get(seq)
            if entry is None or entry["total"] != chunk["total_bins"]:
                entry = {"total": chunk["total_bins"],
                         "bins": [None] * chunk["total_bins"],
                         "spb": chunk["samples_per_bin"],
                         "period": chunk["sample_period_ps"],
                         "bits": chunk["resolution_bits"]}
                # A newer scan makes the older partial unreachable - drop it, the
                # same rule the C# client follows.
                partial = {seq: entry}
            for i in range(chunk["bin_count"]):
                entry["bins"][chunk["bin_offset"] + i] = chunk["bins"][i]
            if all(v is not None for v in entry["bins"]):
                waveform_frames += 1
                completed = (seq, entry)
                partial.pop(seq, None)

        elif cmd == EVT_REFERENCE_DONE:
            check_size("REFERENCE_DONE", p, REFERENCE_DONE_SIZE)

    request(sock, addr, CMD_STREAM_STOP)

    print("scan events      %d in %.1f s (%.1f Hz)" % (scan_count, seconds,
                                                       scan_count / seconds if seconds else 0.0))
    print("scan_seq gaps    %d" % gaps)
    print("waveform chunks  %d -> %d complete frame(s)" % (waveform_chunks, waveform_frames))

    if last_scan is not None:
        show_scan_summary(first_scan, last_scan)
    if completed is not None:
        show_waveform_summary(completed[0], completed[1], last_scan)
    return {"scans": scan_count, "gaps": gaps, "chunks": waveform_chunks,
            "frames": waveform_frames}


def show_scan_summary(first_scan, last_scan):
    us = last_scan["sample_period_ps"] / 1e6
    print("last scan seq=%d peaks_valid=0x%02X" % (last_scan["scan_seq"], last_scan["peaks_valid"]))
    labels = ["t_m1_up", "t_s_up", "t_m2_up", "t_m1_dn", "t_s_dn", "t_m2_dn"]
    for i in range(6):
        drift = last_scan["ticks"][i] - first_scan["ticks"][i]
        print("  %-8s %10.3f ticks  %10.3f us  (drift %+.3f ticks)"
              % (labels[i], last_scan["ticks"][i], last_scan["ticks"][i] * us, drift))
    print("  r_final %.6f  cavity_error %.4f  laser_error %.6f"
          % (last_scan["r_final"], last_scan["cavity_error"], last_scan["laser_error"]))


def show_waveform_summary(seq, entry, last_scan):
    bins = entry["bins"]
    spb = entry["spb"]
    us = entry["period"] / 1e6
    peak_value = max(bins)
    peak_index = bins.index(peak_value)
    print("waveform seq=%d bins=%d samples_per_bin=%d resolution=%d bit"
          % (seq, len(bins), spb, entry["bits"]))
    print("  bin span         0 .. %.1f us" % (len(bins) * spb * us))
    print("  min/max code     %d / %d" % (min(bins), peak_value))
    print("  tallest bin      #%d at %.2f us" % (peak_index, (peak_index + 0.5) * spb * us))

    # Sanity: the tallest waveform bin should sit on one of the reported peaks.
    if last_scan is not None:
        bin_us = (peak_index + 0.5) * spb * us
        best = min(abs(bin_us - t * us) for t in last_scan["ticks"])
        span = spb * us
        print("  nearest reported peak is %.2f us away (one bin = %.2f us)" % (best, span))
        if best > 3.0 * span:
            note_problem("tallest waveform bin is %.2f us from every reported peak tick" % best)

    # A crude ASCII envelope so the trace can be eyeballed without a GUI.
    columns = 72
    rows = 12
    step = max(1, len(bins) // columns)
    coarse = [max(bins[i:i + step]) for i in range(0, len(bins), step)][:columns]
    top = max(1, max(coarse))
    print("  envelope (max-decimated, full scale %d):" % top)
    for row in range(rows, 0, -1):
        level = top * row / rows
        line = "".join("#" if v >= level else " " for v in coarse)
        print("   |" + line)
    print("   +" + "-" * len(coarse))


def do_discover(sock, addr, seconds=1.5):
    """Broadcast GET_STATUS and list everything that answers."""
    datagram = encode(TYPE_CMD, CMD_GET_STATUS, 0, b"")
    sock.sendto(datagram, addr)
    print("broadcast GET_STATUS to %s:%d, listening %.1f s" % (addr[0], addr[1], seconds))
    found = []
    deadline = time.time() + seconds
    while True:
        remaining = deadline - time.time()
        if remaining <= 0.0:
            break
        sock.settimeout(remaining)
        try:
            data, src = sock.recvfrom(2048)
        except socket.timeout:
            break
        except ConnectionResetError:
            # One unreachable host must not end a sweep the others can still answer.
            note_unreachable(addr)
            continue
        frame = decode(data)
        if frame is None:
            continue
        ptype, cmd, err, p = frame
        if ptype != TYPE_RESP or cmd != CMD_GET_STATUS:
            continue
        if not check_size("STATUS", p, STATUS_SIZE):
            continue
        adc_bits = p[0]
        (fw,) = struct.unpack_from("<H", p, 88)
        (uptime,) = struct.unpack_from("<I", p, 84)
        found.append(src)
        print("  %s:%d  fw %d.%d  %d-bit  uptime %d ms"
              % (src[0], src[1], fw >> 8, fw & 0xFF, adc_bits, uptime))
    if not found:
        print("  no devices answered")
    return found


# ---------------------------------------------------------------------------- main


def main(argv=None):
    parser = argparse.ArgumentParser(description="STCL UDP probe")
    parser.add_argument("ip", help="board address, or 255.255.255.255 for discover")
    parser.add_argument("command",
                        choices=["status", "adc", "diag", "scan", "stream", "discover"])
    parser.add_argument("--port", type=int, default=5100)
    parser.add_argument("--seconds", type=float, default=2.0,
                        help="listen time for stream/discover")
    parser.add_argument("--bins", type=int, default=0,
                        help="STREAM_START bins (0 = keep current)")
    parser.add_argument("--interval", type=int, default=0,
                        help="STREAM_START waveform interval in scans (0 = keep current)")
    parser.add_argument("--no-waveform", action="store_true",
                        help="stream scan events only")
    args = parser.parse_args(argv)

    broadcast = args.command == "discover" or args.ip.endswith(".255")

    try:
        resolved = socket.gethostbyname(args.ip)
    except OSError:
        resolved = args.ip

    # 127.0.0.0/8 is the documented way to reach tools/stcl_sim.py; any other local
    # address is a misconfiguration that would otherwise look like a dead board.
    if not broadcast and not resolved.startswith("127.") and is_own_address(args.ip):
        print("%s is this PC's own address, so nothing sent to it reaches the board."
              % resolved)
        print("Give the PC a different address on the board's subnet, e.g. "
              "192.168.50.10/24 for a board on 192.168.50.200,")
        print("or use 127.0.0.1 for tools/stcl_sim.py.")
        return 2

    sock = open_socket(broadcast=broadcast)
    addr = (args.ip, args.port)

    try:
        if args.command == "status":
            do_status(sock, addr)
        elif args.command == "adc":
            do_adc(sock, addr)
        elif args.command == "diag":
            do_diag(sock, addr)
        elif args.command == "scan":
            do_scan(sock, addr)
        elif args.command == "stream":
            do_stream(sock, addr, args.seconds, args.bins, args.interval,
                      not args.no_waveform)
        elif args.command == "discover":
            do_discover(sock, addr, args.seconds)
    finally:
        sock.close()

    if PROBLEMS:
        print("\n%d spec mismatch(es):" % len(PROBLEMS))
        for problem in PROBLEMS:
            print("  - %s" % problem)
        return 2

    print("\nno spec mismatches")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except KeyboardInterrupt:
        sys.exit(130)
    except BrokenPipeError:
        # Piping into head/less closes stdout early; that is not a probe failure.
        try:
            sys.stdout.close()
        except Exception:
            pass
        sys.exit(0)
