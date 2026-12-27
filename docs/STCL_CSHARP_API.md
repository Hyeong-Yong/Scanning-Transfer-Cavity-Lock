# Scanning Transfer Cavity Lock Monitor — agreed C# surface

Target: `.NET 10`, C# 13, Avalonia 12 (MVVM), `Nullable=enable`, `ImplicitUsings=enable`.
Root namespace: **`StclMonitor`**. Package versions live in `Software/Directory.Packages.props`.

Layout on disk (all under `Software/`):

```
Scanning Transfer Cavity Lock Monitor.slnx
Directory.Packages.props
StclMonitor.Desktop/   Program.cs, App.config                  executable, startup only
StclMonitor/           class library, everything else
  Protocol/            Crc16, CmdFrame, StclCommand, StclStatus, StclScan,
                       StclAdcConfig, StclDiag, WaveformFrame
  Device/              StclUdpClient, StclDevice, SimulatedBoard
  Services/            DeviceSession, ScanHistory, ScanRecorder, ActivityLog, DialogService
  ViewModels/Pages/    MainViewModel and one view model per page
  Views/               MainWindow, Pages/, Plots/
  Bootstrap/, MainApp/, Controls/, Styles/, ValueConverters/, Utility/, Assets/
tools/                 stcl_sim.py, stcl_probe.py
```

Dependencies point one way: `Views` → `ViewModels` → `Services` → `Device` → `Protocol`.
`Protocol` and `Device` know nothing about Avalonia.

## Protocol layer (`StclMonitor.Protocol`)

