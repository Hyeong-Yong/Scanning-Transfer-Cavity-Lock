using OCTOVT_ETHERNET_IEC61850.Algorithm;
using ScottPlot;
using ScottPlot.WinForms;
using System.Diagnostics;

namespace OCTOVT_ETHERNET_IEC61850.ViewModel
{
    public sealed class TrendChartManager
    {
        private const int MaxHistorySeconds = 100;

        /// <summary>표시 구간이 비정상적으로 길어져도 메모리가 새지 않도록 하는 상한.</summary>
        private const int HardPointLimit = 20000;

        private readonly FormsPlot _chart;

        private readonly List<double> _timeData = new List<double>();
        private readonly List<double> _rawData = new List<double>();
        private readonly List<double> _kalmanData = new List<double>();
        private readonly List<double> _driftData = new List<double>();
        private readonly List<double> _stabilizedData = new List<double>();

        /// <summary>필터를 재시작한 시각들. 그래프에 세로 점선으로 표시해 재적용 지점을 알린다.</summary>
        private readonly List<double> _resetMarks = new List<double>();

        private readonly SignalFilter.RealtimeKalmanDriftTracker _kalmanFilter;
        private readonly ValueStabilizer _stabilizer = new ValueStabilizer();
        private readonly Stopwatch _stopwatch;

        /// <summary>
        /// 데이터 리스트를 지키는 락.
        /// 측정 스레드(분석 타이머)가 쓰고 UI 스레드(렌더 타이머)가 읽으므로 반드시 필요하다.
        /// </summary>
        private readonly object _dataLock = new object();

        /// <summary>
        /// 화면 갱신 주기를 데이터 도착 주기에서 떼어 놓는다.
        ///
        /// 예전에는 측정값이 들어올 때마다 BeginInvoke 로 '전체 다시 그리기'를 UI 스레드에 밀어 넣었다.
        /// 사인 피팅이 수백 ms 걸려 결과가 몰려 나오면, 렌더 요청이 UI 큐에 무한정 쌓이고
        /// 화면은 몇 초씩 뒤처졌다가 한꺼번에 쏟아졌다. 렌더는 여기서 최대 5 FPS 로 묶는다.
        /// </summary>
        private readonly System.Windows.Forms.Timer _renderTimer;

        /// <summary>마지막 렌더 이후 데이터가 바뀌었는가.</summary>
        private volatile bool _dirty;

        private double _lastTime;
        private bool _hasLastTime;
        private double _accumulatedDrift;
        private double _lastKalmanValue;
        private double _lastStabilizedValue;

        /// <summary>이 매니저를 생성한 스레드(=UI 스레드) 식별자.</summary>
        private readonly int _uiThreadId = Environment.CurrentManagedThreadId;

        public bool IsDriftCompensationEnabled { get; set; } = false;

        /// <summary>표시값 안정화기. 파라미터/상태는 화면에서 직접 읽고 쓴다.</summary>
        public ValueStabilizer Stabilizer => _stabilizer;

        /// <summary>안정화기 사용 여부. 켜고 끄는 것은 SetStabilizerEnabled 로 한다.</summary>
        public bool IsStabilizerEnabled { get; private set; } = false;

        // 트렌드 차트에 어떤 계열을 그릴지. 체크박스와 1:1 로 대응한다.
        public bool ShowRaw { get; set; } = true;
        public bool ShowKalman { get; set; } = true;
        public bool ShowStabilized { get; set; } = true;

        /// <summary>
        /// 안정화기를 켜고 끈다. 켤 때는 반드시 상태를 비워 새로 앵커를 잡게 한다.
        /// (예전 앵커를 그대로 쓰면 그 사이 전압이 바뀌었을 때 엉뚱한 값에 고정된다.)
        /// </summary>
        public void SetStabilizerEnabled(bool enabled)
        {
            if (enabled == IsStabilizerEnabled) return;
            IsStabilizerEnabled = enabled;

            // 켤 때: 그동안 Observe 로 모아 둔 최근 값으로 곧바로 잠근다(대기 없음).
            // 끌 때: 잠금만 풀고 중앙값 버퍼는 남긴다(다시 켤 때 또 즉시 잠그기 위해).
            if (enabled) _stabilizer.LockNow();
            else _stabilizer.Disarm();
        }

        /// <summary>다음 렌더 주기에 다시 그리도록 표시한다(최대 200 ms 뒤).</summary>
        public void Redraw() => _dirty = true;

