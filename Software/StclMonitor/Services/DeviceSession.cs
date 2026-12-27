using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using StclMonitor.Device;
using StclMonitor.Protocol;
using StclMonitor.Utility;

namespace StclMonitor.Services;

/// <summary>파형 한 장과 같은 스캔의 피크 결과. 결과 패킷을 잃었으면 Scan 은 null.</summary>
public sealed record PlotFrame(WaveformFrame Waveform, StclScan? Scan);

/// <summary>
/// 지금 연결된 보드 하나. 모든 페이지가 같이 쓴다.
/// 스캔은 초당 100 개라서 수신 스레드에서는 보관만 하고, 화면에 보이는 속성은
/// UI 타이머가 초당 10 번 옮긴다. 속성과 Ticked 는 UI 스레드에서만 바뀐다.
/// </summary>
public sealed partial class DeviceSession : ObservableObject, IDisposable
{
    private const int StatusPollMs = 250;

    /// <summary>플래시 쓰기는 보드를 최대 4 초(2 초 × 2 회) 멈추므로 그보다 길게 잡는다.</summary>
    private const int NoAnswerMs = 5000;

    private readonly StclDevice _device = new();
    private readonly ActivityLog _log;
    private readonly DispatcherTimer _timer;

    // 파형은 스캔 결과보다 조금 늦게 온다. 같은 seq 를 찾으려고 최근 것을 들고 있는다
    private readonly StclScan?[] _recentScans = new StclScan?[64];

    private SimulatedBoard? _simulator;
    private PlotFrame? _plotFrame;
    private long _lastAnswerTicks;
    private long _rateTicks;
    private long _rateScans;

    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isStreaming;

    /// <summary>명령 하나를 보내고 답을 기다리는 중.</summary>
    [ObservableProperty] private bool _isBusy;

    /// <summary>연결했지만 보드가 한동안 답하지 않는다. 화면의 상태는 옛날 값이다.</summary>
    [ObservableProperty] private bool _isSilent;

    [ObservableProperty] private string _description = "연결 안 됨";
    [ObservableProperty] private StclStatus? _status;
    [ObservableProperty] private StclScan? _scan;
    [ObservableProperty] private StclAdcConfig? _adcConfig;
    [ObservableProperty] private double _scanRateHz;

