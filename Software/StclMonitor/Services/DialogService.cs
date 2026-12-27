using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace StclMonitor.Services;

/// <summary>되돌리기 어려운 명령 앞에 묻는 창. MainView 가 본문 위에 겹쳐 그린다.</summary>
public sealed partial class DialogService : ObservableObject
{
    private TaskCompletionSource<bool>? _answer;

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _confirmText = "";

    public Task<bool> ConfirmAsync(string title, string message, string confirmText)
    {
        _answer?.TrySetResult(false);
        _answer = new TaskCompletionSource<bool>();
        Title = title;
        Message = message;
        ConfirmText = confirmText;
        IsOpen = true;
        return _answer.Task;
    }

    [RelayCommand] private void Confirm() => Close(true);
    [RelayCommand] private void Cancel() => Close(false);

    private void Close(bool result)
    {
        IsOpen = false;
        _answer?.TrySetResult(result);
        _answer = null;
    }
}