        public TrendChartManager(FormsPlot chartControl)
        {
            _chart = chartControl ?? throw new ArgumentNullException(nameof(chartControl));
            _stopwatch = Stopwatch.StartNew();

            // ucOvtView 가 Load 에서 UI 값으로 곧바로 덮어쓰지만, 이 매니저를 UI 없이
            // 쓰는 경우에도 같은 거동이 나오도록 화면 기본값과 일치시켜 둔다.
            // (노이즈 큼 + 드리프트 변동 빠름 조건: Qv/R = 4e-4)
            _kalmanFilter = new SignalFilter.RealtimeKalmanDriftTracker(
                sampleRateHz: 5.0,
                qx: 0.0001,
                qv: 0.02,
                r: 50.0);

            // UI 스레드 타이머라 Tick 이 UI 스레드에서 돈다(마샬링 불필요).
            _renderTimer = new System.Windows.Forms.Timer { Interval = 200 };
            _renderTimer.Tick += (s, e) =>
            {
                if (!_dirty) return;
                _dirty = false;
                RedrawSeries();
            };
            _renderTimer.Start();
        }

        /// <summary>화면 갱신을 멈춘다. 종료 시 반드시 호출한다.</summary>
        public void Stop()
        {
            try { _renderTimer.Stop(); _renderTimer.Dispose(); }
            catch (ObjectDisposedException) { }
        }

        private void RunOnUi(Action action)
        {
            if (action == null) return;
            try
            {
                if (_chart.IsDisposed) return;

                if (!_chart.IsHandleCreated)
                {
                    // 핸들이 없을 때 InvokeRequired 는 항상 false 라 신뢰할 수 없다.
                    if (Environment.CurrentManagedThreadId == _uiThreadId) action();
                    return;
                }

                if (_chart.InvokeRequired) _chart.BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException ex) { Debug.WriteLine($"[Trend] {ex.Message}"); }
        }

        public void InitializeChart() => RunOnUi(() =>
        {
            _chart.Plot.Clear();
            _chart.Plot.Title("Voltage Chart");
            _chart.Plot.XLabel("Time (s)");
            _chart.Plot.YLabel("Voltage (kV)");
            _chart.Refresh();
        });

        public void UpdateKalmanParameters(double qx, double qv, double r)
        {
            _kalmanFilter.Qx = qx;
            _kalmanFilter.Qv = qv;
            _kalmanFilter.R = r;
        }

        /// <summary>
        /// 현재 칼만 파라미터를 돌려준다. Controller 창이 열릴 때 위젯을 실제 값으로 채우는 데 쓴다.
        /// 세터가 값을 걸러 내므로(하한 클램프) 넣은 값과 다를 수 있어, 반드시 여기서 되읽어야 한다.
        /// </summary>
        public (double Qx, double Qv, double R) GetKalmanParameters()
            => (_kalmanFilter.Qx, _kalmanFilter.Qv, _kalmanFilter.R);

        /// <summary>표시된 데이터가 없을 때만 시간 기준을 0으로 되돌린다(측정 시작 시 호출).</summary>
        public void EnsureTimeBase()
        {
            lock (_dataLock)
            {
                if (_timeData.Count > 0) return;
                _stopwatch.Restart();
                _lastTime = 0.0;
                _hasLastTime = false;
                _accumulatedDrift = 0.0;
            }
        }

        /// <summary>
        /// 측정값 한 점을 반영하고, 화면에 표시할 최종 값을 돌려준다.
        ///
        /// 반드시 '측정이 끝난 그 스레드에서 그 시점에' 호출한다.
        /// 예전에는 UI 스레드로 넘긴 뒤 거기서 시각을 찍었는데, UI 큐가 밀리면 밀린 점들이
        /// 전부 같은 시각을 갖게 되어 시간축이 뭉개지고 칼만 dt 가 0 에 수렴했다.
        /// (화면에는 몇 초 뒤 한꺼번에 나타나면서 필터도 망가졌다)
        /// </summary>
        public double UpdateChart(double rawValue)
        {
            if (double.IsNaN(rawValue) || double.IsInfinity(rawValue))
                return IsStabilizerEnabled ? _lastStabilizedValue : _lastKalmanValue;

            lock (_dataLock)
            {
            double time = _stopwatch.Elapsed.TotalSeconds;

            // 실제로 흐른 시간을 사용한다. 필터 내부 예측과 드리프트 적분이
            // 서로 다른 dt 를 쓰면 보정값이 계통적으로 어긋난다.
            double dt = _hasLastTime ? time - _lastTime : 0.0;
            if (dt < 0) dt = 0;
            _lastTime = time;
            _hasLastTime = true;

            double x = _kalmanFilter.Update(rawValue, dt);
            double v = _kalmanFilter.CurrentDriftRate;

            _accumulatedDrift += v * dt;

            double finalKalmanValue = IsDriftCompensationEnabled ? (x - _accumulatedDrift) : x;
            _lastKalmanValue = finalKalmanValue;

            // 안정화기는 체인의 맨 끝이다. 칼만(+드리프트 보상)까지 끝난 '표시 후보값'을 받는다.
            // 꺼져 있을 때는 칼만 값을 그대로 흘려보내, 차트에서 두 선이 겹쳐 보이게 한다.
            //
            // rawValue 를 함께 넘기는 이유: RawWeightPercent > 0 이면 안정화 출력에
            // (Raw - 앵커) x w% 를 더해 실제 변동을 아주 작은 비율로 되살린다.
            double stabilized;
            if (IsStabilizerEnabled)
            {
                stabilized = _stabilizer.Update(finalKalmanValue, dt, rawValue);
            }
            else
            {
                // 꺼져 있어도 중앙값 버퍼는 계속 채워 둔다.
                // 그래야 [Stabilizer ON] 을 누른 순간 최근 값으로 즉시 잠글 수 있다.
                _stabilizer.Observe(finalKalmanValue);
                stabilized = finalKalmanValue;
            }
            _lastStabilizedValue = stabilized;

            AppendCore(time, rawValue, finalKalmanValue, stabilized, _accumulatedDrift);
            _dirty = true;

            return IsStabilizerEnabled ? stabilized : finalKalmanValue;
            }
        }

