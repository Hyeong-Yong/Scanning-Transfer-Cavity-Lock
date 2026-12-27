using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StclMonitor.MainApp;
using StclMonitor.Protocol;
using StclMonitor.Services;
using static StclMonitor.ViewModels.SettingField;

namespace StclMonitor.ViewModels.Pages;

/// <summary>기준 잡기, 락, PI(D) 이득, 기준값, 문턱, 피크 찾기.</summary>
public sealed partial class LockPageViewModel : DevicePageViewModel
{
    private const string BusyHint = "기준을 잡는 중이면 끝난 뒤에 다시 보낸다";

    public SettingField CavityKp { get; } = new("공진기 Kp", s => Format(s.CavityKp));
    public SettingField CavityKi { get; } = new("공진기 Ki", s => Format(s.CavityKi));
    public SettingField LaserKp { get; } = new("레이저 Kp", s => Format(s.LaserKp));
    public SettingField LaserKi { get; } = new("레이저 Ki", s => Format(s.LaserKi));
    public SettingField LaserKd { get; } = new("레이저 Kd", s => Format(s.LaserKd));
    public SettingField CavityRef { get; } = new("공진기 (샘플 틱)", s => Format(s.CavityRef));
    public SettingField LaserRef { get; } = new("레이저 R (0 ~ 1)", s => Format(s.LaserRef));
    public SettingField ThresholdHigh { get; } = new("문턱 high", s => Format(s.ThresholdHigh));
    public SettingField ThresholdLow { get; } = new("문턱 low", s => Format(s.ThresholdLow));
    public SettingField Stride { get; } = new("stride", s => Format(s.Stride));
    public SettingField RoiHalf { get; } = new("ROI 반폭", s => Format(s.RoiHalfWidth));
    public SettingField FitHalf { get; } = new("fit 반폭", s => Format(s.FitHalfWidth));

    public IReadOnlyList<SettingField> Gains { get; }
    public IReadOnlyList<SettingField> References { get; }
    public IReadOnlyList<SettingField> Thresholds { get; }
    public IReadOnlyList<SettingField> Search { get; }
    private readonly SettingField[] _all;

    [ObservableProperty] private bool _locked;
    [ObservableProperty] private bool _referenceValid;
    [ObservableProperty] private bool _capturing;
    [ObservableProperty] private string _referenceText = "연결 안 됨";

    [ObservableProperty] private string _scanSeqText = "";
    [ObservableProperty] private string _cavityPosText = "-";
    [ObservableProperty] private string _cavityErrorText = "-";
    [ObservableProperty] private string _cavityOutText = "-";
    [ObservableProperty] private string _ratioText = "-";
    [ObservableProperty] private string _laserErrorText = "-";
    [ObservableProperty] private string _laserOutText = "-";
    [ObservableProperty] private string _ratioDetailText = "";

    public LockPageViewModel(DeviceSession session, ActivityLog log)
        : base(ApplicationPageNames.Lock, "락 제어", "피크 찾기와 PI 제어 (보드에서 실행)", session, log)
    {
        Gains = [CavityKp, CavityKi, LaserKp, LaserKi, LaserKd];
        References = [CavityRef, LaserRef];
        Thresholds = [ThresholdHigh, ThresholdLow];
        Search = [Stride, RoiHalf, FitHalf];
        _all = [.. Gains, .. References, .. Thresholds, .. Search];
        Track(CaptureReferenceCommand, EngageCommand, ReleaseCommand, ApplyGainsCommand, ApplyReferenceCommand,
            ApplyThresholdsCommand, ApplySearchCommand, PullAllCommand);
    }

    protected override void OnSessionChanged(string? property)
    {
        if (property == nameof(DeviceSession.Status)) ShowStatus(Session.Status);
        if (property == nameof(DeviceSession.Scan)) ShowScan(Session.Scan);
    }

    private void ShowStatus(StclStatus? s)
    {
        foreach (var f in _all) f.ShowBoard(s);
        Locked = s is { Lock: true };
        ReferenceValid = s is { ReferenceValid: true };
        Capturing = s is { CaptureActive: true };
        ReferenceText = s switch
        {
            null => "연결 안 됨",
            { CaptureActive: true } => $"기준 잡는 중 {s.CaptureCollected} / {s.CaptureTarget} 스캔",
            { ReferenceValid: true } => $"기준 있음 · 공진기 {s.CavityRef:0.00} 틱, R {s.LaserRef:0.0000}",
            _ => "기준 없음 · 먼저 기준을 잡는다",
        };
    }

