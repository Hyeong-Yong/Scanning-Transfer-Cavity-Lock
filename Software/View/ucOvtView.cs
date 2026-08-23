using OCTOVT_ETHERNET_IEC61850.Algorithm;
using OCTOVT_ETHERNET_IEC61850.Model;
using OCTOVT_ETHERNET_IEC61850.Parameters;
using OCTOVT_ETHERNET_IEC61850.Utility;
using OCTOVT_ETHERNET_IEC61850.ViewModel;
using System.Diagnostics;

namespace OCTOVT_ETHERNET_IEC61850
{
    public partial class ucOvtView : UserControl
    {
        private const string InterfaceSettingKey = "SvInterfaceName";
        private const string DefaultInterfaceName = "이더넷 6";
        private const double NotchFrequencyHz = 120.0;

        public double CurrentAmplitude { get; private set; }

        private DataBufferManager _dataManager = null!;
        private AnalysisManager _analysisManager = null!;
        private SvEthernetSubscriber _svSubscriber = null!;
        private ChartManager _chartManager = null!;
        private TrendChartManager _trendChartManager = null!;

        /// <summary>
        /// Notch / Kalman / Stabilizer 조작 패널. 첫 클릭 때 한 번 만들고 이후에는 숨기기·보이기만 한다.
        /// 매번 새로 만들면 위젯 값과 매니저 상태를 계속 다시 맞춰야 해서 어긋날 여지가 생긴다.
        /// </summary>
        private ControllerForm? _controllerForm;

        /// <summary>
        /// 교정 화면 창. Controller 와 같은 방식으로 한 번만 만들고 숨기기·보이기만 한다.
        /// 실시간 진폭은 DataMessenger(static 이벤트)로 전달되므로 창이 떠 있기만 하면 값이 흐른다.
        /// </summary>
        private CalibForm? _calibForm;

        /// <summary>사인 피팅 결과 창. Controller / Calibration 과 같은 수명 정책이다.</summary>
        private FitResultForm? _fitResultForm;

        /// <summary>마지막으로 성공한 피팅 결과. Fit Result 창을 열 때 곧바로 채워 주기 위해 들고 있는다.</summary>
        private AnalysisResult _lastFitResult;
        private bool _hasFitResult;

        // 분석 결과는 사인 피팅 속도에 따라 몰려서 나온다.
        // 결과마다 BeginInvoke 를 걸면 UI 큐가 무한정 쌓여 화면이 몇 초씩 뒤처졌다가
        // 한꺼번에 쏟아진다. 항상 '가장 최근 것 하나'만 UI 로 보낸다.
        private readonly object _pendingLock = new object();
        private AnalysisResult _pendingResult;
        private double _pendingDisplayVoltage;
        private bool _pendingPosted;

        /// <summary>상태 표시줄에 피팅 거절 메시지를 띄워 둔 상태인가(성공하면 "Running" 으로 되돌린다).</summary>
        private bool _fitRejectedShown;

        /// <summary>마지막으로 Voltage 라벨에 쓴 값. Kn/Up 변경 시 오차만 다시 계산하는 데 쓴다.</summary>
        private double _lastDisplayedVoltage = double.NaN;

        private bool _initialized;
        private bool _loading;
        private bool _shuttingDown;

        // 실행 상태는 버튼 텍스트가 아니라 필드로 관리한다.
        // 텍스트를 상태 저장소로 쓰면 시작 실패 시 화면과 실제가 어긋난다.
        private bool _isRunMode;

        // 단발 / 평균 취득 상태
        private bool _acquireActive;
        private bool _acquireResumeRun;
        private int _avgTarget = 1;
        private readonly List<AnalysisResult> _avgResults = new List<AnalysisResult>();

        // 취득 세대 번호. 취소된 회차의 분석 결과가 뒤늦게 돌아와
        // 다음 취득의 평균에 섞여 들어가는 것을 막는다.
        private int _acquireGeneration;

        // 프레임 구성이 어긋났다는 경고는 Run 당 한 번만 오므로, 상태 라벨이 덮어써도
        // 사라지지 않도록 따로 붙잡아 둔다. Run 을 새로 시작할 때만 지운다.
        private string? _stickyWarning;

        /// <summary>한 회차(15360 샘플 ≈ 1초)가 이 시간 안에 안 들어오면 취득을 포기한다.</summary>
        private const int AcquireTimeoutMs = 10000;
        private readonly System.Windows.Forms.Timer _acquireWatchdog = new System.Windows.Forms.Timer();

        public ucOvtView()
        {
            InitializeComponent();

            // UI 스레드 타이머라 마샬링이 필요 없다.
            _acquireWatchdog.Interval = AcquireTimeoutMs;
            _acquireWatchdog.Tick += AcquireWatchdog_Tick;
        }

