using ScottPlot;
using ScottPlot.WinForms;
using System.Diagnostics;
using System.Timers;
using Timer = System.Timers.Timer;

namespace OCTOVT_ETHERNET_IEC61850.ViewModel
{
    /// <summary>채널 하나의 표시 설정.</summary>
    public sealed class ChannelDisplay
    {
        public string Name { get; set; } = "CH";

        // System.Drawing.Color 가 global using 으로 들어와 있으므로 반드시 정규화해서 쓴다.
        public ScottPlot.Color Color { get; set; } = Colors.Blue;

        public bool Visible { get; set; } = true;

        /// <summary>
        /// 버퍼가 담고 있는 채널 배열에서 몇 번째인지(0 기반).
        /// 프레임 슬롯 번호가 아니다. OCT 버퍼는 슬롯 0..3(IA,IB,IC,IN)을 담으므로
        /// 버퍼 인덱스 0=IA, 1=IB, 2=IC, 3=IN 이 된다.
        /// </summary>
        public int SourceIndex { get; set; }
    }

    /// <summary>
    /// 여러 채널을 한 그래프에 겹쳐 그린다. 체크박스로 켠 채널만 표시하며,
    /// 축 Auto/Manual 동작은 <see cref="ChartManager"/> 와 동일하게 맞췄다.
    /// </summary>
    public sealed class MultiChannelChartManager : IDisposable
    {
        public const int PlotPoints = 2560;

        private readonly FormsPlot _chart;
        private readonly MultiChannelBufferManager _bufferManager;
        private readonly IReadOnlyList<ChannelDisplay> _channels;
        private readonly Timer _plotTimer;

        private volatile bool _running;
        private int _disposed;

        private readonly int _uiThreadId = Environment.CurrentManagedThreadId;

        public bool IsAutoX { get; private set; } = true;
        public bool IsAutoY { get; private set; } = true;

        private double _manualXMin, _manualXMax = 1.0;
        private double _manualYMin, _manualYMax = 1.0;

        /// <summary>표시 배율. raw 값이 V 이고 mV 로 보고 싶으면 1000 을 준다.</summary>
        public double DisplayScale { get; set; } = 1.0;

        public MultiChannelChartManager(FormsPlot chartControl,
                                        MultiChannelBufferManager bufferManager,
                                        IReadOnlyList<ChannelDisplay> channels)
        {
            _chart = chartControl ?? throw new ArgumentNullException(nameof(chartControl));
            _bufferManager = bufferManager ?? throw new ArgumentNullException(nameof(bufferManager));
            _channels = channels ?? throw new ArgumentNullException(nameof(channels));

            _plotTimer = new Timer(1000) { AutoReset = false };
            _plotTimer.Elapsed += PerformRoutinePlot;
        }

        private void RunOnUi(Action action)
        {
            if (action == null) return;
            try
            {
                if (_chart.IsDisposed) return;

                if (!_chart.IsHandleCreated)
                {
                    // 핸들 생성 전에는 InvokeRequired 가 항상 false 라 신뢰할 수 없다.
                    if (Environment.CurrentManagedThreadId == _uiThreadId) action();
                    return;
                }

                if (_chart.InvokeRequired) _chart.BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException ex) { Debug.WriteLine($"[OctChart] {ex.Message}"); }
        }

        public void InitializeChart(string title, string yLabel) => RunOnUi(() =>
        {
            _chart.Plot.Clear();
            _chart.Plot.Title(title);
            _chart.Plot.XLabel("Time (s)");
            _chart.Plot.YLabel(yLabel);
            _chart.Refresh();
        });

        public void Start()
        {
            if (Volatile.Read(ref _disposed) != 0 || _running) return;
            _running = true;
            try { _plotTimer.Start(); } catch (ObjectDisposedException) { }
        }

        public void Stop()
        {
            _running = false;
            try { _plotTimer.Stop(); } catch (ObjectDisposedException) { }
        }

        private void PerformRoutinePlot(object? sender, ElapsedEventArgs e)
        {
            try
            {
                if (!_running) return;

                var data = _bufferManager.GetSnapshot(PlotPoints);
                if (data.count == 0 || data.xData == null || data.yData == null) return;

                RunOnUi(() => DrawRealtime(data.xData, data.yData, data.count));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[OctPlot] {ex}");
            }
            finally
            {
                if (_running && Volatile.Read(ref _disposed) == 0)
                {
                    try { _plotTimer.Start(); } catch (ObjectDisposedException) { }
                }
            }
        }