```csharp
public static class Crc16 { public static ushort Compute(ReadOnlySpan<byte> data); }   // BUYPASS, poly 0x8005, init 0

public enum PacketType : byte { Cmd = 0, Resp = 1, Event = 2, Log = 3, Ping = 4 }

public static class StclCommand {
    public const ushort GetStatus = 0x0001, SetLock = 0x0002, SetPiGains = 0x0003,
        SetReference = 0x0004, SetDacMode = 0x0005, SetThreshold = 0x0006,
        StreamStart = 0x0007, StreamStop = 0x0008, GetScanData = 0x0009,
        CaptureReference = 0x000A, SaveSettings = 0x000B, SetSearchConfig = 0x000C,
        RestoreDefaults = 0x000D, GetAdcConfig = 0x000E, SetAdcResolution = 0x000F,
        SetWaveformConfig = 0x0010, GetDiag = 0x0011, GetWaveform = 0x0012;
    public const ushort EventScan = 0x8001, EventReferenceDone = 0x8002, EventWaveform = 0x8003;
    public const ushort ErrOk = 0x0000, ErrMaxLength = 0x0020, ErrCrc = 0x0021,
        ErrRxTimeout = 0x0022, ErrNoCmd = 0x0023, ErrBadLength = 0x0024, ErrRejected = 0x0025;
    public static string DescribeError(ushort code);
}

public readonly struct CmdFrame {
    public PacketType Type { get; }
    public ushort Command { get; }
    public ushort Error { get; }
    public byte[] Payload { get; }
    public bool IsOk => Error == 0;
    public static byte[] Encode(PacketType type, ushort command, ushort error, ReadOnlySpan<byte> payload);
    public static bool TryDecode(ReadOnlySpan<byte> datagram, out CmdFrame frame);
}

public sealed class StclStatus {          // Size = 96
    public const int Size = 96;
    public byte AdcBits; public bool Lock; public byte DacMode;
    public bool ReferenceValid; public bool CaptureActive; public bool SettingsDirty;
    public bool LoadedFromFlash; public bool LastSaveOk;
    public ushort ThresholdHigh, ThresholdLow;
    public ushort CaptureCollected, CaptureTarget, CaptureAveraged, StreamFlags;
    public uint ScanSamples, AggregateHz;
    public ulong SamplePeriodPs;
    public uint Stride, RoiHalfWidth, FitHalfWidth;
    public float CavityKp, CavityKi, LaserKp, LaserKi, LaserKd, CavityRef, LaserRef;
    public ushort WaveformBins, WaveformIntervalScans;
    public uint ScanSeq, UptimeMs;
    public ushort FwVersion; public bool LinkUp; public bool Dhcp;
    public bool StreamScanEnabled => (StreamFlags & 1) != 0;
    public bool StreamWaveformEnabled => (StreamFlags & 2) != 0;
    public double SamplePeriodUs => SamplePeriodPs / 1_000_000.0;
    public static StclStatus? Parse(ReadOnlySpan<byte> p);      // null when p.Length < Size
}

public sealed class StclScan {            // Size = 96
    public const int Size = 96;
    public float TM1Up, TSUp, TM2Up, TM1Dn, TSDn, TM2Dn;       // sample ticks
    public float RUp, RDn, RFinal, CavityOutMv, LaserOutMv, CavityPos;
    public uint ScanSeq; public bool Lock; public byte PeaksValid;
    public float CavityError, LaserError, CavityIntegral, LaserIntegral;
    public ushort[] PeakPoints;       // length 6: up M1,S,M2 then down M2,S,M1
    public uint ScanSamples; public ulong SamplePeriodPs;
    public double SamplePeriodUs => SamplePeriodPs / 1_000_000.0;
    public float[] PeakTicks => new[]{ TM1Up, TSUp, TM2Up, TM1Dn, TSDn, TM2Dn };
    public double[] PeakTimesUs { get; }          // ticks * SamplePeriodUs
    public bool UpValid => (PeaksValid & 0x07) == 0x07;
    public bool DownValid => (PeaksValid & 0x38) == 0x38;
    public static StclScan? Parse(ReadOnlySpan<byte> p);
}

public sealed class StclAdcConfig {       // Size = 40
    public const int Size = 40;
    public byte ResolutionBits; public byte TotalAdcCycles;
    public uint ScanSamples, TimerPeriodTicks, TimerKernelHz, PairTriggerHz, AggregateHz;
    public ulong PairPeriodPs, SamplePeriodPs;
    public static StclAdcConfig? Parse(ReadOnlySpan<byte> p);
}

public sealed class StclDiag {            // Size = 48
    public const int Size = 48;
    public uint AdcOverrun, AdcPendingDrop, AdcDeadlineMiss, AdcProcessLastCycles,
                AdcProcessMaxCycles, UdpRxPackets, UdpTxPackets, UdpDropPackets,
                WaveformTxChunks, UptimeMs, ScanSeq;
    public ushort FwVersion; public bool LinkUp; public bool Dhcp;
    public static StclDiag? Parse(ReadOnlySpan<byte> p);
}

public sealed class WaveformFrame {
    public uint ScanSeq; public ushort[] Bins = Array.Empty<ushort>();
    public uint SamplesPerBin; public double SamplePeriodUs; public byte ResolutionBits;
    public double[] TimesUs { get; }        // bin centre: (i+0.5)*SamplesPerBin*SamplePeriodUs
    public double[] BinsAsDouble { get; }
}
```

## Device layer (`StclMonitor.Device`)

