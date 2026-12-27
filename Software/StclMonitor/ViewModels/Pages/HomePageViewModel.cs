using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using StclMonitor.MainApp;
using StclMonitor.Protocol;
using StclMonitor.Services;

namespace StclMonitor.ViewModels.Pages;

/// <summary>대시보드: 상태 카드, 빠른 실행, 파형. 명령은 다른 페이지의 것을 그대로 쓴다.</summary>
public sealed partial class HomePageViewModel : PageViewModel
{
    private readonly DeviceSession _session;

    public AcquisitionPageViewModel Acquisition { get; }
    public LockPageViewModel Lock { get; }
    public DeviceSession Session => _session;

    [ObservableProperty] private string _lockSubtitle = "연결 안 됨";
    [ObservableProperty] private double _ratioFraction;
    [ObservableProperty] private string _ratioText = "-";

    [ObservableProperty] private string _scanValue = "-";
    [ObservableProperty] private string _scanSubtitle = "연결 안 됨";
    [ObservableProperty] private string _scanGaugeText = "-";
    [ObservableProperty] private double _scanFraction;

    [ObservableProperty] private string _cavityValue = "-";
    [ObservableProperty] private string _laserValue = "-";
    [ObservableProperty] private string _outputSubtitle = "연결 안 됨";
    [ObservableProperty] private double _cavityFraction;
    [ObservableProperty] private double _laserFraction;

    public HomePageViewModel(DeviceSession session, AcquisitionPageViewModel acquisition, LockPageViewModel lockPage)
        : base(ApplicationPageNames.Home, "대시보드", "스캔, 락, 출력 상태를 한눈에")
    {
        _session = session;
        Acquisition = acquisition;
        Lock = lockPage;
        session.PropertyChanged += OnSessionChanged;
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(DeviceSession.Scan):
                ShowScan(_session.Scan);
                break;
            case nameof(DeviceSession.Status):
            case nameof(DeviceSession.IsStreaming):
            case nameof(DeviceSession.ScanRateHz):
                ShowStatus(_session.Status);
                break;
        }
    }

    private void ShowStatus(StclStatus? s)
    {
        if (s == null)
        {
            LockSubtitle = ScanSubtitle = OutputSubtitle = "연결 안 됨";
            ScanValue = ScanGaugeText = "-";
            ScanFraction = 0;
            return;
        }

        LockSubtitle = s.Lock ? "PI 제어 중"
            : s.CaptureActive ? $"기준 잡는 중 {s.CaptureCollected} / {s.CaptureTarget}"
            : s.ReferenceValid ? "기준 있음 · 락 꺼짐" : "기준 없음";

        double target = s.ScanSamples > 0 && s.SamplePeriodPs > 0 ? 1e6 / (s.ScanSamples * s.SamplePeriodUs) : 100;
        ScanValue = $"{_session.ScanRateHz:0.0} / {target:0} 회/s";
        ScanGaugeText = $"{_session.ScanRateHz:0}";
        ScanFraction = _session.ScanRateHz / target;
        long dropped = _session.DroppedScans;
        ScanSubtitle = !_session.IsStreaming ? "스트리밍 꺼짐"
            : dropped > 0 ? $"빠짐 {dropped}" : "빠짐 없음";

        // 스캔 결과로만 오는 값이라 스트리밍이 꺼지면 더는 새 값이 아니다
        OutputSubtitle = !_session.IsStreaming ? "스트리밍 꺼짐 · 마지막 값"
            : s.DacMode == 0 ? "내부 DAC (0 ~ 3.3 V)" : "DAC8562 (±10 V)";
    }

    private void ShowScan(StclScan? s)
    {
        RatioText = s == null ? "-" : $"{s.RFinal:0.000}";
        RatioFraction = s?.RFinal ?? 0;
        CavityValue = s == null ? "-" : Volts(s.CavityOutMv);
        LaserValue = s == null ? "-" : Volts(s.LaserOutMv);
        CavityFraction = Fraction(s?.CavityOutMv);
        LaserFraction = Fraction(s?.LaserOutMv);
    }

    // 0 을 더하면 "-0.000" 이 "0.000" 이 된다
    private static string Volts(float mv) => $"{Math.Round(mv / 1000.0, 3) + 0.0:0.000} V";

    /// <summary>펌웨어 STCL_OUTPUT_LIMIT_MV (10 V) 에 대한 비.</summary>
    private static double Fraction(float? mv) => Math.Abs(mv ?? 0) / 10000.0;
}
