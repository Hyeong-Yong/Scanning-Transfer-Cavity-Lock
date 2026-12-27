using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StclMonitor.Controls;

/// <summary>상태 카드의 둥근 게이지. Value 0..1 만큼 호를 그리고 가운데에 Text 를 쓴다.</summary>
public class RingGauge : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<RingGauge, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<RingGauge, IBrush?>(nameof(Stroke), Brushes.DodgerBlue);

    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<RingGauge, IBrush?>(nameof(Track), Brushes.LightGray);

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<RingGauge, double>(nameof(StrokeThickness), 4);

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<RingGauge, string?>(nameof(Text));

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextBlock.ForegroundProperty.AddOwner<RingGauge>();

    public static readonly StyledProperty<double> FontSizeProperty =
        TextBlock.FontSizeProperty.AddOwner<RingGauge>();

    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        TextBlock.FontFamilyProperty.AddOwner<RingGauge>();

    public FontFamily FontFamily { get => GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public double FontSize { get => GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

    static RingGauge()
    {
        AffectsRender<RingGauge>(ValueProperty, StrokeProperty, TrackProperty, StrokeThicknessProperty,
            TextProperty, ForegroundProperty, FontSizeProperty);
    }

    public override void Render(DrawingContext context)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0) return;
        double t = StrokeThickness;
        double r = (size - t) / 2;
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);

        context.DrawEllipse(null, new Pen(Track, t), c, r, r);

        double v = Math.Clamp(double.IsNaN(Value) ? 0 : Value, 0, 1);
        if (v > 0.001)
        {
            var pen = new Pen(Stroke, t, lineCap: PenLineCap.Round);
            if (v >= 0.999)
            {
                context.DrawEllipse(null, pen, c, r, r);
            }
            else
            {
                // 12 시에서 시계 방향
                double a0 = -Math.PI / 2, a1 = a0 + v * 2 * Math.PI;
                var start = new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0));
                var end = new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1));
                var geo = new StreamGeometry();
                using (var g = geo.Open())
                {
                    g.BeginFigure(start, false);
                    g.ArcTo(end, new Size(r, r), 0, v > 0.5, SweepDirection.Clockwise);
                    g.EndFigure(false);
                }
                context.DrawGeometry(null, pen, geo);
            }
        }

        if (!string.IsNullOrEmpty(Text))
        {
            var ft = new FormattedText(Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(FontFamily, FontStyle.Normal, FontWeight.SemiBold),
                FontSize > 0 ? FontSize : 11, Foreground ?? Brushes.Black);
            context.DrawText(ft, new Point(c.X - ft.Width / 2, c.Y - ft.Height / 2));
        }
    }
}
