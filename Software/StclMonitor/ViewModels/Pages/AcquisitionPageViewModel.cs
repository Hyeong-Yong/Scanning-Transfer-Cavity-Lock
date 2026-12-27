using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StclMonitor.MainApp;
using StclMonitor.Protocol;
using StclMonitor.Services;
using StclMonitor.Utility;
using static StclMonitor.ViewModels.SettingField;

namespace StclMonitor.ViewModels.Pages;

/// <summary>피크 표의 한 줄.</summary>
public sealed partial class PeakRow(string name) : ObservableObject
{
    public string Name { get; } = name;
    [ObservableProperty] private string _time = "-";
    [ObservableProperty] private string _points = "-";

    [RelayCommand]
    private Task Copy() => ClipboardHelper.SetTextAsync(Time);
}

/// <summary>스트리밍, ADC 분해능, CSV 기록, 피크 표.</summary>
public sealed partial class AcquisitionPageViewModel : DevicePageViewModel
{
    public static IReadOnlyList<string> PeakNames { get; } = ["M1↑", "S↑", "M2↑", "M1↓", "S↓", "M2↓"];

    private readonly DialogService _dialog;

    public ScanRecorder Recorder { get; }
    public IReadOnlyList<PeakRow> Peaks { get; } = [.. PeakNames.Select(n => new PeakRow(n))];

    public SettingField WaveformBins { get; } = new("파형 구간 수", s => Format(s.WaveformBins),
        Format((uint)AppSettings.GetInt("WaveformBins", 1024, 64, 1024)));

    public SettingField WaveformInterval { get; } = new("몇 스캔마다", s => Format(s.WaveformIntervalScans),
        Format((uint)AppSettings.GetInt("WaveformIntervalScans", 10, 1, 1000)));

    [ObservableProperty] private bool _sendWaveform = true;

    /// <summary>0 = 12 bit, 1 = 16 bit.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyAdcCommand))]
    private int _adcBitsIndex = 1;

    [ObservableProperty] private string _adcInfoText = "-";
    [ObservableProperty] private string _frameText = "";
    [ObservableProperty] private string _scanCountText = "받은 스캔 0";
    [ObservableProperty] private string _droppedText = "빠진 스캔 0";
    [ObservableProperty] private string _lastPeakText = "마지막 피크 -";
    [ObservableProperty] private string _averagePointsText = "피크당 점 -";

    public AcquisitionPageViewModel(DeviceSession session, ActivityLog log, ScanRecorder recorder, DialogService dialog)
        : base(ApplicationPageNames.Acquisition, "스캔 수집", "스캔 파형과 피크 위치, 스트리밍 설정", session, log)
    {
        Recorder = recorder;
        _dialog = dialog;
        session.Ticked += OnTick;
        Track(StartCommand, StopCommand, ApplyStreamCommand, RequestWaveformCommand, ApplyAdcCommand);
    }

    protected override void OnSessionChanged(string? property)
    {
        switch (property)
        {
            case nameof(DeviceSession.Status):
                WaveformBins.ShowBoard(Session.Status);
                WaveformInterval.ShowBoard(Session.Status);
                break;
            case nameof(DeviceSession.Scan):
                ShowScan(Session.Scan);
                break;
            case nameof(DeviceSession.AdcConfig):
                ShowAdc(Session.AdcConfig);
                break;
        }
    }

    private void ShowAdc(StclAdcConfig? c)
    {
        if (c == null)
        {
            AdcInfoText = "-";
            return;
        }
        AdcBitsIndex = c.ResolutionBits == 12 ? 0 : 1;
        double period = c.SamplePeriodPs / 1e6;
        AdcInfoText = $"{c.ResolutionBits} bit, 스캔당 {c.ScanSamples:N0} 샘플, 샘플 간격 {period:0.###} µs, " +
                      $"합계 {c.AggregateHz / 1e6:0.###} MS/s, 스캔 {c.ScanSamples * period / 1000:0.00} ms";
    }