```csharp
public sealed class StclUdpClient : IDisposable {
    public bool IsOpen { get; }
    public string Host { get; }
    public int Port { get; }
    public long RxPackets { get; } public long TxPackets { get; } public long TimeoutCount { get; }
    public event Action<CmdFrame>? EventReceived;     // frames with Type == Event, worker thread
    public event Action<string>? Log;                 // human-readable diagnostics
    public void Open(string host, int port);          // also allows 255.255.255.255
    public void Close();
    public Task<CmdFrame> RequestAsync(ushort command, byte[]? payload = null,
                                      int timeoutMs = 300, int retries = 3,
                                      CancellationToken ct = default);
    // Serializes requests: only one datagram in flight, retries on timeout.
    // Throws TimeoutException after the final retry; InvalidOperationException when closed.
    public void Dispose();
}

public sealed class StclDevice : IDisposable {
    public StclUdpClient Client { get; }
    public bool IsConnected { get; }
    public bool IsStreaming { get; }
    public StclStatus? LastStatus { get; }
    public StclScan? LastScan { get; }
    public WaveformFrame? LastWaveform { get; }
    public long ScanEventCount { get; } public long DroppedScanCount { get; }

    public event Action<StclStatus>? StatusUpdated;
    public event Action<StclScan>? ScanReceived;
    public event Action<WaveformFrame>? WaveformReceived;
    public event Action<string, ushort>? ErrorReported;    // (message, code) — code 0 for local errors
    public event Action<bool>? ConnectionChanged;

    public Task<bool> ConnectAsync(string host, int port);
    public void Disconnect();

    public Task<bool> StartStreamAsync(bool waveform, int bins, int intervalScans);
    public Task<bool> StopStreamAsync();
    public Task<bool> RequestWaveformAsync();

    public Task<bool> SetLockAsync(bool on);
    public Task<bool> SetGainsAsync(float cavityKp, float cavityKi, float laserKp, float laserKi, float laserKd);
    public Task<bool> SetReferenceAsync(float cavityRef, float laserRef);
    public Task<bool> SetThresholdsAsync(ushort high, ushort low);
    public Task<bool> SetSearchConfigAsync(uint stride, uint roiHalf, uint fitHalf);
    public Task<bool> SetDacModeAsync(byte mode);
    public Task<bool> SetAdcResolutionAsync(byte bits);
    public Task<bool> CaptureReferenceAsync();
    public Task<bool> SaveSettingsAsync();
    public Task<bool> RestoreDefaultsAsync();
    public Task<StclStatus?> RefreshStatusAsync();
    public Task<StclAdcConfig?> ReadAdcConfigAsync();
    public Task<StclDiag?> ReadDiagAsync();

    public void StartStatusPolling(int periodMs = 250);
    public void StopStatusPolling();
    public void Dispose();
}
```

Rules the device layer must honour:

* One request in flight (a `SemaphoreSlim(1,1)` around send/await).
* Timeout 300 ms × 3 retries normally; **2000 ms × 2** for `SaveSettings`,
  `RestoreDefaults`, `SetAdcResolution` (flash erase stalls the firmware loop).
* `ErrRejected (0x0025)` is a normal answer: return `false`, raise
  `ErrorReported("… rejected: …", 0x0025)`, never throw.
* Waveform chunks are reassembled by `(ScanSeq, bin_offset)`; a frame is published
  only when every bin from 0..total_bins-1 arrived for the same `ScanSeq`;
  a chunk for a newer `ScanSeq` discards the partial older one.
* `DroppedScanCount` += `newSeq - lastSeq - 1` when a scan event gap appears.
* All events are raised on a worker thread. `DeviceSession` is the only subscriber that crosses
  to the UI thread.

## Service layer (`StclMonitor.Services`)

* `DeviceSession` owns the one `StclDevice` (and the in-app `SimulatedBoard` when it is
  selected). A UI timer copies the newest values into bindable properties and raises
  `Ticked`; 100 Hz scan events never drive a repaint. A plotted waveform is paired with
  the scan of the same `ScanSeq`, so the peak markers belong to the trace under them.
* `ScanHistory` keeps the last 6000 scans for the lock-error plot.
* `ScanRecorder` writes every scan event to CSV and stops with a message on a write error.
* `ActivityLog` is the list on the right of the window; repeated messages are counted.
* `DialogService` shows the confirmation for steps that interrupt the board.

## UI rules

Pages: **Dashboard**, **Acquisition**, **Lock**, **Board**. UI text is Korean.

* A setting box holds text and is parsed when it is sent. A value that does not parse or
  is out of range is marked red and nothing is sent.
* A box the operator has not touched follows the board; an edited one is marked amber
  until the board reports the same value.
* `Engage lock` needs `ReferenceValid && !CaptureActive`. `Release lock` is available
  whenever the board is connected and locked.
* Settings writes are blocked during capture; reference, save, restore, ADC resolution and
  DAC path are blocked while locked. ADC resolution, restore and DAC path ask first.
* Status is polled while connected, so a physical PE4 lock-switch toggle shows up. After
  5 s without a status reply the board is flagged as not answering.
