using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StclMonitor.MainApp;
using StclMonitor.Protocol;
using StclMonitor.Services;

namespace StclMonitor.ViewModels.Pages;

public sealed partial class InfoRow(string label) : ObservableObject
{
    public string Label { get; } = label;
    [ObservableProperty] private string _value = "-";
}

/// <summary>보드 정보, 플래시 저장, DAC 출력 경로, 진단 카운터.</summary>
public sealed partial class BoardPageViewModel : DevicePageViewModel
{
    private readonly DialogService _dialog;
    private readonly LockPageViewModel _lockPage;
    private int _ticks;
    private bool _readingDiag;

    public IReadOnlyList<InfoRow> Info { get; } = Rows("펌웨어", "가동 시간", "네트워크", "ADC", "스캔 번호", "스트리밍");
    public IReadOnlyList<InfoRow> Storage { get; } = Rows("설정", "부팅할 때", "마지막 저장");
    public IReadOnlyList<InfoRow> BoardDiag { get; } = Rows("ADC 오버런", "처리 못 한 버퍼", "처리 시간 초과",
        "처리 사이클 (최근 / 최대)", "UDP 받음 / 보냄", "UDP 버림", "파형 조각");
    public IReadOnlyList<InfoRow> PcDiag { get; } = Rows("UDP 받음 / 보냄", "응답 시간 초과", "받은 스캔", "빠진 스캔");

    [ObservableProperty] private string _dacModeText = "-";
    [ObservableProperty] private string _dacSwitchText = "DAC 바꾸기";

    /// <summary>진단은 이 페이지가 보일 때만 읽는다.</summary>
    public bool IsVisible { get; set; }

    public BoardPageViewModel(DeviceSession session, ActivityLog log, DialogService dialog, LockPageViewModel lockPage)
        : base(ApplicationPageNames.Board, "보드", "플래시 저장, DAC 출력 경로, 진단", session, log)
    {
        _dialog = dialog;
        _lockPage = lockPage;
        session.Ticked += OnTick;
        Track(SaveCommand, RestoreCommand, SwitchDacCommand);
    }

    private static InfoRow[] Rows(params string[] labels) => [.. labels.Select(l => new InfoRow(l))];

    private static void Fill(IReadOnlyList<InfoRow> rows, params string[] values)
    {
        for (int i = 0; i < rows.Count; i++) rows[i].Value = values.Length == 0 ? "-" : values[i];
    }

    protected override void OnSessionChanged(string? property)
    {
        if (property != nameof(DeviceSession.Status)) return;
        if (Session.Status is not { } s)
        {
            Fill(Info);
            Fill(Storage);
            Fill(BoardDiag);
            DacModeText = "-";
            return;
        }

        Fill(Info,
            $"{s.FwVersion >> 8}.{s.FwVersion & 0xFF}",
            TimeSpan.FromSeconds(s.UptimeMs / 1000).ToString(@"d\.hh\:mm\:ss"),
            $"{(s.LinkUp ? "링크 켜짐" : "링크 꺼짐")} · {(s.Dhcp ? "DHCP" : "고정 주소")}",
            $"{s.AdcBits} bit, {s.ScanSamples:N0} 샘플 × {s.SamplePeriodUs:0.###} µs",
            $"{s.ScanSeq}",
            $"스캔 {(s.StreamScanEnabled ? "켜짐" : "꺼짐")} · 파형 {(s.StreamWaveformEnabled ? $"{s.WaveformBins} 구간, {s.WaveformIntervalScans} 스캔마다" : "꺼짐")}");
        Fill(Storage,
            s.SettingsDirty ? "저장 안 됨" : "저장됨",
            s.LoadedFromFlash ? "플래시에서 읽음" : "기본값으로 시작",
            s.LastSaveOk ? "성공" : "실패");
        DacModeText = s.DacMode == 0 ? "내부 DAC (0 ~ 3.3 V)" : "외부 DAC8562 (±10 V)";
        DacSwitchText = s.DacMode == 0 ? "DAC8562 로 바꾸기" : "내부 DAC 로 바꾸기";
    }

    private async void OnTick()
    {
        if (!IsVisible) return;
        var client = Session.Device.Client;
        Fill(PcDiag, $"{client.RxPackets:N0} / {client.TxPackets:N0}", $"{client.TimeoutCount:N0}",
            $"{Session.ScanCount:N0}", $"{Session.DroppedScans:N0}");

        if (++_ticks % 10 != 0 || _readingDiag || !IsFree || Session.IsSilent) return;
        _readingDiag = true;
        try
        {
            // ReadDiagAsync 는 실패를 예외가 아니라 null 로 알린다
            if (await Session.Device.ReadDiagAsync() is { } d && Session.IsConnected)
                Fill(BoardDiag, $"{d.AdcOverrun:N0}", $"{d.AdcPendingDrop:N0}", $"{d.AdcDeadlineMiss:N0}",
                    $"{d.AdcProcessLastCycles:N0} / {d.AdcProcessMaxCycles:N0}",
                    $"{d.UdpRxPackets:N0} / {d.UdpTxPackets:N0}", $"{d.UdpDropPackets:N0}", $"{d.WaveformTxChunks:N0}");
        }
        finally
        {
            _readingDiag = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanWriteUnlocked))]
    private Task Save() => RunAsync("플래시 저장", d => d.SaveSettingsAsync(),
        "설정을 플래시에 저장했다", "락을 끄고 기준 잡기가 끝난 뒤에 다시 한다");

    [RelayCommand(CanExecute = nameof(CanWriteUnlocked))]
    private async Task Restore()
    {
        if (!await _dialog.ConfirmAsync("기본값으로 되돌리기",
                "보드의 이득, 기준, 문턱, 피크 찾기 값을 모두 펌웨어 기본값으로 덮어쓴다. 지금 값은 되찾을 수 없다.",
                "기본값으로 덮어쓰기"))
            return;
        if (await RunAsync("기본값 되돌리기", d => d.RestoreDefaultsAsync(),
                "기본값으로 되돌렸다", "락을 끄고 기준 잡기가 끝난 뒤에 다시 한다"))
            _lockPage.PullAll();
    }

    [RelayCommand(CanExecute = nameof(CanWriteUnlocked))]
    private async Task SwitchDac()
    {
        byte mode = Session.Status!.DacMode == 0 ? (byte)1 : (byte)0;
        string name = mode == 0 ? "내부 DAC (0 ~ 3.3 V)" : "외부 DAC8562 (±10 V)";
        if (!await _dialog.ConfirmAsync("DAC 출력 바꾸기",
                $"공진기와 레이저 출력이 {name} 로 나간다. 그쪽에 액추에이터가 맞게 연결되어 있는지 먼저 확인한다. " +
                "바꾸는 순간 두 출력은 0 V 가 된다.", "바꾸기"))
            return;
        await RunAsync("DAC 바꾸기", d => d.SetDacModeAsync(mode), "DAC 출력: " + name, "락을 끄고 다시 한다");
    }
}
