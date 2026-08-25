# Scanning Transfer Cavity Lock Monitor

WinForms operator panel for the STM32H747 scanning-transfer-cavity-lock board.
Talks the UDP protocol in `../PROTOCOL_V2.md` and plots the live scan waveform with
ScottPlot 5.

Target: **.NET 10**, `net10.0-windows`, C# 13. One NuGet package:
`ScottPlot.WinForms 5.1.58`.

```
Software/
  Scanning Transfer Cavity Lock Monitor.slnx   solution (modern XML format)
  ScanningTransferCavityLockMonitor.csproj
  App.config                                   operator settings
  Program.cs  MainForm.cs  MainForm.Designer.cs
  Protocol/   frame codec and payload parsers
  Device/     UDP transport and the device facade
  Utility/    AppSettings, CsvLogger
  tools/      stcl_sim.py (board simulator), stcl_probe.py (CLI client)
```

## Build and run

**Visual Studio 2026 (or any version that opens `.slnx`)**

1. Open `Scanning Transfer Cavity Lock Monitor.slnx`.
2. Restore happens automatically; press F5.

**Command line**

```
cd Software
dotnet restore
dotnet build -c Release
dotnet run -c Release
```

The executable is named `Scanning Transfer Cavity Lock Monitor.exe` and lands in
`bin/Release/net10.0-windows/`.

The whole UI is built in code — there is no `.resx` and none may be added
(`EnableDefaultEmbeddedResourceItems` is off in the csproj). Editing the form in the
Visual Studio designer is not supported; edit `MainForm.Designer.cs` by hand.

## Pointing it at a board

1. Set **Device IP** and **Port** in the top-left panel (they default to the values in
   `App.config`).
2. Press **Connect**. The app proves the link with one `GET_STATUS`, starts polling
   status at 4 Hz, reads `GET_ADC_CONFIG` once, and copies the board's current gains,
   setpoints, thresholds and search parameters into the edit fields.
3. Press **Start streaming**. The same button becomes **Stop streaming** — one button,
   two states. Streaming enables scan events at the board's scan rate plus a waveform
   frame every `WaveformIntervalScans` scans.
4. **Capture reference**, then **Engage lock**. The lock button stays disabled until the
   board reports `reference_valid` with no capture running, which is why a rejection is
   almost impossible to trigger from the UI.

A successful connect writes the address back to the config file, so the next start
comes up pointing at the same board.

The board does DHCP first and falls back to the static address `192.168.50.200/24`
about 10 s after a failed lease. The PC needs a *different* address on the same
subnet, e.g. `192.168.50.10/24`.

Giving the PC `192.168.50.200` too is the one mistake that looks like a dead board:
the stack short-circuits every datagram to the loopback path, so nothing reaches
the wire and the board's `udp info` stays at `rx/tx/drop: 0 / 0 / 0`. Connect now
refuses that address by name instead of timing out, and the board reports the
clash on its debug UART and in `etnet info`:

```
[E_] IP conflict: 192.168.50.200 is already used by 00:E0:4C:36:01:FE
```

An address on a different subnet (a `169.254.x.x` APIPA address, which is what
Windows picks when a direct link has no DHCP server) fails the same way, minus the
conflict report.

## Pointing it at the simulator

`tools/stcl_sim.py` implements the same protocol with a synthetic six-peak trace, so
the whole UI can be exercised with no hardware. Python 3, standard library only.

```
python3 tools/stcl_sim.py --port 5100
```

Then connect to `127.0.0.1` port `5100`. If port 5100 is taken, run the simulator on
another port and enter that port in the UI:

```
python3 tools/stcl_sim.py --port 5111 --bins 512 --drop-rate 0.02
```

`--drop-rate` throws away that fraction of outgoing datagrams, which is the quickest
way to see the dropped-scan counter move and to confirm the retry logic.

`tools/stcl_probe.py` is a command-line client for the same protocol, useful for
checking a board before blaming the UI:

```
python3 tools/stcl_probe.py 192.168.50.200 status
python3 tools/stcl_probe.py 127.0.0.1 stream --port 5111 --seconds 2
python3 tools/stcl_probe.py 255.255.255.255 discover
```

## App.config keys

`appSettings` in `App.config`. The build copies it next to the executable as
`Scanning Transfer Cavity Lock Monitor.dll.config`, which is the file the app actually
reads and writes; editing it in the output folder takes effect on the next start
without a rebuild.

| Key | Default | Meaning |
|---|---|---|
| `DeviceIp` | `192.168.50.200` | Board address prefilled into the Device IP box. Updated after a successful connect. |
| `DevicePort` | `5100` | UDP port the board listens on. Also updated after a successful connect. |
| `WaveformBins` | `1024` | Bins requested by `STREAM_START`. Valid 64..1024; the firmware rounds down to a multiple of 8. |
| `WaveformIntervalScans` | `10` | Send a waveform every N-th scan, 1..1000. At a 100 Hz scan rate, 10 gives 10 frames/s. |
| `CsvDirectory` | *(empty)* | Where **Log scans to CSV** creates files. Empty means a `csv` folder next to the executable. |

A malformed or out-of-range value falls back to the default rather than stopping the
app; the fallback is written to the debug output.

## What the panels do

**System & debug** — address, connect toggle with a link LED, the single streaming
toggle, the lock toggle with its LED (grey = no reference, amber = reference valid,
green = locked), the ADC-resolution selector, packet and scan-rate counters, the CSV
switch, and an **Error Information** box: status LED, last protocol error code and a
timestamped log. Rejections are normal protocol answers and are phrased as reasons,
e.g. *"Engage lock rejected: capture a reference first"*.

**Modify settings** — the nine values from the LabVIEW panel (five gains, two
setpoints, two thresholds) plus the three peak-search parameters, with `Apply gains`,
`Apply setpoints`, `Apply thresholds`, `Apply search config`, `Capture reference`,
`Save to flash` and `Restore defaults`. Thresholds are checked locally
(`1 <= low < high <= 4095|65535` for the active resolution) before anything is sent.

**Read values** — read-only mirrors of every row, refreshed from the status poll, so
the operator always sees what the board actually holds. `Pull` copies one board value
into its edit field; the wide button pulls all of them. Below that, a board-state
summary: firmware version, ADC mode, scan length, capture progress, stream flags,
whether the settings are unsaved, and link state.

**Peak time chart** — the waveform envelope (X = µs over the whole scan, Y = raw ADC
code), a vertical marker for every peak whose `peaks_valid` bit is set (blue up-scan,
red down-scan), a horizontal line per threshold, and a legend. The chart redraws on a
20 fps timer from the newest cached frame — 100 Hz scan events never drive a repaint.
Under it, the six peak times with a `Copy` button each and an `All` button that copies
all six tab-separated, the six per-peak point counts with last-peak and
points-per-peak readouts, and the laser/cavity errors, ratios and DAC outputs.

## CSV log

Ticking **Log scans to CSV** opens `stcl_<yyyyMMdd_HHmmss>.csv` and appends one row per
scan event: timestamp, elapsed ms, sequence, lock, `peaks_valid`, the six peak
positions in both ticks and µs, `r_up`/`r_dn`/`r_final`, both errors and integrals, both
DAC outputs, `cavity_pos`, the six point counts, scan length and sample period, plus
the thresholds, ADC bits, `reference_valid` and both setpoints in force at the time.

Writes are buffered and flushed once a second (or every 200 rows) so the 100 Hz
receive path never waits on the disk. The file is opened with `FileShare.Read`, so it
can be watched while it grows. A write failure stops the logger and reports itself in
the error box instead of taking the receive loop down.
