using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ScottPlot;
using StclMonitor.Services;
using StclMonitor.ViewModels.Pages;

namespace StclMonitor.Views.Plots;

/// <summary>
/// 스캔 파형, 피크 위치, 문턱 (ScottPlot 은 바인딩을 받지 않아서 코드로 그린다).
/// 화면에 붙어 있는 동안 20 fps 로 최신 것만 그린다.
/// </summary>
public partial class WaveformPlot : UserControl
{
    public static readonly StyledProperty<DeviceSession?> SessionProperty =
        AvaloniaProperty.Register<WaveformPlot, DeviceSession?>(nameof(Session));

    public DeviceSession? Session { get => GetValue(SessionProperty); set => SetValue(SessionProperty, value); }

    private readonly DispatcherTimer _timer;
    private (PlotFrame? Frame, int High, int Low) _drawn;
    private AxisLimits? _autoLimits;
    private double _top;

    public WaveformPlot()
    {
        InitializeComponent();

        var plt = Plot.Plot;
        PlotStyle.Apply(plt);
        plt.XLabel("시간 (µs)");
        plt.YLabel("ADC 코드");
        plt.Axes.Top.MinimumSize = 24; // 피크 이름표가 위쪽 축에 들어가게
        plt.Axes.Right.MinimumSize = 24; // 마지막 눈금 숫자가 잘리지 않게
        FitButton.Click += (_, _) =>
        {
            _autoLimits = null;
            _drawn = default;
        };

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Render, (_, _) => Redraw());
        AttachedToVisualTree += (_, _) =>
        {
            _drawn = default;
            _timer.Start();
        };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    /// <summary>마지막으로 우리가 맞춘 범위 그대로인가. 아니면 사람이 확대하거나 옮긴 것이다.</summary>
    private bool OwnsView => _autoLimits is not { } a || a.Equals(Plot.Plot.Axes.GetLimits());

    private void Redraw()
    {
        if (Session is not { } session) return;
        FitButton.IsVisible = !OwnsView;

        var frame = session.PlotFrame;
        int high = session.Status?.ThresholdHigh ?? 0, low = session.Status?.ThresholdLow ?? 0;
        if ((frame, high, low) == _drawn) return;
        _drawn = (frame, high, low);

        bool fit = OwnsView;
        var plt = Plot.Plot;
        plt.Clear();
        if (frame == null)
        {
            _autoLimits = null;
            Plot.Refresh();
            return;
        }

        var wave = frame.Waveform;
        double scanUs = wave.ScanSamples * wave.SamplePeriodUs;
        double binUs = scanUs / wave.Bins.Length;
        var signal = plt.Add.Signal(wave.Bins, binUs);
        signal.Data.XOffset = binUs / 2;
        signal.LegendText = "파형";
        signal.Color = PlotStyle.Blue;
        plt.YLabel($"ADC 코드 ({wave.ResolutionBits} bit)");

        if (high > 0)
        {
            var hi = plt.Add.HorizontalLine(high, 1, PlotStyle.Amber, LinePattern.Dashed);
            hi.LegendText = "문턱 high";
            var lo = plt.Add.HorizontalLine(low, 1, PlotStyle.Threshold, LinePattern.Dashed);
            lo.LegendText = "문턱 low";
        }

        if (frame.Scan is { } scan)
        {
            var times = scan.PeakTimesUs;
            for (int i = 0; i < times.Length; i++)
            {
                if ((scan.PeaksValid >> i & 1) == 0) continue;
                var line = plt.Add.VerticalLine(times[i], 1, i < 3 ? PlotStyle.Blue : PlotStyle.Red);
                line.Text = AcquisitionPageViewModel.PeakNames[i];
                line.LabelOppositeAxis = true;
                line.LabelFontName = PlotFonts.Korean;
            }
        }
        plt.ShowLegend(Alignment.UpperRight);

        if (fit)
        {
            // 피크 높이는 스캔마다 조금씩 달라서, 넘치거나 많이 남을 때만 세로 범위를 바꾼다
            double max = Math.Max(wave.Bins.Max(), high);
            if (max > _top * 0.98 || max < _top * 0.6) _top = max * 1.12;
            plt.Axes.SetLimits(0, scanUs, -0.02 * _top, _top);
            _autoLimits = plt.Axes.GetLimits();
        }
        Plot.Refresh();
    }
}