        /// <summary>데이터만 넣는다. 그리기는 렌더 타이머가 맡는다.</summary>
        /// <summary>이미 _dataLock 을 쥔 상태에서만 호출한다.</summary>
        private void AppendCore(double time, double rawValue, double kalmanValue, double stabilizedValue, double drift)
        {
            _timeData.Add(time);
            _rawData.Add(rawValue);
            _kalmanData.Add(kalmanValue);
            _stabilizedData.Add(stabilizedValue);
            _driftData.Add(drift);

            double cutoffTime = time - MaxHistorySeconds;

            int removeCount = 0;
            while (removeCount < _timeData.Count && _timeData[removeCount] < cutoffTime) removeCount++;
            if (_timeData.Count - removeCount > HardPointLimit)
                removeCount = _timeData.Count - HardPointLimit;

            if (removeCount > 0)
            {
                // RemoveAt(0) 반복 대신 한 번에 잘라 낸다.
                _timeData.RemoveRange(0, removeCount);
                _rawData.RemoveRange(0, removeCount);
                _kalmanData.RemoveRange(0, removeCount);
                _stabilizedData.RemoveRange(0, removeCount);
                _driftData.RemoveRange(0, removeCount);
            }

            // 화면 밖으로 밀려난 마커는 버린다. 안 버리면 축 자동 범위를 왜곡한다.
            if (_resetMarks.Count > 0 && _timeData.Count > 0)
            {
                double oldest = _timeData[0];
                _resetMarks.RemoveAll(m => m < oldest);
            }
        }

        /// <summary>
        /// 보유한 데이터로 차트를 다시 그린다. 체크박스로 계열을 껐다 켤 때도 이 함수만 부르면 된다.
        ///
        /// 계열을 전부 끄면 ScottPlot 의 AutoScaleY 가 잡을 대상이 없어 축이 깨진다.
        /// 그래서 아무것도 표시하지 않을 때는 자동 스케일을 건너뛴다.
        /// </summary>
        private void RedrawSeries()
        {
            if (_chart.IsDisposed) return;

            // 락은 배열 복사까지만 잡는다. ScottPlot 렌더는 수십 ms 가 걸릴 수 있어서
            // 그 사이 락을 쥐고 있으면 측정 스레드가 통째로 멈춘다.
            double[] tArr, rawArr, kalArr, stabArr, marks;
            lock (_dataLock)
            {
                if (_timeData.Count == 0)
                {
                    _chart.Plot.Clear();
                    _chart.Refresh();
                    return;
                }
                tArr = _timeData.ToArray();
                rawArr = _rawData.ToArray();
                kalArr = _kalmanData.ToArray();
                stabArr = _stabilizedData.ToArray();
                marks = _resetMarks.ToArray();
            }

            _chart.Plot.Clear();
            int visible = 0;

            if (ShowRaw)
            {
                var rawScatter = _chart.Plot.Add.Scatter(tArr, rawArr);
                rawScatter.LegendText = "Raw Voltage";
                rawScatter.Color = Colors.LightGray;
                rawScatter.MarkerStyle.Shape = MarkerShape.None;
                rawScatter.LineStyle.Width = 1.0f;
                visible++;
            }

            if (ShowKalman)
            {
                var kalmanScatter = _chart.Plot.Add.Scatter(tArr, kalArr);
                kalmanScatter.LegendText = "Kalman Filtered";
                kalmanScatter.Color = Colors.Blue;
                kalmanScatter.MarkerStyle.Shape = MarkerShape.None;
                kalmanScatter.LineStyle.Width = 2.0f;
                visible++;
            }

            if (ShowStabilized)
            {
                var stabScatter = _chart.Plot.Add.Scatter(tArr, stabArr);
                stabScatter.LegendText = IsStabilizerEnabled ? "Stabilized" : "Stabilized (off)";
                stabScatter.Color = Colors.Red;
                stabScatter.MarkerStyle.Shape = MarkerShape.None;
                stabScatter.LineStyle.Width = 2.0f;
                visible++;
            }

            double time = tArr[tArr.Length - 1];
            double xMin = Math.Max(0, time - MaxHistorySeconds);
            double xMax = time > xMin ? time : xMin + 1;
            _chart.Plot.Axes.SetLimitsX(xMin, xMax);
            if (visible > 0) _chart.Plot.Axes.AutoScaleY();

            // 축 범위를 정한 뒤에 마커를 얹는다.
            // 세로선은 Y 범위가 없어서(NaN) 자동 스케일 계산에 끼면 축이 깨질 수 있다.
            foreach (double mark in marks)
            {
                var line = _chart.Plot.Add.VerticalLine(mark);
                line.LineColor = Colors.Gray.WithAlpha(0.45);
                line.LineWidth = 1;
                line.LinePattern = LinePattern.Dashed;
            }

            // 기본값이 LowerRight 라 가장 최근 데이터를 가린다. 왼쪽 아래로 옮긴다.
            _chart.Plot.Legend.Alignment = Alignment.LowerLeft;
            if (visible > 0) _chart.Plot.ShowLegend();

            _chart.Refresh();
        }