        private void DrawRealtime(double[] x, float[][] y, int count)
        {
            // Stop() 직전에 큐에 실린 프레임이 정지 화면을 덮어쓰지 않도록 실행 시점에 재확인.
            if (!_running) return;
            Draw(x, y, count);
        }

        private void Draw(double[] x, float[][] y, int count)
        {
            if (count == 0) return;

            _chart.Plot.Clear();

            bool anyVisible = false;
            foreach (var ch in _channels)
            {
                if (!ch.Visible) continue;
                if (ch.SourceIndex < 0 || ch.SourceIndex >= y.Length) continue;

                float[] src = y[ch.SourceIndex];
                int n = Math.Min(count, src.Length);
                if (n == 0) continue;

                var values = new double[n];
                for (int i = 0; i < n; i++) values[i] = src[i] * DisplayScale;

                var xs = x;
                if (n != x.Length)
                {
                    xs = new double[n];
                    Array.Copy(x, xs, n);
                }

                var scatter = _chart.Plot.Add.Scatter(xs, values);
                scatter.LegendText = ch.Name;
                scatter.Color = ch.Color;
                scatter.MarkerStyle.Shape = MarkerShape.None;
                scatter.LineStyle.Width = 1.5f;
                anyVisible = true;
            }

            if (anyVisible) _chart.Plot.ShowLegend();

            ApplyAxisLimits(x[0], x[count - 1]);
            _chart.Refresh();
        }

        /// <summary>정지 화면(단발 캡처 결과)을 그린다.</summary>
        public void DrawStatic(float[][] y)
        {
            if (y == null || y.Length == 0 || y[0] == null || y[0].Length == 0) return;

            RunOnUi(() =>
            {
                int count = y[0].Length;
                double dt = 1.0 / _bufferManager.SamplingRate;
                var x = new double[count];
                for (int i = 0; i < count; i++) x[i] = i * dt;

                Draw(x, y, count);
            });
        }

        /// <summary>체크박스 변경 등으로 즉시 다시 그려야 할 때.</summary>
        public void RedrawNow()
        {
            var data = _bufferManager.GetSnapshot(PlotPoints);
            if (data.count == 0 || data.xData == null || data.yData == null) return;
            RunOnUi(() => Draw(data.xData, data.yData, data.count));
        }

        private void ApplyAxisLimits(double dataXMin, double dataXMax)
        {
            if (IsAutoX)
            {
                if (dataXMax > dataXMin) _chart.Plot.Axes.SetLimitsX(dataXMin, dataXMax);
                else _chart.Plot.Axes.AutoScaleX();
            }
            else
            {
                _chart.Plot.Axes.SetLimitsX(_manualXMin, _manualXMax);
            }

            if (IsAutoY) _chart.Plot.Axes.AutoScaleY();
            else _chart.Plot.Axes.SetLimitsY(_manualYMin, _manualYMax);
        }

        public void SetManualX(double min, double max)
        {
            if (double.IsNaN(min) || double.IsNaN(max) || max <= min) return;
            _manualXMin = min; _manualXMax = max;
            IsAutoX = false;
            RunOnUi(() => { _chart.Plot.Axes.SetLimitsX(min, max); _chart.Refresh(); });
        }

        public void SetAutoX()
        {
            IsAutoX = true;
            RunOnUi(() => { _chart.Plot.Axes.AutoScaleX(); _chart.Refresh(); });
        }

        public void SetManualY(double min, double max)
        {
            if (double.IsNaN(min) || double.IsNaN(max) || max <= min) return;
            _manualYMin = min; _manualYMax = max;
            IsAutoY = false;
            RunOnUi(() => { _chart.Plot.Axes.SetLimitsY(min, max); _chart.Refresh(); });
        }

        public void SetAutoY()
        {
            IsAutoY = true;
            RunOnUi(() => { _chart.Plot.Axes.AutoScaleY(); _chart.Refresh(); });
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _running = false;
            try { _plotTimer.Stop(); } catch { /* 무시 */ }
            _plotTimer.Elapsed -= PerformRoutinePlot;
            _plotTimer.Dispose();
        }
    }
}
