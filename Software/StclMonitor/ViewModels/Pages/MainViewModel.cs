using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StclMonitor.MainApp;
using StclMonitor.Services;
using StclMonitor.Utility;

namespace StclMonitor.ViewModels.Pages;

/// <summary>창 전체: 왼쪽 아이콘 메뉴(페이지 이동), 장치 패널(연결), 오른쪽 활동 패널.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly PageFactory _pages;
    private readonly BoardPageViewModel _board;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HomePageIsActive), nameof(AcquisitionPageIsActive),
        nameof(LockPageIsActive), nameof(BoardPageIsActive))]
    private PageViewModel _currentPage;

    /// <summary>장치 패널에서 고른 연결 대상. false 면 실제 보드.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BoardSelected))]
    private bool _simulatorSelected;

    [ObservableProperty] private string _host = AppSettings.Get("DeviceIp", "192.168.50.200");
    [ObservableProperty] private string _port = AppSettings.GetInt("DevicePort", 5100, 1, 65535).ToString();

    public bool HomePageIsActive => CurrentPage.PageName == ApplicationPageNames.Home;
    public bool AcquisitionPageIsActive => CurrentPage.PageName == ApplicationPageNames.Acquisition;
    public bool LockPageIsActive => CurrentPage.PageName == ApplicationPageNames.Lock;
    public bool BoardPageIsActive => CurrentPage.PageName == ApplicationPageNames.Board;

    public bool BoardSelected => !SimulatorSelected;
    public string ConnectButtonText => Session.IsConnected ? "연결 끊기" : Session.IsBusy ? "연결 중" : "연결";
    public bool CanEditTarget => !Session.IsConnected && !Session.IsBusy;
    public bool HasUnsavedSettings => Session.Status is { SettingsDirty: true };

    public DeviceSession Session { get; }
    public ActivityLog ActivityLog { get; }
    public DialogService Dialog { get; }
    public ScanRecorder Recorder { get; }
    public LockPageViewModel Lock { get; }

    public MainViewModel(PageFactory pages, DeviceSession session, ActivityLog activityLog, DialogService dialog,
        ScanRecorder recorder, LockPageViewModel lockPage, BoardPageViewModel board)
    {
        _pages = pages;
        _board = board;
        Session = session;
        ActivityLog = activityLog;
        Dialog = dialog;
        Recorder = recorder;
        Lock = lockPage;
        session.PropertyChanged += OnSessionChanged;
        _currentPage = pages.GetPageViewModel<HomePageViewModel>();
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(DeviceSession.IsConnected):
            case nameof(DeviceSession.IsBusy):
                OnPropertyChanged(nameof(ConnectButtonText));
                OnPropertyChanged(nameof(CanEditTarget));
                ToggleConnectCommand.NotifyCanExecuteChanged();
                break;
            case nameof(DeviceSession.Status):
                OnPropertyChanged(nameof(HasUnsavedSettings));
                break;
        }
    }

    partial void OnCurrentPageChanged(PageViewModel value) => _board.IsVisible = value == _board;

    [RelayCommand] private void GoToHome() => CurrentPage = _pages.GetPageViewModel<HomePageViewModel>();
    [RelayCommand] private void GoToAcquisition() => CurrentPage = _pages.GetPageViewModel<AcquisitionPageViewModel>();
    [RelayCommand] private void GoToLock() => CurrentPage = _pages.GetPageViewModel<LockPageViewModel>();
    [RelayCommand] private void GoToBoard() => CurrentPage = _pages.GetPageViewModel<BoardPageViewModel>();

    [RelayCommand] private void SelectSimulator() => SimulatorSelected = true;
    [RelayCommand] private void SelectBoard() => SimulatorSelected = false;

    private bool CanToggleConnect() => !Session.IsBusy;

    [RelayCommand(CanExecute = nameof(CanToggleConnect))]
    private async Task ToggleConnect()
    {
        try
        {
            if (Session.IsConnected)
            {
                await Session.DisconnectAsync();
                return;
            }

            string host = Host.Trim();
            int port = 0;
            if (BoardSelected && (host.Length == 0 || !int.TryParse(Port.Trim(), out port) || port is < 1 or > 65535))
            {
                ActivityLog.Add("보드의 IP 주소와 포트(1 ~ 65535)를 확인한다", ActivityKind.Error);
                return;
            }

            // 연결하면 편집 칸을 보드가 지금 쓰는 값으로 채운다
            if (await Session.ConnectAsync(SimulatorSelected ? null : host, port)) Lock.PullAll();
        }
        catch (Exception ex)
        {
            ActivityLog.Add("연결 실패: " + ex.Message, ActivityKind.Error);
        }
    }

    [RelayCommand] private void ClearActivity() => ActivityLog.Clear();
}
