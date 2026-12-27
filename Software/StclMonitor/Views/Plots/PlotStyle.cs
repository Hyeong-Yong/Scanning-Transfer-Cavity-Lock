using ScottPlot;

namespace StclMonitor.Views.Plots;

/// <summary>카드 안에 들어가는 그래프의 공통 모양 (흰 배경, 연한 격자, 앱 색).</summary>
public static class PlotStyle
{
    public static readonly Color Blue = Color.FromHex("#3B8EEA");
    public static readonly Color Red = Color.FromHex("#F0625F");
    public static readonly Color Amber = Color.FromHex("#F7A93B");
    public static readonly Color Text = Color.FromHex("#7D8CA1");
    public static readonly Color Grid = Color.FromHex("#EEF2F7");
    public static readonly Color Threshold = Color.FromHex("#B8C4D2");

    public static void Apply(Plot plot)
    {
        PlotFonts.Apply(plot);
        plot.FigureBackground.Color = Colors.White;
        plot.DataBackground.Color = Colors.White;
        plot.Axes.Color(Text);
        plot.Grid.MajorLineColor = Grid;
        plot.Axes.Frame(false);
        plot.Axes.Left.FrameLineStyle.Width = 0;
        plot.Axes.Bottom.FrameLineStyle.Width = 0;
        plot.Legend.BackgroundColor = Colors.White;
        plot.Legend.OutlineColor = Grid;
        plot.Legend.FontColor = Text;
    }
}
