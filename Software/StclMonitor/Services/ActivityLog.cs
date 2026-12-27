using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StclMonitor.Services;

public enum ActivityKind { Info, Success, Warning, Error }

public sealed partial class ActivityEntry(string message, ActivityKind kind) : ObservableObject
{
    public string Message { get; } = message;
    public ActivityKind Kind { get; } = kind;

    private int _count = 1;

    [ObservableProperty]
    private string _timeText = Now();

    /// <summary>같은 일이 또 일어났다. 줄을 늘리지 않고 횟수와 시각만 바꾼다.</summary>
    public void Repeat()
    {
        _count++;
        TimeText = $"{Now()}  ×{_count}";
    }

    private static string Now() => DateTime.Now.ToString("HH:mm:ss");
}

/// <summary>오른쪽 '활동' 패널에 보이는 기록. UI 스레드에서만 쓴다.</summary>
public sealed class ActivityLog
{
    private const int MaxEntries = 300;

    /// <summary>최신이 맨 위.</summary>
    public ObservableCollection<ActivityEntry> Entries { get; } = [];

    public void Add(string message, ActivityKind kind = ActivityKind.Info)
    {
        // 보드가 꺼져 있으면 같은 시간 초과가 계속 온다
        if (Entries.Count > 0 && Entries[0].Kind == kind && Entries[0].Message == message)
        {
            Entries[0].Repeat();
            return;
        }
        Entries.Insert(0, new ActivityEntry(message, kind));
        while (Entries.Count > MaxEntries) Entries.RemoveAt(Entries.Count - 1);
    }

    public void Clear() => Entries.Clear();
}
