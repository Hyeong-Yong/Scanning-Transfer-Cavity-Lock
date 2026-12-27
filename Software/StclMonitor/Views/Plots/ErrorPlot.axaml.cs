using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ScottPlot;
using StclMonitor.Services;

namespace StclMonitor.Views.Plots;

/// <summary>락 오차 기록: 공진기(왼쪽 축), 레이저(오른쪽 축).</summary>
public partial class ErrorPlot : UserControl
{
    public static readonly StyledProperty<DeviceSession?> SessionProperty =
        AvaloniaProperty.Register<ErrorPlot, DeviceSession?>(nameof(Session));

    public DeviceSession? Session { get => GetValue(SessionProperty); set => SetValue(SessionProperty, value); }

    private readonly DispatcherTimer _timer;
    private int _drawnVersion = -1;

    public ErrorPlot()
    {
        InitializeComponent();

        var plt = Plot.Plot;
        PlotStyle.Apply(plt);
        plt.XLabel("시간 (초, 지금 = 0)");
        plt.Axes.Left.Label.Text = "공진기 오차 (틱)";
        plt.Axes.Left.Label.ForeColor = PlotStyle.Blue;
        plt.Axes.Right.Label.Text = "레이저 오차 (R)";
        plt.Axes.Right.Label.ForeColor = PlotStyle.Red;
        plt.Axes.Right.FrameLineStyle.Width = 0;

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Render, (_, _) => Redraw());
        AttachedToVisualTree += (_, _) =>
        {
            _drawnVersion = -1;
            _timer.Start();
        };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    private void Redraw()
    {
        if (Session?.History is not { } history || history.Version == _drawnVersion) return;
        _drawnVersion = history.Version;

        var (cavity, laser, scanSeconds) = history.Snapshot();
        var plt = Plot.Plot;
        plt.Clear();
        if (cavity.Length > 0)
        {
            double start = -(cavity.Length - 1) * scanSeconds;
            var cav = plt.Add.Signal(cavity, scanSeconds, PlotStyle.Blue);
            cav.Data.XOffset = start;
            cav.LegendText = "공진기";
            var las = plt.Add.Signal(laser, scanSeconds, PlotStyle.Red);
            las.Data.XOffset = start;
            las.LegendText = "레이저";
            las.Axes.YAxis = plt.Axes.Right;
            plt.ShowLegend(Alignment.UpperLeft);
        }
        plt.Axes.AutoScale();
        Plot.Refresh();
    }
}
