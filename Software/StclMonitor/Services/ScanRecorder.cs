using CommunityToolkit.Mvvm.ComponentModel;
using StclMonitor.Protocol;
using StclMonitor.Utility;

namespace StclMonitor.Services;

/// <summary>스캔마다 CSV 한 줄. 쓰기는 수신 스레드에서, 켜고 끄기는 UI 스레드에서 한다.</summary>
public sealed partial class ScanRecorder : ObservableObject, IDisposable
{
    private readonly ActivityLog _log;
    private readonly DeviceSession _session;
    private volatile CsvLogger? _csv;

    [ObservableProperty] private bool _isRecording;
    [ObservableProperty] private string _filePath = "";
    [ObservableProperty] private long _rowCount;

    public ScanRecorder(DeviceSession session, ActivityLog log)
    {
        _session = session;
        _log = log;
        session.ScanReceived += OnScan;
        session.Ticked += OnTick;
    }

    public void Toggle()
    {
        if (IsRecording) Stop();
        else Start();
    }

    private void Start()
    {
        try
        {
            var csv = new CsvLogger(AppSettings.Get("CsvDirectory", ""));
            _csv = csv;
            FilePath = csv.FilePath;
            RowCount = 0;
            IsRecording = true;
            _log.Add("CSV 기록 시작: " + FilePath, ActivityKind.Success);
        }
        catch (Exception ex)
        {
            _log.Add("CSV 파일을 열 수 없다: " + ex.Message, ActivityKind.Error);
        }
    }

    private void Stop()
    {
        var csv = _csv;
        _csv = null;
        IsRecording = false;
        if (csv == null) return;
        csv.Dispose();
        RowCount = csv.RowCount;
        _log.Add($"CSV 기록 끝, {RowCount}줄: {FilePath}");
    }

    private void OnScan(StclScan scan, StclStatus? status) => _csv?.Append(scan, status);

    private void OnTick()
    {
        if (_csv is not { } csv) return;
        RowCount = csv.RowCount;
        if (csv.LastError is not { } error) return;
        // 디스크가 꽉 차는 등으로 쓰기가 멈췄다. 기록 중이라고 계속 보여 주면 안 된다
        _log.Add("CSV 쓰기 실패, 기록을 멈춘다: " + error, ActivityKind.Error);
        Stop();
    }

    public void Dispose()
    {
        _session.ScanReceived -= OnScan;
        _csv?.Dispose();
        _csv = null;
    }
}
