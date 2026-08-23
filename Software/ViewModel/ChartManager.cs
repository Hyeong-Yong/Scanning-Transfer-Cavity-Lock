using ScottPlot;
using ScottPlot.WinForms;
using System.Diagnostics;
using System.Timers;
using Timer = System.Timers.Timer;

namespace OCTOVT_ETHERNET_IEC61850.ViewModel
{
    public sealed class ChartManager : IDisposable
    {
        public const int PlotPoints = 2560;

        private readonly FormsPlot _chart;
        private readonly DataBufferManager? _bufferManager;
        private readonly AnalysisManager? _analysisManager;
        private readonly double _samplingRate;
        private readonly Timer? _plotTimer;

        private volatile bool _running;
        private int _disposed;

        /// <summary>이 매니저를 생성한 스레드(=UI 스레드) 식별자.</summary>
        private readonly int _uiThreadId = Environment.CurrentManagedThreadId;

        public bool IsAutoX { get; private set; } = true;
        public bool IsAutoY { get; private set; } = true;

        // 수동 축 범위를 보관한다. 이 값이 없으면 실시간 갱신이 매 프레임
        // 데이터 범위로 축을 되돌려 버려서 Manual 스케일이 동작하지 않는다.
        private double _manualXMin, _manualXMax = 1.0;
        private double _manualYMin, _manualYMax = 1.0;

        // ==========================================
        // [생성자 1] 실시간 차트용
        // ==========================================
        public ChartManager(FormsPlot chartControl, DataBufferManager bufferManager, AnalysisManager analysisManager, double samplingRate)
        {
            _chart = chartControl ?? throw new ArgumentNullException(nameof(chartControl));
            _bufferManager = bufferManager;
            _analysisManager = analysisManager;
            _samplingRate = samplingRate > 0 ? samplingRate : DataBufferManager.SamplingRate;

            _plotTimer = new Timer(1000) { AutoReset = false }; // 1 FPS, 재진입 차단
            _plotTimer.Elapsed += PerformRoutinePlot;
        }

        // ==========================================
        // [생성자 2] 교정 차트 등 정적 차트용
        // ==========================================
        public ChartManager(FormsPlot chartControl)
        {
            _chart = chartControl ?? throw new ArgumentNullException(nameof(chartControl));
            _samplingRate = DataBufferManager.SamplingRate;
        }

        // ==========================================
        // UI 스레드 마샬링
        // ==========================================
        private void RunOnUi(Action action)
        {
            if (action == null) return;
            try
            {
                if (_chart.IsDisposed) return;

                if (!_chart.IsHandleCreated)
                {
                    // 핸들이 없으면 InvokeRequired 는 항상 false 를 돌려주므로 판단 기준이 될 수 없다.
                    // 생성 스레드와 직접 비교해서, UI 스레드일 때만 수행하고
                    // 백그라운드 타이머에서 온 프레임은 버린다.
                    if (Environment.CurrentManagedThreadId == _uiThreadId) action();
                    return;
                }

                if (_chart.InvokeRequired) _chart.BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { /* 종료 중 */ }
            catch (InvalidOperationException ex) { Debug.WriteLine($"[Chart] {ex.Message}"); }
        }

        // ==========================================
        // 초기화
        // ==========================================
        public void InitializeChart() => RunOnUi(() =>
        {
            _chart.Plot.Clear();
            _chart.Plot.Title("OVT-OCT Voltage Plot");
            _chart.Plot.YLabel("Voltage (mV)");
            _chart.Plot.XLabel("Time (s)");
            _chart.Refresh();
        });

        public void InitializeCalibrationChart() => RunOnUi(() =>
        {
            _chart.Plot.Clear();
            _chart.Plot.Title("Sensor Calibration Curve");
            // 표/피팅에 들어가는 MeasuredAmp 는 V 단위 원값이다(화면 실시간 라벨만 mV 로 환산해 보여 준다).
            // 축을 mV 라고 적어 두면 1000배 틀린 눈금을 읽게 된다.
            _chart.Plot.XLabel("Measured Amplitude (V)");
            _chart.Plot.YLabel("Applied Voltage (kV)");
            _chart.Refresh();
        });

        // ==========================================
        // 실시간 차트 갱신
        // ==========================================
        public void Start()
        {
            if (_plotTimer == null || Volatile.Read(ref _disposed) != 0 || _running) return;
            _running = true;
            try { _plotTimer.Start(); } catch (ObjectDisposedException) { }
        }

        public void Stop()
        {
            _running = false;
            try { _plotTimer?.Stop(); } catch (ObjectDisposedException) { }
        }

        private void PerformRoutinePlot(object? sender, ElapsedEventArgs e)
        {
            try
            {
                if (!_running || _bufferManager == null) return;

                var data = _bufferManager.GetSnapshot(PlotPoints);
                if (data.count == 0 || data.xData == null || data.yData == null) return;

                float[] plotY = data.yData; // GetSnapshot 이 복사본을 주므로 제자리 수정해도 안전

                if (_analysisManager != null && _analysisManager.IsNotchOn)
                {
                    double[] filtered = _analysisManager.ApplyFilter(plotY);
                    int n = Math.Min(plotY.Length, filtered.Length);
                    for (int i = 0; i < n; i++) plotY[i] = (float)filtered[i];
                }

                double[] doubleX = data.xData; // 이미 double
                var doubleY = new double[plotY.Length];
                for (int i = 0; i < plotY.Length; i++) doubleY[i] = plotY[i] * 1000.0; // V -> mV

                RunOnUi(() => UpdateRealtimeChartData(doubleX, doubleY));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Plot] {ex}");
            }
            finally
            {
                if (_running && Volatile.Read(ref _disposed) == 0)
                {
                    try { _plotTimer?.Start(); } catch (ObjectDisposedException) { }
                }
            }
        }