    private void ShowScan(StclScan? s)
    {
        if (s == null)
        {
            foreach (var row in Peaks) row.Time = row.Points = "-";
            LastPeakText = "마지막 피크 -";
            AveragePointsText = "피크당 점 -";
            return;
        }

        var times = s.PeakTimesUs;
        double last = double.NegativeInfinity;
        int found = 0, points = 0;
        for (int i = 0; i < Peaks.Count; i++)
        {
            bool valid = (s.PeaksValid >> i & 1) != 0;
            Peaks[i].Time = valid ? times[i].ToString("0.000", CultureInfo.InvariantCulture) : "-";
            Peaks[i].Points = valid ? s.PeakPoints[i].ToString(CultureInfo.InvariantCulture) : "-";
            if (!valid) continue;
            last = Math.Max(last, times[i]);
            points += s.PeakPoints[i];
            found++;
        }
        LastPeakText = found == 0 ? "마지막 피크 -" : $"마지막 피크 {last:0.0} µs";
        AveragePointsText = found == 0 ? "피크당 점 -" : $"피크당 점 {(double)points / found:0.0}";
    }

    private void OnTick()
    {
        ScanCountText = $"받은 스캔 {Session.ScanCount}";
        DroppedText = $"빠진 스캔 {Session.DroppedScans}";
        FrameText = Session.PlotFrame?.Waveform is { } w
            ? $"스캔 {w.ScanSeq}, {w.Bins.Length} 구간 (구간마다 최댓값), {w.ResolutionBits} bit"
            : "파형 없음";
    }

    private bool CanStart() => IsFree && !Session.IsStreaming;
    private bool CanStop() => IsFree && Session.IsStreaming;
    private bool CanSend() => IsFree;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private Task Start() => SendStreamAsync("스트리밍 시작");

    /// <summary>STREAM_START 는 스트리밍 중에도 받으며 새 설정으로 바꾼다.</summary>
    [RelayCommand(CanExecute = nameof(CanStop))]
    private Task ApplyStream() => SendStreamAsync("스트리밍 설정 적용");

    private async Task SendStreamAsync(string what)
    {
        uint bins = 0, interval = 0;
        bool ok = await RunAsync(what, d =>
        {
            bins = WaveformBins.ReadUInt(64, 1024);
            interval = WaveformInterval.ReadUInt(1, 1000);
            return d.StartStreamAsync(SendWaveform, (int)bins, (int)interval);
        }, what, "보드 연결을 확인한다");
        if (!ok) return;

        var save = new Dictionary<string, string>
        {
            ["WaveformBins"] = Format(bins),
            ["WaveformIntervalScans"] = Format(interval),
        };
        if (!AppSettings.TrySave(save, out var error))
            Log("파형 설정을 설정 파일에 저장하지 못했다: " + error, ActivityKind.Warning);
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private Task Stop() => RunAsync("스트리밍 멈춤", d => d.StopStreamAsync(),
        "스트리밍 멈춤 (락은 그대로)", "보드 연결을 확인한다");

    [RelayCommand(CanExecute = nameof(CanSend))]
    private Task RequestWaveform() => RunAsync("파형 한 장 받기", d => d.RequestWaveformAsync(),
        "파형 한 장을 요청했다", "보드 연결을 확인한다");

    private byte ChosenBits => AdcBitsIndex == 0 ? (byte)12 : (byte)16;
    private bool CanApplyAdc() => CanWriteUnlocked() && Session.Status!.AdcBits != ChosenBits;

    [RelayCommand(CanExecute = nameof(CanApplyAdc))]
    private async Task ApplyAdc()
    {
        byte bits = ChosenBits;
        if (!await _dialog.ConfirmAsync("ADC 분해능 바꾸기",
                $"{bits} bit 로 바꾸면 보드가 플래시를 다시 쓰고 지금 기준은 쓸 수 없게 된다. " +
                "바꾼 뒤에 기준을 다시 잡아야 락을 켤 수 있다.", $"{bits} bit 로 바꾸기"))
            return;
        await RunAsync("ADC 분해능 바꾸기", d => d.SetAdcResolutionAsync(bits),
            $"ADC {bits} bit. 기준을 다시 잡아야 한다", "락을 끄고 다시 한다");
        Session.AdcConfig = await Session.Device.ReadAdcConfigAsync();
    }

    [RelayCommand]
    private void ToggleRecording() => Recorder.Toggle();

    /// <summary>여섯 값을 탭으로 이어서 복사한다. 스프레드시트에 붙이면 한 줄이 된다.</summary>
    [RelayCommand]
    private Task CopyAllPeaks() => ClipboardHelper.SetTextAsync(string.Join('\t', Peaks.Select(p => p.Time)));
}