        // ================= 초기화 =================
        private void ucOvtView_Load(object? sender, EventArgs e)
        {
            if (_initialized) return;
            _initialized = true;
            _loading = true;

            try
            {
                this.Text = "OVT-OCT";

                // 1. 객체 생성
                // CM7 은 한 시점에 값 8개(0:IA 1:IB 2:IC 3:IN 4:VA 5:VB 6:VC 7:VN)를 실어 보낸다.
                // OVT 는 그중 VA,VB,VC,VN 을 버퍼에 담고, 그래프·사인피팅·교정은 VA 만 쓴다.
                // VB,VC,VN 은 지금은 쓰지 않고 나중을 위해 보관만 한다(GetAllChannelsSnapshot).
                _dataManager = new DataBufferManager(
                    SvFrameLayout.ValuesPerSample,
                    SvFrameLayout.OvtSlots,
                    SvFrameLayout.OvtPrimaryIndex);
                _analysisManager = new AnalysisManager(_dataManager, DataBufferManager.SamplingRate)
                {
                    NotchFrequencyHz = NotchFrequencyHz
                };
                _chartManager = new ChartManager(OvtPlot, _dataManager, _analysisManager, DataBufferManager.SamplingRate);
                _trendChartManager = new TrendChartManager(TrendPlot);
                _svSubscriber = new SvEthernetSubscriber();

                _chartManager.InitializeChart();
                _trendChartManager.InitializeChart();

                // 2. 이벤트 구독
                _svSubscriber.SamplesReceived += _dataManager.ProcessIncomingData;
                _svSubscriber.CaptureError += HandleCaptureError;
                _svSubscriber.OnChannelLayoutDetected += HandleChannelLayoutDetected;

                _dataManager.OnSamplingRateUpdated += HandleSamplingRateUpdated;
                _dataManager.OnSingleCaptureCompleted += HandleSingleCaptureCompleted;
                _dataManager.OnFrameMisaligned += HandleFrameMisaligned;

                _analysisManager.OnAnalysisCompleted += HandleAnalysisCompleted;

                // 3. UI 초기값 세팅 (숫자 입력값을 먼저 넣고 라디오를 마지막에 켠다)
                numUpDown_Min_Xvalue.DecimalPlaces = 2;
                numUpDown_Max_Xvalue.DecimalPlaces = 2;
                numUpDown_Min_Yvalue.DecimalPlaces = 2;
                numUpDown_Max_Yvalue.DecimalPlaces = 2;

                numUpDown_Max_Xvalue.Value = 1000;
                numUpDown_Min_Xvalue.Value = 0;
                numUpDown_Max_Yvalue.Value = 3300;
                numUpDown_Min_Yvalue.Value = 0;

                numUpDown_avgCount.Value = Math.Min(10, numUpDown_avgCount.Maximum);

                // Notch / Kalman / Stabilizer 파라미터는 Controller 창(ControllerForm)에서 조작한다.
                // 창을 한 번도 열지 않아도 동작이 정상이어야 하므로, 기본값은 위젯이 아니라
                // 매니저 쪽에 들어 있다.
                //   Kalman     : TrendChartManager 생성자 (Qx 0.0001 / Qv 0.02 / R 50)
                //   Stabilizer : ValueStabilizer 필드 초기값 (Tracking 2% / Band ±0.1% / Re-lock 5%)
                //   Notch      : AnalysisManager (IsNotchOn false / LpfQvalue 10)

                chkShowRaw.Checked = true;
                chkShowKalman.Checked = true;
                chkShowStabilized.Checked = true;
                ApplyTrendSeriesVisibility(redraw: false);

                // ---- Voltage Error (KS C IEC 60044-7 2.1.31) ----
                // Kn 은 하드웨어(변압기) 구성, Up 은 시험에서 인가하는 1차 전압.
                // 값은 설정 파일에 저장되므로 다시 켜도 유지된다.
                numRatedRatio.DecimalPlaces = 3;
                numRatedRatio.Increment = 1m;
                numRatedRatio.Minimum = 0.001m;
                numRatedRatio.Maximum = 1000000m;
                SetNumericValue(numRatedRatio, VoltageErrorParameters.RatedRatio);

                numPrimaryVoltage.DecimalPlaces = 3;
                numPrimaryVoltage.Increment = 1m;
                numPrimaryVoltage.Minimum = 0.001m;
                numPrimaryVoltage.Maximum = 1000000m;
                SetNumericValue(numPrimaryVoltage, VoltageErrorParameters.PrimaryVoltageKv);

                UpdateControllerButton();
                UpdateCalibrationButton();
                UpdateFitResultButton();
                WriteVoltageErrorLabel(double.NaN);

                PopulateInterfaceList();
                SetRunState(false);
                SetStatus("Idle");

                radioBtn_auto_X_axis.Checked = true;
                radioBtn_auto_Y_axis.Checked = true;
                HideXScaleControls();
                HideYScaleControls();
            }
            finally
            {
                _loading = false;
            }

            _chartManager.SetAutoX();
            _chartManager.SetAutoY();
        }