        private void UpdateRealtimeChartData(double[] plotX, double[] plotY)
        {
            // Stop() 직전에 이미 큐에 실린 프레임이 나중에 UI 스레드에서 실행되면
            // 정지 화면(UpdateStaticChart)을 덮어써 버린다. 실행 시점에 다시 확인한다.
            if (!_running) return;

            int count = plotX.Length;
            if (count == 0 || plotY.Length != count) return;

            _chart.Plot.Clear();
            var scatter = _chart.Plot.Add.Scatter(plotX, plotY);
            scatter.MarkerStyle.Shape = MarkerShape.None;
            scatter.LineStyle.Width = 1.5f;

            ApplyAxisLimits(plotX[0], plotX[count - 1]);
            _chart.Refresh();
        }

        /// <summary>Auto 모드면 데이터 범위를 따라가고, Manual 모드면 사용자가 지정한 범위를 유지한다.</summary>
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

        public void UpdateStaticChart(float[] yData)
        {
            if (yData == null || yData.Length == 0) return;

            RunOnUi(() =>
            {
                int count = yData.Length;
                var staticX = new double[count];
                var doubleY = new double[count];

                double dt = 1.0 / (_samplingRate > 0 ? _samplingRate : DataBufferManager.SamplingRate);
                for (int i = 0; i < count; i++)
                {
                    staticX[i] = i * dt;
                    doubleY[i] = yData[i] * 1000.0; // V -> mV
                }

                _chart.Plot.Clear();
                var scatter = _chart.Plot.Add.Scatter(staticX, doubleY);
                scatter.MarkerStyle.Shape = MarkerShape.None;
                scatter.LineStyle.Width = 1.5f;

                ApplyAxisLimits(0, staticX[count - 1]);
                _chart.Refresh();
            });
        }

        // ==========================================
        // 교정 차트
        // ==========================================
        public void UpdateCalibrationChart(double[] xData, double[] yData, double slope, double intercept)
        {
            RunOnUi(() =>
            {
                _chart.Plot.Clear();

                if (xData == null || yData == null || xData.Length == 0 || xData.Length != yData.Length)
                {
                    _chart.Refresh();
                    return;
                }

                var scatter = _chart.Plot.Add.Scatter(xData, yData);
                scatter.LineStyle.Width = 0;
                scatter.MarkerStyle.Size = 7;
                scatter.MarkerStyle.Shape = MarkerShape.FilledCircle;

                if (xData.Length >= 2)
                {
                    double minX = xData.Min();
                    double maxX = xData.Max();

                    double spanX = maxX - minX;
                    if (spanX == 0) spanX = 1;

                    double plotMinX = minX - (spanX * 0.1);
                    double plotMaxX = maxX + (spanX * 0.1);

                    double minY = (slope * plotMinX) + intercept;
                    double maxY = (slope * plotMaxX) + intercept;

                    var line = _chart.Plot.Add.Line(plotMinX, minY, plotMaxX, maxY);
                    line.LinePattern = LinePattern.Dashed;
                    line.LineStyle.Width = 2;
                    line.LineStyle.Color = Colors.Red;
                }

                _chart.Plot.Axes.AutoScale();
                _chart.Refresh();
            });
        }

        // ==========================================
        // 스케일 제어
        // ==========================================
        public void SetManualX(double min, double max)
        {
            if (double.IsNaN(min) || double.IsNaN(max) || max <= min) return; // 잘못된 범위 무시
            _manualXMin = min;
            _manualXMax = max;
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
            _manualYMin = min;
            _manualYMax = max;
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
            if (_plotTimer != null)
            {
                try { _plotTimer.Stop(); } catch { /* 무시 */ }
                _plotTimer.Elapsed -= PerformRoutinePlot;
                _plotTimer.Dispose();
            }
        }
    }
}