    private void ShowScan(StclScan? s)
    {
        if (s == null)
        {
            ScanSeqText = RatioDetailText = "";
            CavityPosText = CavityErrorText = CavityOutText = RatioText = LaserErrorText = LaserOutText = "-";
            return;
        }
        ScanSeqText = $"스캔 {s.ScanSeq}";
        CavityPosText = $"{s.CavityPos:0.00} 틱";
        CavityOutText = $"{s.CavityOutMv:0.000} mV";
        RatioText = $"{s.RFinal:0.00000}";
        LaserOutText = $"{s.LaserOutMv:0.000} mV";
        // 락이 꺼져 있으면 보드는 오차를 계산하지 않고 0 을 보낸다
        CavityErrorText = s.Lock ? $"{s.CavityError:0.00} 틱" : "-";
        LaserErrorText = s.Lock ? $"{s.LaserError:0.00000}" : "-";
        RatioDetailText = $"R 올림 {s.RUp:0.00000} · 내림 {s.RDn:0.00000}   적분 공진기 {s.CavityIntegral:0.0} · 레이저 {s.LaserIntegral:0.0000}";
    }

    private bool CanEngage() => CanWriteUnlocked() && Session.Status is { ReferenceValid: true };

    /// <summary>락 끄기는 기준을 잡는 중이든 아니든 언제나 할 수 있어야 한다.</summary>
    private bool CanRelease() => IsFree && IsLocked;

    [RelayCommand(CanExecute = nameof(CanWriteUnlocked))]
    private Task CaptureReference() => RunAsync("기준 잡기", d => d.CaptureReferenceAsync(),
        "기준 잡기 시작", "락을 끄고 다시 한다");

    [RelayCommand(CanExecute = nameof(CanEngage))]
    private Task Engage() => RunAsync("락 켜기", d => d.SetLockAsync(true),
        "락 켬", "기준이 있어야 하고 기준을 잡는 중이 아니어야 한다");

    [RelayCommand(CanExecute = nameof(CanRelease))]
    private Task Release() => RunAsync("락 끄기", d => d.SetLockAsync(false),
        "락 끔", "락이 아직 켜져 있을 수 있다. 보드의 락 스위치를 확인한다");

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private Task ApplyGains() => RunAsync("이득 보내기", d => d.SetGainsAsync(
            CavityKp.ReadFloat(), CavityKi.ReadFloat(), LaserKp.ReadFloat(), LaserKi.ReadFloat(), LaserKd.ReadFloat()),
        "이득을 보냈다", BusyHint);

    [RelayCommand(CanExecute = nameof(CanWriteUnlocked))]
    private Task ApplyReference() => RunAsync("기준값 보내기", d =>
        {
            float half = Session.Status!.ScanSamples / 2;
            float cavity = CavityRef.ReadFloat(0, half);
            return d.SetReferenceAsync(cavity, LaserRef.ReadFloat(0, 1));
        },
        "기준값을 보냈다", "락을 끄고 다시 보낸다");

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private Task ApplyThresholds() => RunAsync("문턱 보내기", d =>
        {
            uint max = Session.Status!.AdcBits == 12 ? 4095u : 65535u;
            uint high = ThresholdHigh.ReadUInt(2, max);
            uint low = ThresholdLow.ReadUInt(1, max);
            if (low >= high) throw ThresholdLow.Invalid($"문턱 high({high})보다 작은 값");
            return d.SetThresholdsAsync((ushort)high, (ushort)low);
        },
        "문턱을 보냈다", BusyHint);

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private Task ApplySearch() => RunAsync("찾기 설정 보내기", d =>
        {
            // 펌웨어 stclPeakSearchConfigIsValidForCount 와 같은 범위
            uint half = Session.Status!.ScanSamples / 2;
            uint stride = Stride.ReadUInt(1, half);
            uint fit = FitHalf.ReadUInt(1, 32);
            return d.SetSearchConfigAsync(stride, RoiHalf.ReadUInt(fit + 1, half / 6), fit);
        },
        "찾기 설정을 보냈다", BusyHint);

    private bool HasStatus() => Session.Status != null;

    /// <summary>보드가 지금 쓰는 값을 모든 편집 칸으로 가져온다.</summary>
    [RelayCommand(CanExecute = nameof(HasStatus))]
    public void PullAll()
    {
        foreach (var f in _all) f.PullCommand.Execute(null);
    }

    [RelayCommand]
    private void ClearHistory() => Session.History.Clear();
}