        // ================= 어댑터 선택 =================
        private void PopulateInterfaceList()
        {
            string configured = AppSettings.Get(InterfaceSettingKey, DefaultInterfaceName);

            cmbInterface.BeginUpdate();
            try
            {
                cmbInterface.Items.Clear();
                foreach (string name in SvEthernetSubscriber.GetAvailableInterfaces())
                    cmbInterface.Items.Add(name);
            }
            finally
            {
                cmbInterface.EndUpdate();
            }

            if (cmbInterface.Items.Count == 0)
            {
                // Npcap 미설치 등으로 목록을 못 얻은 경우에도 설정값은 보여 준다.
                cmbInterface.Items.Add(configured);
                cmbInterface.SelectedIndex = 0;
                return;
            }

            int index = -1;
            for (int i = 0; i < cmbInterface.Items.Count; i++)
            {
                if (string.Equals(cmbInterface.Items[i]?.ToString(), configured, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                for (int i = 0; i < cmbInterface.Items.Count; i++)
                {
                    string item = cmbInterface.Items[i]?.ToString() ?? string.Empty;
                    if (item.IndexOf(configured, StringComparison.OrdinalIgnoreCase) >= 0) { index = i; break; }
                }
            }

            cmbInterface.SelectedIndex = index >= 0 ? index : 0;
        }

        private void cmbInterface_DropDown(object? sender, EventArgs e)
        {
            if (_isRunMode || _acquireActive) return;

            string current = SelectedInterfaceName;
            PopulateInterfaceList();

            for (int i = 0; i < cmbInterface.Items.Count; i++)
            {
                if (string.Equals(cmbInterface.Items[i]?.ToString(), current, StringComparison.OrdinalIgnoreCase))
                {
                    cmbInterface.SelectedIndex = i;
                    break;
                }
            }
        }

        private string SelectedInterfaceName
        {
            get
            {
                string name = (cmbInterface.SelectedItem?.ToString() ?? cmbInterface.Text ?? string.Empty).Trim();
                return name.Length > 0 ? name : AppSettings.Get(InterfaceSettingKey, DefaultInterfaceName);
            }
        }

        // ================= 실행 / 정지 =================
        private void btnOvtRun_Click(object? sender, EventArgs e)
        {
            if (_shuttingDown) return;

            if (_acquireActive) CancelAcquire();

            if (!_isRunMode) StartRun();
            else StopRun();
        }

        private void StartRun()
        {
            // 새 측정은 빈 버퍼에서 시작한다. Reset 하지 않으면 직전 Run 의 데이터가
            // 최대 1초치(15360점 중 대부분) 남아 있어, 시작 직후 사인 피팅 10개 세그먼트 중
            // 9개가 이전 세션 파형으로 계산된다. 시간축도 이전 Run 에 이어서 올라간다.
            _dataManager.Reset();

            // 프레임 구성 경고는 Run 당 한 번 다시 판정되므로 여기서 지운다.
            _stickyWarning = null;
            SetStatus("Running");

            string nic = SelectedInterfaceName;
            try
            {
                _svSubscriber.Start(nic);
            }
            catch (Exception ex)
            {
                // 시작에 실패하면 아무것도 켜지 않고 상태를 원래대로 되돌린다.
                MessageBox.Show($"이더넷 시작 오류: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetRunState(false);
                return;
            }

            _trendChartManager.EnsureTimeBase();
            _dataManager.Start();
            _analysisManager.Start();
            _chartManager.Start();
            SetRunState(true);

            // 같은 어댑터를 OCT 화면도 쓰고 있으면 알려 준다.
            // 한쪽을 Stop 해도 다른 쪽 캡처는 살아 있다(SvCaptureHub 가 참조 카운팅).
            int shared = _svSubscriber.SharedSubscriberCount;
            if (shared > 1) SetStatus($"Running (adapter shared with {shared - 1} other view)");
        }

        private void StopRun()
        {
            _svSubscriber.Stop();
            _dataManager.Stop();
            _analysisManager.Stop();
            _chartManager.Stop();
            SetRunState(false);
        }

        private void SetRunState(bool running)
        {
            _isRunMode = running;
            btnOvtRun.Text = running ? "Stop" : "Run";
            cmbInterface.Enabled = !running && !_acquireActive;
        }

        // ================= 단발 / 평균 취득 =================
        private void BtnOvtAcquire_Click(object? sender, EventArgs e) => BeginAcquire(1);

        private void btnOvtAcquireAvg_Click(object? sender, EventArgs e) => BeginAcquire((int)numUpDown_avgCount.Value);

        private void BeginAcquire(int repeatCount)
        {
            if (_shuttingDown || _acquireActive || _dataManager.IsSingleCapture) return;
            if (repeatCount < 1) repeatCount = 1;

            _acquireResumeRun = _isRunMode;

            if (!_isRunMode)
            {
                try
                {
                    _svSubscriber.Start(SelectedInterfaceName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"장치 시작 실패: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _dataManager.Start();   // 샘플링 레이트 라벨도 함께 갱신되도록
            }

            _acquireActive = true;
            _acquireGeneration++;          // 이전 세대의 늦은 결과를 무효화
            _avgTarget = repeatCount;
            _avgResults.Clear();
            SetAcquireUiEnabled(false);

            SetStatus(repeatCount > 1 ? $"Capturing... (0/{repeatCount})" : "Capturing...");
            _dataManager.StartSingleCapture();
            _chartManager.Start();
            RestartWatchdog();
        }

        private void RestartWatchdog()
        {
            _acquireWatchdog.Stop();
            _acquireWatchdog.Start();
        }

        private void AcquireWatchdog_Tick(object? sender, EventArgs e)
        {
            _acquireWatchdog.Stop();
            if (!_acquireActive) return;

            // 잘못된 어댑터를 골랐거나 퍼블리셔가 꺼져 있으면 캡처 완료 이벤트가 영원히 오지 않는다.
            // 이 경우 UI 가 "Capturing..." 에서 멈춘 채 버튼이 잠기므로 스스로 빠져나온다.
            CancelAcquire();
            SetStatus("Capture Timeout (no SV data)");
            MessageBox.Show(
                $"{AcquireTimeoutMs / 1000}초 동안 SV 데이터가 들어오지 않아 취득을 중단했습니다.\n" +
                "네트워크 어댑터 선택과 퍼블리셔 상태를 확인해 주세요.",
                "취득 시간 초과", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void CancelAcquire()
        {
            if (!_acquireActive) return;

            _acquireActive = false;
            _acquireGeneration++;          // 취소 시점 이후 도착하는 결과는 버린다
            _acquireWatchdog.Stop();
            _avgResults.Clear();
            _dataManager.CancelSingleCapture();

            // BeginAcquire 가 켠 것은 반드시 여기서도 되돌려야 한다.
            // (되돌리지 않으면 pcap 장치가 열린 채 남고 버튼은 "Run" 을 표시한다)
            if (!_acquireResumeRun)
            {
                _svSubscriber.Stop();
                _dataManager.Stop();
                _chartManager.Stop();
            }

            SetAcquireUiEnabled(true);
            SetStatus("Capture Cancelled");
        }

        private void SetAcquireUiEnabled(bool enabled)
        {
            BtnOvtAcquire.Enabled = enabled;
            btnOvtAcquireAvg.Enabled = enabled;
            numUpDown_avgCount.Enabled = enabled;
            cmbInterface.Enabled = enabled && !_isRunMode;
        }

        /// <summary>단발 캡처 완료. 캡처 스레드에서 호출되므로 여기서 분석하면 안 된다.</summary>
        private void HandleSingleCaptureCompleted(float[] capturedData)
        {
            if (_shuttingDown) return;

            int generation = _acquireGeneration;

            // 사인 피팅은 수백 ms 가 걸린다. 캡처 스레드에서 돌리면 그동안 패킷이 유실된다.
            Task.Run(() =>
            {
                AnalysisResult result;
                try
                {
                    result = _analysisManager.Analyze(capturedData);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[Acquire] {ex}");
                    result = new AnalysisResult { Success = false };
                }

                RunOnUi(() => OnAcquireResult(result, capturedData, generation));
            });
        }

        private void OnAcquireResult(AnalysisResult result, float[] capturedData, int generation)
        {
            if (_shuttingDown || !_acquireActive) return;

            // 취소 후 다시 시작한 취득에 이전 회차의 결과가 섞이면
            // 다른 인가 전압에서 잰 진폭이 평균에 들어가 교정이 오염된다.
            if (generation != _acquireGeneration) return;

            if (!result.Success)
            {
                // 이미 성공한 회차가 있으면 그것들로 부분 평균을 내 준다.
                // (한 회차 실패로 앞선 수십 초를 통째로 버리지 않도록)
                if (_avgResults.Count > 0)
                {
                    FinishAcquire(capturedData, AverageResults(_avgResults), partial: true);
                }
                else
                {
                    FinishAcquire(capturedData, null, partial: false);
                    MessageBox.Show("신호가 사인파가 아닙니다.", "분석 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            _avgResults.Add(result);

            if (_avgResults.Count < _avgTarget)
            {
                SetStatus($"Capturing... ({_avgResults.Count}/{_avgTarget})");
                _dataManager.StartSingleCapture();   // 다음 회차
                RestartWatchdog();
                return;
            }

            FinishAcquire(capturedData, AverageResults(_avgResults), partial: false);
        }

        private void FinishAcquire(float[] capturedData, AnalysisResult? averaged, bool partial)
        {
            int completed = _avgResults.Count;
            int target = _avgTarget;

            _acquireActive = false;
            _acquireWatchdog.Stop();
            SetAcquireUiEnabled(true);

            if (!_acquireResumeRun)
            {
                // 취득만을 위해 켰던 캡처를 원래대로 되돌린다.
                _svSubscriber.Stop();
                _dataManager.Stop();
                _chartManager.Stop();
                _chartManager.UpdateStaticChart(capturedData);
            }
            // Run 중이었다면 실시간 갱신을 그대로 유지한다.
            // (예전에는 무조건 차트를 멈춰서 버튼은 Stop 인데 화면만 정지했다)

            if (!averaged.HasValue)
            {
                SetStatus("Capture Failed");
                return;
            }

            AnalysisResult final = averaged.Value;
            ApplyAnalysisToLabels(final, updateTrend: false);

            // 취득값을 교정 화면으로도 보낸다.
            // 이걸 하지 않으면 교정 테이블의 "포인트 추가" 가 예전 실시간 값을 집어넣는다.
            CurrentAmplitude = final.Amplitude;
            DataMessenger.BroadcastAmplitude(final.Amplitude);

            if (target > 1)
            {
                // Run 중이면 200ms 뒤 루틴 분석이 위 라벨들을 덮어쓴다.
                // 평균 결과 자체는 여기에 숫자로 남겨 둔다.
                string tag = partial ? $"{completed}/{target} runs, partial" : $"{completed} runs";
                SetStatus($"Avg({tag}): {(final.Amplitude * 1000):F4} mV");
            }
            else
            {
                SetStatus(_acquireResumeRun ? "Capture Complete" : "Capture Complete (Static View)");
            }
        }

        private static AnalysisResult AverageResults(IReadOnlyList<AnalysisResult> results)
        {
            if (results == null || results.Count == 0) return new AnalysisResult { Success = false };

            var sum = new AnalysisResult { Success = true };
            foreach (var r in results)
            {
                sum.Amplitude += r.Amplitude;
                sum.DcOffset += r.DcOffset;
                sum.Frequency += r.Frequency;
                sum.Rmse += r.Rmse;
                sum.EstimatedVoltage += r.EstimatedVoltage;
            }

            int n = results.Count;
            sum.Amplitude /= n;
            sum.DcOffset /= n;
            sum.Frequency /= n;
            sum.Rmse /= n;
            sum.EstimatedVoltage /= n;
            return sum;
        }

        // ================= 백그라운드 이벤트 핸들러 =================
        /// <summary>UI 스레드에서 실행한다. 실제로 실행/예약됐으면 true.</summary>
        private bool RunOnUi(Action action)
        {
            if (action == null) return false;
            try
            {
                if (IsDisposed || _shuttingDown || !IsHandleCreated) return false;
                if (InvokeRequired) BeginInvoke(action);
                else action();
                return true;
            }
            catch (ObjectDisposedException) { /* 종료 중 */ }
            catch (InvalidOperationException ex) { Debug.WriteLine($"[UI] {ex.Message}"); }
            return false;
        }

        private void HandleSamplingRateUpdated(int rate)
        {
            RunOnUi(() => lbl_SampleRate.Text = $"Sampling Rate: {rate:N0} Hz");
        }

        private void HandleCaptureError(string message)
        {
            RunOnUi(() => SetStatus($"Capture error: {message}"));
        }

        /// <summary>
        /// 상태 라벨은 반드시 이 함수로만 쓴다.
        /// 붙잡아 둔 경고(_stickyWarning)가 있으면 어떤 메시지를 쓰든 앞에 함께 남긴다.
        ///
        /// 이 화면의 경고는 Run 당 한 번만 발생하는데, 그 뒤에 "Capturing..." 같은 메시지가
        /// 곧바로 덮어써 버리면 사용자는 VA 대신 엉뚱한 채널의 진폭을 교정표에 넣게 된다.
        /// </summary>
        private void SetStatus(string? text)
        {
            string body = text ?? string.Empty;

            if (_stickyWarning != null)
            {
                lbl_countState.Text = body.Length > 0 ? $"{_stickyWarning} | {body}" : _stickyWarning;
                lbl_countState.ForeColor = System.Drawing.Color.Firebrick;
            }
            else
            {
                lbl_countState.Text = body;
                lbl_countState.ForeColor = SystemColors.ControlText;
            }
        }

        private void SetStickyWarning(string? warning)
        {
            _stickyWarning = warning;
            SetStatus(warning == null ? "Idle" : null);
        }

        /// <summary>
        /// 한 시점의 값 개수가 가정한 8과 다르면 VA 슬롯(4번)에서 엉뚱한 채널을 읽게 된다.
        /// 값 개수가 8의 약수/배수면 길이 검사(%)로는 절대 잡히지 않으므로 여기서 확인한다.
        ///
        /// 이때 슬롯 4에서 나오는 것은 대개 IA 같은 멀쩡한 60Hz 사인이라 피팅도 수렴한다.
        /// 즉 화면상으로는 아무 문제가 없어 보이므로 경고를 고정해 두지 않으면
        /// 전류 진폭이 전압 교정계수로 그대로 들어간다.
        /// </summary>
        private void HandleChannelLayoutDetected(int channels)
        {
            if (channels == SvFrameLayout.ValuesPerSample) return;

            RunOnUi(() => SetStickyWarning(
                $"⚠ stream has {channels} vals/sample, OVT assumes {SvFrameLayout.ValuesPerSample} — VA reading is wrong"));
        }

        private void HandleFrameMisaligned(int frameLength)
        {
            // 프레임 값 개수가 보폭의 배수가 아니면 슬롯 선택이 프레임마다 어긋난다.
            // 펌웨어의 데이터셋 구성이 바뀌었다는 뜻이므로 조용히 넘기지 않는다.
            RunOnUi(() => SetStickyWarning(
                $"⚠ frame {frameLength} vals not divisible by {SvFrameLayout.ValuesPerSample}"));
        }

        /// <summary>
        /// 분석 스레드에서 호출된다.
        ///
        /// 필터·트렌드 반영은 여기서(=측정 시점에) 끝낸다. UI 스레드를 기다렸다가 하면
        /// 큐가 밀린 만큼 시간축이 뭉개지고 칼만 dt 가 0 에 가까워져 필터까지 망가진다.
        /// UI 로는 '최신 결과 하나'만 넘긴다.
        /// </summary>
        private void HandleAnalysisCompleted(AnalysisResult result)
        {
            if (_shuttingDown) return;

            double displayVoltage = result.EstimatedVoltage;

            if (result.Success)
            {
                CurrentAmplitude = result.Amplitude;
                DataMessenger.BroadcastAmplitude(result.Amplitude);

                if (OvtCalibParameters.Current.IsCalibrated && _isRunMode && _trendChartManager != null)
                    displayVoltage = _trendChartManager.UpdateChart(result.EstimatedVoltage);
            }

            bool post;
            lock (_pendingLock)
            {
                _pendingResult = result;
                _pendingDisplayVoltage = displayVoltage;
                post = !_pendingPosted;
                _pendingPosted = true;
            }

            // 게시에 실패했으면(핸들 없음 등) 플래그를 되돌린다.
            // 그대로 두면 다시는 게시하지 않아 라벨이 영구히 얼어붙는다.
            if (post && !RunOnUi(FlushPendingAnalysis))
            {
                lock (_pendingLock) { _pendingPosted = false; }
            }
        }

        /// <summary>UI 스레드에서 가장 최근 분석 결과 하나만 화면에 반영한다.</summary>
        private void FlushPendingAnalysis()
        {
            AnalysisResult result;
            double displayVoltage;
            lock (_pendingLock)
            {
                result = _pendingResult;
                displayVoltage = _pendingDisplayVoltage;
                _pendingPosted = false;
            }

            if (_shuttingDown) return;

            // 피팅이 거절되면 라벨도 차트도 갱신되지 않는다. 그대로 두면 '프로그램이 멈춘 것'과
            // 구분이 안 되므로 이유를 상태 표시줄에 남긴다.
            // (진폭이 잡음 대비 너무 작을 때 주로 발생한다)
            if (!result.Success)
            {
                if (_isRunMode && !_acquireActive)
                {
                    SetStatus(result.Reason ?? "fit rejected");
                    _fitRejectedShown = true;
                }
                _fitResultForm?.UpdateValues(result);
                return;
            }

            if (_fitRejectedShown)
            {
                _fitRejectedShown = false;
                if (_isRunMode && !_acquireActive) SetStatus("Running");
            }

            WriteAnalysisLabels(result, displayVoltage);
            _controllerForm?.RefreshStabilizerStatus();
        }

        /// <summary>
        /// 단발/평균 취득 결과를 화면에 반영한다.
        /// 트렌드 차트는 건드리지 않는다(같은 시점에 점이 두 번 찍히는 것을 막는다).
        /// </summary>
        private void ApplyAnalysisToLabels(AnalysisResult result, bool updateTrend)
        {
            if (_shuttingDown) return;

            double displayVoltage = result.EstimatedVoltage;
            if (updateTrend && _isRunMode && _trendChartManager != null)
            {
                displayVoltage = _trendChartManager.UpdateChart(result.EstimatedVoltage);
                _controllerForm?.RefreshStabilizerStatus();
            }

            WriteAnalysisLabels(result, displayVoltage);
        }

        /// <summary>라벨만 쓴다. 반드시 UI 스레드에서 호출한다.</summary>
        private void WriteAnalysisLabels(AnalysisResult result, double displayVoltage)
        {
            // 피팅 상세(AC/DC/주파수/RMSE)는 Fit Result 창에서만 보여 준다.
            // 마지막 값은 여기서 들고 있다가 창을 열 때 채워 준다.
            _lastFitResult = result;
            _hasFitResult = true;
            _fitResultForm?.UpdateValues(result);

            // 교정이 풀렸는데 라벨을 그냥 두면 옛 값이 계속 살아 있는 것처럼 보인다.
            bool calibrated = OvtCalibParameters.Current.IsCalibrated;
            lbl_EstimatedVoltage.Text = calibrated
                ? $"Voltage : {displayVoltage:F4} [kV]"
                : "Voltage : --- (not calibrated)";

            _lastDisplayedVoltage = calibrated ? displayVoltage : double.NaN;
            WriteVoltageErrorLabel(_lastDisplayedVoltage);
        }

        /// <summary>
        /// KS C IEC 60044-7 (2.1.31) 정상 상태 조건의 전압 오차를 표시한다.
        ///
        ///     전압 오차 [%] = (Kn x Us - Up) / Up x 100
        ///       Kn = 정격 변압비, Up = 실제 1차 전압 [kV], Us = 측정한 2차 전압 [kV]
        ///
        /// Us 로는 '화면에 표시 중인 값'을 쓴다. 안정화기가 값을 붙잡고 있으면 오차도 같이 붙잡히는데,
        /// 그게 맞다 - 읽어서 기록하는 숫자와 오차가 서로 다른 값을 가리키면 안 된다.
        /// </summary>
        private void WriteVoltageErrorLabel(double secondaryVoltageKv)
        {
            double? error = VoltageErrorParameters.TryComputeErrorPercent(secondaryVoltageKv);

            if (error == null)
            {
                lblVoltageError.Text = "Voltage Error : --- [%]";
                lblVoltageError.ForeColor = SystemColors.GrayText;
                return;
            }

            double kn = VoltageErrorParameters.RatedRatio;
            double up = VoltageErrorParameters.PrimaryVoltageKv;

            lblVoltageError.Text =
                $"Voltage Error : {error.Value:+0.000;-0.000;0.000} [%]   (Kn {kn:G6} / Up {up:G6} kV)";
            lblVoltageError.ForeColor = SystemColors.ControlText;
        }

        // ================= 트렌드 표시 계열 =================
        private void ApplyTrendSeriesVisibility(bool redraw)
        {
            if (_trendChartManager == null) return;

            _trendChartManager.ShowRaw = chkShowRaw.Checked;
            _trendChartManager.ShowKalman = chkShowKalman.Checked;
            _trendChartManager.ShowStabilized = chkShowStabilized.Checked;

            if (redraw) _trendChartManager.Redraw();
        }

        private void chkTrendSeries_CheckedChanged(object? sender, EventArgs e)
        {
            if (_loading) return;
            ApplyTrendSeriesVisibility(redraw: true);
        }

        // ================= UI 컨트롤 이벤트 =================
        private void radioBtn_ScaleMaxMin_X_CheckedChanged(object? sender, EventArgs e)
        {
            if (_chartManager == null) return;

            if (radioBtn_auto_X_axis.Checked)
            {
                HideXScaleControls();
                _chartManager.SetAutoX();
            }
            else if (radioBtn_manual_X_axis.Checked)
            {
                ShowXScaleControls();
                _chartManager.SetManualX((double)numUpDown_Min_Xvalue.Value, (double)numUpDown_Max_Xvalue.Value);
            }
        }

        private void radioBtn_ScaleMaxMin_Y_CheckedChanged(object? sender, EventArgs e)
        {
            if (_chartManager == null) return;

            if (radioBtn_auto_Y_axis.Checked)
            {
                HideYScaleControls();
                _chartManager.SetAutoY();
            }
            else if (radioBtn_manual_Y_axis.Checked)
            {
                ShowYScaleControls();
                _chartManager.SetManualY((double)numUpDown_Min_Yvalue.Value, (double)numUpDown_Max_Yvalue.Value);
            }
        }

        private void numUpDown_RangeValueXY_ValueChanged(object? sender, EventArgs e)
        {
            if (_loading || _chartManager == null) return;
            if (sender is not NumericUpDown number) return;

            // Auto 모드에서 값이 바뀌었다고 몰래 Manual 로 넘어가지 않도록 한다.
            if (number.Name.Contains("Xvalue"))
            {
                if (!radioBtn_manual_X_axis.Checked) return;
                _chartManager.SetManualX((double)numUpDown_Min_Xvalue.Value, (double)numUpDown_Max_Xvalue.Value);
            }
            else if (number.Name.Contains("Yvalue"))
            {
                if (!radioBtn_manual_Y_axis.Checked) return;
                _chartManager.SetManualY((double)numUpDown_Min_Yvalue.Value, (double)numUpDown_Max_Yvalue.Value);
            }
        }

        /// <summary>
        /// 그려진 트렌드는 그대로 두고, 칼만·안정화기 내부 상태만 비워 이 시점부터 다시 적용한다.
        /// 그래프에는 재적용 지점이 세로 점선으로 남는다.
        /// </summary>
        private void btnClearData_Click(object? sender, EventArgs e)
        {
            _trendChartManager?.ResetFilters();
            _controllerForm?.RefreshStabilizerStatus();
        }

        /// <summary>
        /// 그려진 이력을 통째로 버리고 시간축까지 0 으로 되돌린다.
        /// 필터 상태도 같이 초기화되므로 '처음 측정을 시작한 것과 같은' 상태가 된다.
        /// </summary>
        private void btnClearChart_Click(object? sender, EventArgs e)
        {
            _trendChartManager?.ClearAll();
            _trendChartManager?.EnsureTimeBase();
            _controllerForm?.RefreshStabilizerStatus();
        }

        // ================= Controller 창 =================

        /// <summary>
        /// Controller 창을 토글한다. 창은 처음 눌렀을 때 한 번만 만들고, 그 뒤로는 숨기기·보이기만 한다.
        /// 소유자를 메인 폼으로 지정해 두면 메인 창 뒤로 사라져 길을 잃지 않는다
        /// (TopMost 와 달리 다른 프로그램 위로는 뜨지 않는다).
        /// </summary>
        private void btnController_Click(object? sender, EventArgs e)
        {
            if (_shuttingDown || _trendChartManager == null || _analysisManager == null) return;

            if (_controllerForm == null || _controllerForm.IsDisposed)
            {
                _controllerForm = new ControllerForm(_analysisManager, _trendChartManager);
                _controllerForm.ClosedByUser += UpdateControllerButton;
                PlaceControllerBesideMainForm(_controllerForm);
            }

            if (_controllerForm.Visible)
            {
                _controllerForm.Hide();
            }
            else
            {
                Form? owner = FindForm();
                if (owner != null) _controllerForm.Show(owner);
                else _controllerForm.Show();
                _controllerForm.Activate();
            }

            UpdateControllerButton();
        }

        /// <summary>메인 창 오른쪽에 붙여 띄운다. 화면 밖으로 나가면 안쪽으로 당긴다.</summary>
        private void PlaceControllerBesideMainForm(ControllerForm form)
        {
            Form? owner = FindForm();
            if (owner == null) return;

            var screen = Screen.FromControl(owner).WorkingArea;
            int x = owner.Right + 8;
            int y = owner.Top;

            if (x + form.Width > screen.Right) x = Math.Max(screen.Left, screen.Right - form.Width);
            if (y + form.Height > screen.Bottom) y = Math.Max(screen.Top, screen.Bottom - form.Height);

            form.Location = new Point(x, y);
        }

        /// <summary>NumericUpDown 범위를 벗어난 값을 넣으면 예외가 난다. 항상 이 함수로 넣는다.</summary>
        private static void SetNumericValue(NumericUpDown box, double value)
        {
            decimal v;
            try { v = (decimal)value; }
            catch (OverflowException) { v = box.Minimum; }

            if (v < box.Minimum) v = box.Minimum;
            if (v > box.Maximum) v = box.Maximum;
            box.Value = v;
        }

        /// <summary>
        /// Kn / Up 을 바꾸면 즉시 반영하고 설정 파일에도 저장한다.
        /// 저장 실패는 조용히 넘긴다 - 이번 실행에는 이미 적용됐고,
        /// 매번 대화상자를 띄우면 값을 조금씩 돌려 보는 작업이 불가능해진다.
        /// </summary>
        private void numVoltageErrorParams_ValueChanged(object? sender, EventArgs e)
        {
            if (_loading) return;

            VoltageErrorParameters.RatedRatio = (double)numRatedRatio.Value;
            VoltageErrorParameters.PrimaryVoltageKv = (double)numPrimaryVoltage.Value;

            if (!VoltageErrorParameters.TrySave(out string error))
                Debug.WriteLine($"[VoltageError] 저장 실패: {error}");

            // 다음 측정을 기다리지 않고 오차만 다시 계산한다.
            WriteVoltageErrorLabel(_lastDisplayedVoltage);
        }

        // ================= Fit Result 창 =================
        private void btnFitResult_Click(object? sender, EventArgs e)
        {
            if (_shuttingDown) return;

            if (_fitResultForm == null || _fitResultForm.IsDisposed)
            {
                _fitResultForm = new FitResultForm();
                _fitResultForm.ClosedByUser += UpdateFitResultButton;
                PlaceFormOnOwnerScreen(_fitResultForm, cascade: 80);
            }

            if (_fitResultForm.Visible)
            {
                _fitResultForm.Hide();
            }
            else
            {
                // 창을 여는 순간 마지막 값이 보이게 한다(다음 분석까지 빈 화면이 아니게).
                if (_hasFitResult) _fitResultForm.UpdateValues(_lastFitResult);

                Form? owner = FindForm();
                if (owner != null) _fitResultForm.Show(owner);
                else _fitResultForm.Show();
                _fitResultForm.Activate();
            }

            UpdateFitResultButton();
        }

        private void UpdateFitResultButton()
        {
            bool open = _fitResultForm != null && !_fitResultForm.IsDisposed && _fitResultForm.Visible;
            btnFitResult.Text = open ? "Fit Result ▲" : "Fit Result";
            btnFitResult.BackColor = open ? Color.LightSteelBlue : SystemColors.Control;
        }

        private void UpdateControllerButton()
        {
            bool open = _controllerForm != null && !_controllerForm.IsDisposed && _controllerForm.Visible;
            btnController.Text = open ? "Controller ▲" : "Controller";
            btnController.BackColor = open ? Color.LightSteelBlue : SystemColors.Control;
        }

        // ================= 교정 창 =================

        /// <summary>
        /// 교정 화면을 독립 창으로 토글한다. Controller 와 동일한 수명 정책이다
        /// (한 번만 생성, X 로는 숨기기만, 종료 시에만 실제로 닫음).
        /// </summary>
        private void btnCalibration_Click(object? sender, EventArgs e)
        {
            if (_shuttingDown) return;

            if (_calibForm == null || _calibForm.IsDisposed)
            {
                _calibForm = new CalibForm();
                _calibForm.ClosedByUser += UpdateCalibrationButton;
                PlaceFormOnOwnerScreen(_calibForm, cascade: 40);
            }

            if (_calibForm.Visible)
            {
                _calibForm.Hide();
            }
            else
            {
                Form? owner = FindForm();
                if (owner != null) _calibForm.Show(owner);
                else _calibForm.Show();
                _calibForm.Activate();
            }

            UpdateCalibrationButton();
        }

        private void UpdateCalibrationButton()
        {
            bool open = _calibForm != null && !_calibForm.IsDisposed && _calibForm.Visible;
            btnCalibration.Text = open ? "Calibration ▲" : "Calibration";
            btnCalibration.BackColor = open ? Color.LightSteelBlue : SystemColors.Control;
        }

        /// <summary>메인 창 위에 살짝 어긋나게 띄운다. 화면 밖으로 나가면 안쪽으로 당긴다.</summary>
        private void PlaceFormOnOwnerScreen(Form form, int cascade)
        {
            Form? owner = FindForm();
            if (owner == null) return;

            var screen = Screen.FromControl(owner).WorkingArea;
            int x = owner.Left + cascade;
            int y = owner.Top + cascade;

            if (x + form.Width > screen.Right) x = Math.Max(screen.Left, screen.Right - form.Width);
            if (y + form.Height > screen.Bottom) y = Math.Max(screen.Top, screen.Bottom - form.Height);

            form.Location = new Point(Math.Max(screen.Left, x), Math.Max(screen.Top, y));
        }

        private void HideXScaleControls() { numUpDown_Min_Xvalue.Hide(); numUpDown_Max_Xvalue.Hide(); lbl_manualMinXaxis.Hide(); lbl_manualMaxXaxis.Hide(); }
        private void ShowXScaleControls() { numUpDown_Min_Xvalue.Show(); numUpDown_Max_Xvalue.Show(); lbl_manualMinXaxis.Show(); lbl_manualMaxXaxis.Show(); }
        private void HideYScaleControls() { numUpDown_Min_Yvalue.Hide(); numUpDown_Max_Yvalue.Hide(); lbl_manualMinYaxis.Hide(); lbl_manualMaxYaxis.Hide(); }
        private void ShowYScaleControls() { numUpDown_Min_Yvalue.Show(); numUpDown_Max_Yvalue.Show(); lbl_manualMinYaxis.Show(); lbl_manualMaxYaxis.Show(); }

        // ================= CSV 저장 =================
        private void btn_saveVoltageChartCsv_Click(object? sender, EventArgs e)
        {
            if (_trendChartManager == null) return;

            var data = _trendChartManager.GetTrendData();
            if (data.Time.Length == 0)
            {
                MessageBox.Show("저장할 트렌드 데이터가 없습니다.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv",
                FileName = $"VoltageTrend_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (sfd.ShowDialog() != DialogResult.OK) return;

            bool success = CsvConverter.ExportVoltageTrendToOrigin(
                sfd.FileName, data.Time, data.Raw, data.Kalman, data.Stabilized, data.Drift);

            if (success) MessageBox.Show("Voltage Trend 저장 성공! (Origin 호환)", "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else MessageBox.Show("저장에 실패했습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void btn_saveWaveformCsv_Click(object? sender, EventArgs e)
        {
            if (_dataManager == null) return;

            // 유효 구간만 가져온다. 예전에는 버퍼 전체를 덤프해서
            // 아직 채워지지 않은 뒷부분이 0 으로 저장되고 그 구간에 필터 링잉이 생겼다.
            var snapshot = _dataManager.GetSnapshot(DataBufferManager.MaxPoints);
            if (snapshot.count == 0 || snapshot.xData == null || snapshot.yData == null)
            {
                MessageBox.Show("저장할 파형 데이터가 없습니다.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv",
                FileName = $"Waveform_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (sfd.ShowDialog() != DialogResult.OK) return;

            int count = snapshot.count;
            double[] timeArray = snapshot.xData;
            double[] rawArray = new double[count];
            for (int i = 0; i < count; i++) rawArray[i] = snapshot.yData[i];

            double[] filteredArray;
            try
            {
                double q = _analysisManager != null && _analysisManager.LpfQvalue > 0
                    ? _analysisManager.LpfQvalue
                    : 10.0;

                filteredArray = SignalFilter.ApplyNotchZeroPhase(
                    rawArray, DataBufferManager.SamplingRate, NotchFrequencyHz, q);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SaveWaveform] {ex}");
                filteredArray = rawArray;
            }

            bool success = CsvConverter.ExportWaveformToOrigin(sfd.FileName, timeArray, rawArray, filteredArray);

            if (success) MessageBox.Show("Waveform 저장 성공! (Origin 호환)", "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else MessageBox.Show("저장에 실패했습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // ================= 종료 정리 =================
        /// <summary>
        /// 폼이 닫힐 때 반드시 호출한다.
        /// 정리하지 않으면 pcap 장치가 열린 채 남고, 살아 있는 타이머가
        /// 이미 Dispose 된 컨트롤을 건드려 종료 중에 프로세스가 죽는다.
        /// </summary>
        public void ShutdownAll()
        {
            if (_shuttingDown) return;
            _shuttingDown = true;

            try
            {
                if (_controllerForm != null)
                {
                    _controllerForm.ClosedByUser -= UpdateControllerButton;
                    _controllerForm.ForceClose();
                    _controllerForm.Dispose();
                    _controllerForm = null;
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex); }

            try
            {
                if (_fitResultForm != null)
                {
                    _fitResultForm.ClosedByUser -= UpdateFitResultButton;
                    _fitResultForm.ForceClose();
                    _fitResultForm.Dispose();
                    _fitResultForm = null;
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex); }

            try
            {
                if (_calibForm != null)
                {
                    _calibForm.ClosedByUser -= UpdateCalibrationButton;
                    _calibForm.ForceClose();
                    _calibForm.Dispose();
                    _calibForm = null;
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex); }

            try { _acquireWatchdog.Stop(); _acquireWatchdog.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _chartManager?.Stop(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _trendChartManager?.Stop(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _analysisManager?.Stop(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _dataManager?.Stop(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _svSubscriber?.Stop(); } catch (Exception ex) { Debug.WriteLine(ex); }

            try
            {
                if (_svSubscriber != null)
                {
                    if (_dataManager != null) _svSubscriber.SamplesReceived -= _dataManager.ProcessIncomingData;
                    _svSubscriber.CaptureError -= HandleCaptureError;
                    _svSubscriber.OnChannelLayoutDetected -= HandleChannelLayoutDetected;
                }
                if (_dataManager != null)
                {
                    _dataManager.OnSamplingRateUpdated -= HandleSamplingRateUpdated;
                    _dataManager.OnSingleCaptureCompleted -= HandleSingleCaptureCompleted;
                    _dataManager.OnFrameMisaligned -= HandleFrameMisaligned;
                }
                if (_analysisManager != null) _analysisManager.OnAnalysisCompleted -= HandleAnalysisCompleted;
            }
            catch (Exception ex) { Debug.WriteLine(ex); }

            try { _chartManager?.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _analysisManager?.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _dataManager?.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            try { _svSubscriber?.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
        }
    }
}