        public (double[] Time, double[] Raw, double[] Kalman, double[] Stabilized, double[] Drift) GetTrendData()
        {
            lock (_dataLock)
            {
                return (_timeData.ToArray(), _rawData.ToArray(), _kalmanData.ToArray(),
                        _stabilizedData.ToArray(), _driftData.ToArray());
            }
        }

        /// <summary>
        /// 필터를 이 시점부터 다시 적용한다. 그려진 데이터는 지우지 않는다.
        ///
        /// 칼만의 공분산·드리프트 적분과 안정화기의 앵커는 오래 돌수록 과거에 붙들려 있어서,
        /// 조건이 바뀌면(파라미터 변경, 전압 변동, 센서 재설치) 새 상태로 수렴하는 데 한참 걸린다.
        /// 이 함수는 그 내부 상태만 비워 다음 샘플부터 새로 수렴하게 만든다.
        ///
        /// 예전에는 여기서 시간축과 데이터 배열까지 전부 지워 그래프가 통째로 사라졌다.
        /// 측정 이력은 사용자가 계속 보고 싶어 하는 것이므로 남긴다.
        /// </summary>
        public void ResetFilters()
        {
            lock (_dataLock)
            {
                _kalmanFilter.Reset();
                _stabilizer.Reset();

                // 드리프트 적분값도 같이 비운다. 남겨 두면 새 칼만 상태에 옛 누적분이 더해져
                // 보상 출력이 계단처럼 튄다.
                _accumulatedDrift = 0.0;

                // 시간축(_stopwatch, _lastTime, _hasLastTime)은 건드리지 않는다.
                // 되돌리면 기존 점들과 새 점들의 x 가 겹쳐 그래프가 뒤엉킨다.

                if (_timeData.Count > 0)
                {
                    double now = _timeData[_timeData.Count - 1];
                    if (_resetMarks.Count == 0 || Math.Abs(_resetMarks[_resetMarks.Count - 1] - now) > 1e-9)
                        _resetMarks.Add(now);
                }
            }

            _dirty = true;
        }

        /// <summary>그려진 이력과 필터 상태를 모두 버리고 시간축까지 0 으로 되돌린다(측정 재시작용).</summary>
        public void ClearAll()
        {
            lock (_dataLock)
            {
                _timeData.Clear();
                _rawData.Clear();
                _kalmanData.Clear();
                _stabilizedData.Clear();
                _driftData.Clear();
                _resetMarks.Clear();

                _kalmanFilter.Reset();
                _stabilizer.Reset();

                _stopwatch.Restart();
                _lastTime = 0.0;
                _hasLastTime = false;
                _accumulatedDrift = 0.0;
                _lastKalmanValue = 0.0;
                _lastStabilizedValue = 0.0;
            }

            RunOnUi(() =>
            {
                _chart.Plot.Clear();
                _chart.Plot.Title("Voltage Chart");
                _chart.Plot.XLabel("Time (s)");
                _chart.Plot.YLabel("Voltage (kV)");
                _chart.Refresh();
            });
        }
    }
}
