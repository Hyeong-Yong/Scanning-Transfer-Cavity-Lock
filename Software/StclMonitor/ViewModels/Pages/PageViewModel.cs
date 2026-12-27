using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StclMonitor.Device;
using StclMonitor.MainApp;
using StclMonitor.Services;

namespace StclMonitor.ViewModels.Pages;

public abstract class PageViewModel(ApplicationPageNames pageName, string title, string subtitle) : ObservableObject
{
    public ApplicationPageNames PageName { get; } = pageName;
    public string Title { get; } = title;
    public string Subtitle { get; } = subtitle;
}

/// <summary>보드에 명령을 보내는 페이지. 버튼을 켜고 끄는 조건은 모두 여기와 CanXxx 에 있다.</summary>
public abstract partial class DevicePageViewModel : PageViewModel
{
    private IRelayCommand[] _commands = [];

    protected DevicePageViewModel(ApplicationPageNames pageName, string title, string subtitle,
        DeviceSession session, ActivityLog log) : base(pageName, title, subtitle)
    {
        Session = session;
        ActivityLog = log;
        session.PropertyChanged += OnSessionPropertyChanged;
    }

    public DeviceSession Session { get; }
    protected ActivityLog ActivityLog { get; }

    protected bool IsFree => Session.IsConnected && !Session.IsBusy;
    protected bool IsLocked => Session.Status is { Lock: true };
    protected bool IsCapturing => Session.Status is { CaptureActive: true };

    /// <summary>기준을 잡는 동안에는 보드가 설정을 받지 않는다.</summary>
    protected bool CanWrite() => IsFree && Session.Status != null && !IsCapturing;

    protected bool CanWriteUnlocked() => CanWrite() && !IsLocked;

    /// <summary>연결 상태가 바뀔 때마다 실행 가능 여부를 다시 볼 명령들.</summary>
    protected void Track(params IRelayCommand[] commands) => _commands = commands;

    protected virtual void OnSessionChanged(string? property) { }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnSessionChanged(e.PropertyName);
        if (e.PropertyName is nameof(DeviceSession.IsConnected) or nameof(DeviceSession.IsBusy)
            or nameof(DeviceSession.IsStreaming) or nameof(DeviceSession.Status))
            foreach (var c in _commands) c.NotifyCanExecuteChanged();
    }

    protected void Log(string message, ActivityKind kind = ActivityKind.Info) => ActivityLog.Add(message, kind);

    /// <summary>
    /// 명령 하나를 보내고 결과를 활동 기록에 남긴 뒤 보드 상태를 다시 읽는다.
    /// 거부 코드나 시간 초과는 DeviceSession 이 따로 적으므로 여기서는 무엇을 하면 되는지만 적는다.
    /// </summary>
    protected async Task<bool> RunAsync(string what, Func<StclDevice, Task<bool>> action, string done, string hint)
    {
        if (!IsFree) return false;
        Session.IsBusy = true;
        try
        {
            bool ok = await action(Session.Device);
            if (ok) Log(done, ActivityKind.Success);
            else Log($"{what} 실패. {hint}", ActivityKind.Error);
            await Session.Device.RefreshStatusAsync();
            return ok;
        }
        catch (FieldException ex)
        {
            Log($"{what}: {ex.Message}", ActivityKind.Error);
            return false;
        }
        catch (Exception ex)
        {
            Log($"{what} 실패: {ex.Message}", ActivityKind.Error);
            return false;
        }
        finally
        {
            Session.Sync();
            Session.IsBusy = false;
        }
    }
}
