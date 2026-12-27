using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StclMonitor.Controls;

/// <summary>
/// 대시보드 상태 카드: 아이콘, 제목, 값, 부제, 오른쪽 링 게이지.
/// IsHighlighted 면 파란 카드로 바뀐다.
/// </summary>
public partial class StatusCard : UserControl
{
    public static readonly StyledProperty<string?> HeaderProperty =
        AvaloniaProperty.Register<StatusCard, string?>(nameof(Header));

    public static readonly StyledProperty<string?> ValueProperty =
        AvaloniaProperty.Register<StatusCard, string?>(nameof(Value));

    public static readonly StyledProperty<string?> SubtitleProperty =
        AvaloniaProperty.Register<StatusCard, string?>(nameof(Subtitle));

    public static readonly StyledProperty<string?> IconTextProperty =
        AvaloniaProperty.Register<StatusCard, string?>(nameof(IconText));

    public static readonly StyledProperty<IBrush?> AccentBrushProperty =
        AvaloniaProperty.Register<StatusCard, IBrush?>(nameof(AccentBrush));

    public static readonly StyledProperty<double> GaugeValueProperty =
        AvaloniaProperty.Register<StatusCard, double>(nameof(GaugeValue));

    public static readonly StyledProperty<string?> GaugeTextProperty =
        AvaloniaProperty.Register<StatusCard, string?>(nameof(GaugeText));

    public static readonly StyledProperty<bool> IsHighlightedProperty =
        AvaloniaProperty.Register<StatusCard, bool>(nameof(IsHighlighted));

    public string? Header { get => GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    public string? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string? Subtitle { get => GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string? IconText { get => GetValue(IconTextProperty); set => SetValue(IconTextProperty, value); }
    public IBrush? AccentBrush { get => GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    public double GaugeValue { get => GetValue(GaugeValueProperty); set => SetValue(GaugeValueProperty, value); }
    public string? GaugeText { get => GetValue(GaugeTextProperty); set => SetValue(GaugeTextProperty, value); }
    public bool IsHighlighted { get => GetValue(IsHighlightedProperty); set => SetValue(IsHighlightedProperty, value); }

    public StatusCard()
    {
        InitializeComponent();
        // 좁은 창에서는 게이지보다 글자가 먼저다
        SizeChanged += (_, e) => Gauge.IsVisible = e.NewSize.Width >= 165;
    }
}
