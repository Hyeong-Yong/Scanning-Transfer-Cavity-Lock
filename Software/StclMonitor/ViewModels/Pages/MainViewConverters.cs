using Avalonia.Data.Converters;
using Avalonia.Media;
using StclMonitor.Services;

namespace StclMonitor.ViewModels.Pages;

/// <summary>화면에서 쓰는 작은 변환기들.</summary>
public static class MainViewConverters
{
    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#35C58A"));
    private static readonly IBrush Gray = new SolidColorBrush(Color.Parse("#B8C4D2"));
    private static readonly IBrush Blue = new SolidColorBrush(Color.Parse("#3B8EEA"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#F7A93B"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#F0625F"));

    /// <summary>켜짐 초록, 꺼짐 회색 (연결, 락).</summary>
    public static readonly IValueConverter OnOffBrush =
        new FuncValueConverter<bool, IBrush>(on => on ? Green : Gray);

    public static readonly IValueConverter RecordButtonText =
        new FuncValueConverter<bool, string>(r => r ? "CSV 기록 멈춤" : "CSV 기록 시작");

    public static readonly IValueConverter RecordingText =
        new FuncValueConverter<bool, string>(r => r ? "CSV 기록 중" : "CSV 기록 안 함");

    public static readonly IValueConverter ActivityBrush =
        new FuncValueConverter<ActivityKind, IBrush>(k => k switch
        {
            ActivityKind.Success => Green,
            ActivityKind.Warning => Amber,
            ActivityKind.Error => Red,
            _ => Blue,
        });
}