    public DeviceSession(ActivityLog log)
    {
        _log = log;
        _device.StatusUpdated += _ => Volatile.Write(ref _lastAnswerTicks, Environment.TickCount64);
        _device.ScanReceived += OnScan;
        _device.WaveformReceived += OnWaveform;
        _device.ErrorReported += OnDeviceError;

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, (_, _) => Tick());
        _timer.Start();
    }

    public StclDevice Device => _device;
    public ScanHistory History { get; } = new();

    /// <summary>아무 스레드에서나 읽는다. 새 파형이 오면 다른 객체가 된다.</summary>
    public PlotFrame? PlotFrame => Volatile.Read(ref _plotFrame);

    public long ScanCount => _device.ScanEventCount;
    public long DroppedScans => _device.DroppedScanCount;

    /// <summary>수신 스레드에서 불린다. 오래 붙잡으면 패킷을 잃는다.</summary>
    public event Action<StclScan, StclStatus?>? ScanReceived;

    /// <summary>초당 10 번, UI 스레드.</summary>
    public event Action? Ticked;

    /// <summary>host 가 null 이면 내장 시뮬레이터에 연결한다.</summary>
    public async Task<bool> ConnectAsync(string? host, int port)
    {
        if (IsBusy) return false;
        IsBusy = true;
        try
        {
            string name;
            if (host == null)
            {
                _simulator = new SimulatedBoard();
                host = "127.0.0.1";
                port = _simulator.Port;
                name = "시뮬레이터";
            }
            else
            {
                name = $"{host}:{port}";
            }

            ClearLiveData();
            if (!await _device.ConnectAsync(host, port))
            {
                CloseSimulator();
                _log.Add($"연결 실패: {name} 가 응답하지 않는다", ActivityKind.Error);
                return false;
            }

            _device.StartStatusPolling(StatusPollMs);
            AdcConfig = await _device.ReadAdcConfigAsync();
            Description = name;
            Sync();
            _log.Add("연결: " + name, ActivityKind.Success);

            if (_simulator == null) SaveAddress(host, port);
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DisconnectAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            // 멈추지 않으면 보드가 듣는 쪽 없는 주소로 계속 보낸다
            if (_device.IsStreaming) await _device.StopStreamAsync();
            bool locked = _device.LastStatus is { Lock: true };
            _device.Disconnect();
            CloseSimulator();
            ClearLiveData();
            Description = "연결 안 됨";
            Sync();
            _log.Add(locked ? "연결 끊음. 보드의 락은 켜진 채로 있다" : "연결 끊음", locked ? ActivityKind.Warning : ActivityKind.Info);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>장치 쪽 최신 상태를 속성으로 옮긴다. UI 스레드에서만 부른다.</summary>
    public void Sync()
    {
        IsConnected = _device.IsConnected;
        IsStreaming = _device.IsStreaming;
        Status = IsConnected ? _device.LastStatus : null;
    }

    private void Tick()
    {
        Sync();
        if (IsConnected && Volatile.Read(ref _recentScan) is { } scan) Scan = scan;

        long now = Environment.TickCount64;
        bool silent = IsConnected && now - Volatile.Read(ref _lastAnswerTicks) > NoAnswerMs;
        if (silent != IsSilent)
        {
            IsSilent = silent;
            if (silent) _log.Add("보드가 응답하지 않는다. 화면의 값은 마지막으로 받은 값이다", ActivityKind.Error);
            else if (IsConnected) _log.Add("보드가 다시 응답한다", ActivityKind.Success);
        }

        if (now - _rateTicks >= 1000)
        {
            long scans = _device.ScanEventCount;
            ScanRateHz = (scans - _rateScans) * 1000.0 / (now - _rateTicks);
            _rateScans = scans;
            _rateTicks = now;
        }

        OnPropertyChanged(nameof(ScanCount));
        Ticked?.Invoke();
    }

    private StclScan? _recentScan;

    private void OnScan(StclScan scan)
    {
        Volatile.Write(ref _recentScan, scan);
        _recentScans[scan.ScanSeq % (uint)_recentScans.Length] = scan;
        History.Add(scan);
        ScanReceived?.Invoke(scan, _device.LastStatus);
    }

    private void OnWaveform(WaveformFrame waveform)
    {
        // 스캔과 파형은 같은 수신 스레드에서 오므로 잠글 필요가 없다
        var scan = _recentScans[waveform.ScanSeq % (uint)_recentScans.Length];
        Volatile.Write(ref _plotFrame, new PlotFrame(waveform, scan?.ScanSeq == waveform.ScanSeq ? scan : null));
    }

    private void OnDeviceError(string message, ushort code)
    {
        if (code != 0) message += $" (0x{code:X4})";
        Dispatcher.UIThread.Post(() => _log.Add(message, ActivityKind.Warning));
    }

    private void ClearLiveData()
    {
        Volatile.Write(ref _recentScan, null);
        Volatile.Write(ref _plotFrame, null);
        Volatile.Write(ref _lastAnswerTicks, Environment.TickCount64);
        Array.Clear(_recentScans);
        History.Clear();
        Scan = null;
        AdcConfig = null;
    }

    private void CloseSimulator()
    {
        _simulator?.Dispose();
        _simulator = null;
    }

    private void SaveAddress(string host, int port)
    {
        var values = new Dictionary<string, string>
        {
            ["DeviceIp"] = host,
            ["DevicePort"] = port.ToString(CultureInfo.InvariantCulture),
        };
        if (!AppSettings.TrySave(values, out var error))
            _log.Add("주소를 설정 파일에 저장하지 못했다: " + error, ActivityKind.Warning);
    }

    public void Dispose()
    {
        _timer.Stop();
        // 답하지 않는 보드 때문에 창이 안 닫히면 안 된다
        if (_device.IsStreaming) _device.StopStreamAsync().Wait(700);
        _device.Dispose();
        CloseSimulator();
    }
}
