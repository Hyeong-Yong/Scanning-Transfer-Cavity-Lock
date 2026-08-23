using OCTOVT_ETHERNET_IEC61850.Model;
using OCTOVT_ETHERNET_IEC61850.Utility;
using OCTOVT_ETHERNET_IEC61850.ViewModel;
using ScottPlot;
using System.Diagnostics;

namespace OCTOVT_ETHERNET_IEC61850
{
    /// <summary>
    /// OCT 3상 raw 파형 화면.
    /// OVT 화면과 달리 신호처리(노치/사인피팅/칼만)를 전혀 하지 않고 raw 값만 표시·저장한다.
    ///
    /// 버퍼에는 IA,IB,IC,IN 네 채널을 담고 그래프와 CSV 는 IA,IB,IC 만 다룬다.
    /// IN 은 지금은 쓰지 않지만 나중을 위해 계속 채워 둔다(GetSnapshot 의 4번째 채널).
    /// </summary>
    public partial class ucOctView : UserControl
    {
        private const string InterfaceSettingKey = "SvInterfaceName";
        private const string DefaultInterfaceName = "이더넷 6";

        /// <summary>
        /// 채널당 샘플링 레이트. TIM15 TRGO 주기(200MHz / 13020)에서 나온 값이며
        /// 명목값 15360 이 아니라 15360.983 Hz 이다. 근거는 DataBufferManager 주석 참고.
        /// </summary>
        private const double DefaultSamplingRate = DataBufferManager.SamplingRate;

        /// <summary>
        /// 한 시점에 실려 오는 값의 개수(디인터리브 보폭)와 구독할 APPID.
        /// 펌웨어가 고정해 놓은 값이라 화면에서 바꿀 이유가 없어 상수로 둔다.
        /// 실제 스트림이 이와 다르면 경고만 띄운다(HandleChannelLayoutDetected).
        /// </summary>
        private const int ValuesPerSample = SvFrameLayout.ValuesPerSample;
        private const ushort TargetAppId = SvEthernetSubscriber.DefaultAppId;

        /// <summary>OCT 버퍼가 담는 채널 수(IA,IB,IC,IN = 4). 그래프는 앞의 3개만 그린다.</summary>
        private static readonly int BufferedChannelCount = SvFrameLayout.OctSlots.Length;

        private const int AcquireTimeoutMs = 10000;

        private MultiChannelBufferManager _dataManager = null!;
        private MultiChannelChartManager _chartManager = null!;
        private SvEthernetSubscriber _svSubscriber = null!;

        private readonly List<ChannelDisplay> _channels = new List<ChannelDisplay>();

        private bool _initialized;
        private bool _loading;
        private bool _shuttingDown;
        private bool _isRunMode;

        private bool _acquireActive;
        private bool _acquireResumeRun;

        // 단발 캡처 결과를 붙잡아 둔다. 정지 화면 상태에서는 체크박스를 눌러도
        // 실시간 버퍼가 아니라 이 데이터를 다시 그리고, CSV 도 이 데이터를 저장한다.
        private float[][]? _lastCapture;
        private bool _staticMode;

        // 취소된 회차의 결과가 뒤늦게 도착해 다음 취득을 끝내 버리는 것을 막는다.
        private int _acquireGeneration;

        // 채널 구성이 어긋났다는 경고는 Run 당 한 번만 오므로, 상태 라벨이 덮어써도
        // 사라지지 않도록 따로 붙잡아 둔다.
        private string? _stickyWarning;

        private readonly System.Windows.Forms.Timer _acquireWatchdog = new System.Windows.Forms.Timer();

        public ucOctView()
        {
            InitializeComponent();

            _acquireWatchdog.Interval = AcquireTimeoutMs;
            _acquireWatchdog.Tick += AcquireWatchdog_Tick;
        }

        // ================= 초기화 =================
        private void ucOctView_Load(object? sender, EventArgs e)
        {
            if (_initialized) return;
            _initialized = true;
            _loading = true;

            try
            {
                // 표시 채널 정의.
                // SourceIndex 는 '버퍼가 담고 있는 채널 배열'의 인덱스다(프레임 슬롯 번호가 아니다).
                // OCT 버퍼는 슬롯 0..3 = IA,IB,IC,IN 을 담으므로 버퍼 인덱스도 0,1,2,3 이 되고
                // 그래프에는 그중 앞의 셋(IA,IB,IC)만 그린다. IN 은 담아만 둔다.
                _channels.Add(new ChannelDisplay { Name = SvFrameLayout.OctNames[0], Color = Colors.Red, SourceIndex = 0 });
                _channels.Add(new ChannelDisplay { Name = SvFrameLayout.OctNames[1], Color = Colors.Green, SourceIndex = 1 });
                _channels.Add(new ChannelDisplay { Name = SvFrameLayout.OctNames[2], Color = Colors.Blue, SourceIndex = 2 });

                // 버퍼 채널(IA,IB,IC,IN) 중 어느 것을 그릴지 고른다. 기본은 앞의 셋.
                int maxBufferIndex = Math.Max(0, BufferedChannelCount - 1);
                numChIA.Minimum = 0; numChIA.Maximum = maxBufferIndex; numChIA.Value = 0;
                numChIB.Minimum = 0; numChIB.Maximum = maxBufferIndex; numChIB.Value = 1;
                numChIC.Minimum = 0; numChIC.Maximum = maxBufferIndex; numChIC.Value = 2;

                chkIA.Checked = true;
                chkIB.Checked = true;
                chkIC.Checked = true;

                // 시간(초)과 raw 값은 범위가 넓으므로 기본 0~100 을 먼저 넓혀 둔다.
                foreach (var n in new[] { numUpDown_Min_Xvalue, numUpDown_Max_Xvalue,
                                          numUpDown_Min_Yvalue, numUpDown_Max_Yvalue })
                {
                    n.Minimum = -1000000m;
                    n.Maximum = 1000000m;
                }

                numUpDown_Min_Xvalue.DecimalPlaces = 4;
                numUpDown_Max_Xvalue.DecimalPlaces = 4;
                numUpDown_Min_Yvalue.DecimalPlaces = 2;
                numUpDown_Max_Yvalue.DecimalPlaces = 2;

                numUpDown_Min_Xvalue.Value = 0;
                numUpDown_Max_Xvalue.Value = 1;
                numUpDown_Min_Yvalue.Value = -100;
                numUpDown_Max_Yvalue.Value = 100;

                BuildPipeline();

                PopulateInterfaceList();
                SetRunState(false);
                SetStatus("Idle");
                lbl_SampleRate.Text = "Sampling Rate: - Hz";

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

        /// <summary>
        /// 버퍼·차트·구독기를 만든다.
        ///
        /// 예전에는 화면에서 보폭을 바꿀 수 있어서 이걸 다시 부르는 경로가 있었다.
        /// 보폭과 APPID 가 상수가 된 지금은 Load 에서 한 번만 부른다.
        /// </summary>
        private void BuildPipeline()
        {
            TearDownPipeline();

            // 보폭 8 로 훑으면서 OCT 슬롯(IA,IB,IC,IN)만 담는다.
            _dataManager = new MultiChannelBufferManager(
                ValuesPerSample, SvFrameLayout.OctSlots, DefaultSamplingRate);
            _chartManager = new MultiChannelChartManager(OctPlot, _dataManager, _channels);
            _svSubscriber = new SvEthernetSubscriber { TargetAppId = TargetAppId };

            _chartManager.InitializeChart("OCT 3-Phase Raw Waveform", "Current (raw)");

            _svSubscriber.SamplesReceived += _dataManager.ProcessIncomingData;
            _svSubscriber.CaptureError += HandleCaptureError;
            _svSubscriber.OnChannelLayoutDetected += HandleChannelLayoutDetected;

            _dataManager.OnSamplingRateUpdated += HandleSamplingRateUpdated;
            _dataManager.OnSingleCaptureCompleted += HandleSingleCaptureCompleted;
            _dataManager.OnFrameMisaligned += HandleFrameMisaligned;
        }

        private void TearDownPipeline()
        {
            if (_svSubscriber != null)
            {
                // 구독을 먼저 끊고 정지한다. 순서를 반대로 하면 Stop() 이 이미 진행 중인
                // 패킷 콜백을 기다려 주지 않아, 곧 Dispose 될 버퍼로 데이터가 들어올 수 있다.
                if (_dataManager != null) _svSubscriber.SamplesReceived -= _dataManager.ProcessIncomingData;
                _svSubscriber.CaptureError -= HandleCaptureError;
                _svSubscriber.OnChannelLayoutDetected -= HandleChannelLayoutDetected;
                try { _svSubscriber.Stop(); } catch (Exception ex) { Debug.WriteLine(ex); }
                try { _svSubscriber.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            }

            if (_dataManager != null)
            {
                _dataManager.OnSamplingRateUpdated -= HandleSamplingRateUpdated;
                _dataManager.OnSingleCaptureCompleted -= HandleSingleCaptureCompleted;
                _dataManager.OnFrameMisaligned -= HandleFrameMisaligned;
                try { _dataManager.Stop(); _dataManager.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            }

            if (_chartManager != null)
            {
                try { _chartManager.Stop(); _chartManager.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            }
        }

        // ================= 어댑터 =================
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
            finally { cmbInterface.EndUpdate(); }

            if (cmbInterface.Items.Count == 0)
            {
                cmbInterface.Items.Add(configured);
                cmbInterface.SelectedIndex = 0;
                return;
            }

            int index = -1;
            for (int i = 0; i < cmbInterface.Items.Count; i++)
            {
                if (string.Equals(cmbInterface.Items[i]?.ToString(), configured, StringComparison.OrdinalIgnoreCase))
                { index = i; break; }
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
                { cmbInterface.SelectedIndex = i; break; }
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

        // ================= Run / Stop =================
        private void btnOctRun_Click(object? sender, EventArgs e)
        {
            if (_shuttingDown) return;
            if (_acquireActive) CancelAcquire();

            if (!_isRunMode) StartRun();
            else StopRun();
        }

        private void StartRun()
        {
            _staticMode = false;
            _lastCapture = null;
            _stickyWarning = null;   // 새 측정이므로 경고도 다시 판정된다

            // 측정을 새로 시작하면 시간축도 0 부터 다시 센다.
            // (시간축이 누적 샘플 수 기반이라 Reset 하지 않으면 이전 Run 에 이어서 올라간다)
            _dataManager.Reset();
            SetStatus("Running");

            try
            {
                _svSubscriber.Start(SelectedInterfaceName);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이더넷 시작 오류: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetRunState(false);
                return;
            }

            _dataManager.Start();
            _chartManager.Start();
            SetRunState(true);

            // 같은 어댑터를 OVT 화면도 쓰고 있으면 알려 준다.
            int shared = _svSubscriber.SharedSubscriberCount;
            if (shared > 1) SetStatus($"Running (adapter shared with {shared - 1} other view)");
        }

        private void StopRun()
        {
            _svSubscriber.Stop();
            _dataManager.Stop();
            _chartManager.Stop();
            SetRunState(false);
        }

        private void SetRunState(bool running)
        {
            _isRunMode = running;
            btnOctRun.Text = running ? "Stop" : "Run";
            cmbInterface.Enabled = !running && !_acquireActive;
        }

        // ================= Acquire =================
        private void btnOctAcquire_Click(object? sender, EventArgs e)
        {
            if (_shuttingDown || _acquireActive || _dataManager.IsSingleCapture) return;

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
                _dataManager.Start();
            }

            _acquireActive = true;
            _acquireGeneration++;
            SetAcquireUiEnabled(false);
            SetStatus("Capturing...");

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

            CancelAcquire();
            SetStatus("Capture Timeout");
            MessageBox.Show(
                $"{AcquireTimeoutMs / 1000}초 안에 {MultiChannelBufferManager.MaxPoints}개 샘플이 채워지지 않아 취득을 중단했습니다.\n\n" +
                "· 데이터가 아예 안 들어온다면 어댑터 선택과 APPID 를 확인해 주세요.\n" +
                "· 파형은 보이는데 시간이 모자란다면 실제 샘플레이트가 예상보다 낮은 것이니\n" +
                "  Sampling Rate 표시를 확인해 주세요.",
                "취득 시간 초과", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void CancelAcquire()
        {
            if (!_acquireActive) return;

            _acquireActive = false;
            _acquireGeneration++;
            _acquireWatchdog.Stop();
            _dataManager.CancelSingleCapture();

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
            btnOctAcquire.Enabled = enabled;
            cmbInterface.Enabled = enabled && !_isRunMode;
        }

        private void HandleSingleCaptureCompleted(float[][] capturedData)
        {
            if (_shuttingDown) return;

            int generation = _acquireGeneration;
            RunOnUi(() => FinishAcquire(capturedData, generation));
        }

        private void FinishAcquire(float[][] capturedData, int generation)
        {
            if (_shuttingDown || !_acquireActive) return;
            if (generation != _acquireGeneration) return;   // 취소된 회차의 늦은 결과

            _acquireActive = false;
            _acquireWatchdog.Stop();
            SetAcquireUiEnabled(true);

            // 캡처 결과를 보관해 두고 항상 정지 화면으로 보여 준다.
            // OCT 는 분석 결과가 없으므로 "얼어붙은 파형" 자체가 Acquire 의 결과물이다.
            _lastCapture = capturedData;
            _staticMode = true;

            _chartManager.Stop();
            _chartManager.DrawStatic(capturedData);

            if (!_acquireResumeRun)
            {
                _svSubscriber.Stop();
                _dataManager.Stop();
                SetStatus("Capture Complete (Static View)");
            }
            else
            {
                // Run 은 계속 수집 중이지만 화면만 정지시켰다는 것을 분명히 알린다.
                SetStatus("Static View (Run still capturing)");
            }
        }

        // ================= 백그라운드 → UI =================
        private void RunOnUi(Action action)
        {
            if (action == null) return;
            try
            {
                if (IsDisposed || _shuttingDown || !IsHandleCreated) return;
                if (InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException ex) { Debug.WriteLine($"[OctUI] {ex.Message}"); }
        }

        private void HandleSamplingRateUpdated(int rate)
            => RunOnUi(() => lbl_SampleRate.Text = $"Sampling Rate: {rate:N0} Hz");

        private void HandleCaptureError(string message)
            => RunOnUi(() => SetStatus($"Capture error: {message}"));

        /// <summary>
        /// 실제 스트림의 한 시점 값 개수가 가정한 8과 다르면 IA~IN 자리에서 엉뚱한 채널을 읽게 된다.
        /// 값 개수가 8의 약수/배수면 길이 검사(%)로는 절대 잡히지 않으므로 여기서 확인한다.
        ///
        /// 보폭이 상수가 된 뒤로는 파이프라인을 자동으로 갈아엎지 않고 경고만 띄운다.
        /// 펌웨어가 바뀌었다는 뜻이므로 사람이 판단할 일이다.
        /// </summary>
        private void HandleChannelLayoutDetected(int channels)
        {
            if (channels == ValuesPerSample) return;

            RunOnUi(() => SetStickyWarning(
                $"⚠ stream has {channels} vals/sample, OCT assumes {ValuesPerSample} — channel mapping is wrong"));
        }

        /// <summary>
        /// 상태 라벨은 반드시 이 함수로만 쓴다.
        /// 붙잡아 둔 경고(_stickyWarning)가 있으면 어떤 메시지를 쓰든 앞에 함께 남긴다.
        /// lbl_countState.Text 에 직접 쓰면 Run 당 한 번뿐인 경고가 다음 메시지에 지워진다.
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

        private void HandleFrameMisaligned(int frameLength)
        {
            // 프레임 길이가 보폭의 배수가 아니면 슬롯이 프레임마다 회전해
            // IA 자리에 IB 파형이 그려진다. 조용히 넘어가면 안 되는 상태다.
            RunOnUi(() =>
            {
                // 이 경고는 Run 당 한 번만 발생한다. 다른 메시지에 지워지지 않도록 고정해 둔다.
                SetStickyWarning($"⚠ frame {frameLength} vals not divisible by {ValuesPerSample}");
            });
        }

        // ================= 채널 표시 =================
        private void RedrawCurrentView()
        {
            if (_chartManager == null) return;

            // 정지 화면 상태에서는 실시간 버퍼가 아니라 캡처된 데이터를 다시 그린다.
            if (_staticMode && _lastCapture != null) _chartManager.DrawStatic(_lastCapture);
            else _chartManager.RedrawNow();
        }

        private void chkChannel_CheckedChanged(object? sender, EventArgs e)
        {
            if (_loading || _chartManager == null) return;

            _channels[0].Visible = chkIA.Checked;
            _channels[1].Visible = chkIB.Checked;
            _channels[2].Visible = chkIC.Checked;

            RedrawCurrentView();
        }

        private void numChannelIndex_ValueChanged(object? sender, EventArgs e)
        {
            if (_loading || _chartManager == null) return;

            _channels[0].SourceIndex = (int)numChIA.Value;
            _channels[1].SourceIndex = (int)numChIB.Value;
            _channels[2].SourceIndex = (int)numChIC.Value;

            WarnIfSlotOutOfRange();
            RedrawCurrentView();
        }

        /// <summary>
        /// 표시 인덱스가 버퍼 채널 수를 벗어나거나 서로 겹치면
        /// 그래프와 CSV 가 조용히 틀린 채널을 보여 주므로 알려 준다.
        ///
        /// 스피너 Maximum 이 채널 수에 맞춰 clamp 되므로 '범위 밖'은 실제로는 거의 안 나오지만,
        /// clamp 자체가 두 채널을 같은 버퍼 인덱스로 몰아넣는다(IC 스피너가 1 로 잘리면
        /// IC 트레이스에 IB 파형이 그려진다). 그래서 겹침도 함께 본다.
        /// </summary>
        private void WarnIfSlotOutOfRange()
        {
            int ch = _dataManager?.ChannelCount ?? BufferedChannelCount;

            var offenders = _channels.Where(c => c.SourceIndex < 0 || c.SourceIndex >= ch).Select(c => c.Name).ToList();
            if (offenders.Count > 0)
            {
                SetStatus($"⚠ channel index out of range: {string.Join(", ", offenders)} (0..{ch - 1})");
                return;
            }

            var duplicated = _channels.GroupBy(c => c.SourceIndex)
                                      .Where(g => g.Count() > 1)
                                      .Select(g => string.Join("=", g.Select(c => c.Name)))
                                      .ToList();
            if (duplicated.Count > 0)
                SetStatus($"⚠ same buffer channel used twice: {string.Join(", ", duplicated)} — traces are not distinct");
            else
                SetStatus("Idle");
        }

        // ================= 축 스케일 =================
        private void radioBtn_ScaleMaxMin_X_CheckedChanged(object? sender, EventArgs e)
        {
            if (_chartManager == null) return;

            if (radioBtn_auto_X_axis.Checked) { HideXScaleControls(); _chartManager.SetAutoX(); }
            else if (radioBtn_manual_X_axis.Checked)
            {
                ShowXScaleControls();
                _chartManager.SetManualX((double)numUpDown_Min_Xvalue.Value, (double)numUpDown_Max_Xvalue.Value);
            }
        }

        private void radioBtn_ScaleMaxMin_Y_CheckedChanged(object? sender, EventArgs e)
        {
            if (_chartManager == null) return;

            if (radioBtn_auto_Y_axis.Checked) { HideYScaleControls(); _chartManager.SetAutoY(); }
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

        private void ReapplyAxisSettings()
        {
            if (_chartManager == null) return;

            if (radioBtn_manual_X_axis.Checked)
                _chartManager.SetManualX((double)numUpDown_Min_Xvalue.Value, (double)numUpDown_Max_Xvalue.Value);
            else
                _chartManager.SetAutoX();

            if (radioBtn_manual_Y_axis.Checked)
                _chartManager.SetManualY((double)numUpDown_Min_Yvalue.Value, (double)numUpDown_Max_Yvalue.Value);
            else
                _chartManager.SetAutoY();
        }

        private void HideXScaleControls() { numUpDown_Min_Xvalue.Hide(); numUpDown_Max_Xvalue.Hide(); lbl_manualMinXaxis.Hide(); lbl_manualMaxXaxis.Hide(); }
        private void ShowXScaleControls() { numUpDown_Min_Xvalue.Show(); numUpDown_Max_Xvalue.Show(); lbl_manualMinXaxis.Show(); lbl_manualMaxXaxis.Show(); }
        private void HideYScaleControls() { numUpDown_Min_Yvalue.Hide(); numUpDown_Max_Yvalue.Hide(); lbl_manualMinYaxis.Hide(); lbl_manualMaxYaxis.Hide(); }
        private void ShowYScaleControls() { numUpDown_Min_Yvalue.Show(); numUpDown_Max_Yvalue.Show(); lbl_manualMinYaxis.Show(); lbl_manualMaxYaxis.Show(); }

        // ================= CSV =================
        private void btn_saveOctCsv_Click(object? sender, EventArgs e)
        {
            if (_dataManager == null) return;

            // 정지 화면이면 화면에 보이는 그 데이터를 저장한다(실시간 버퍼가 아니라).
            double[]? xData;
            float[][]? yData;
            int count;

            if (_staticMode && _lastCapture != null && _lastCapture.Length > 0)
            {
                yData = _lastCapture;
                count = _lastCapture[0].Length;
                double dt = 1.0 / _dataManager.SamplingRate;
                xData = new double[count];
                for (int i = 0; i < count; i++) xData[i] = i * dt;
            }
            else
            {
                var snapshot = _dataManager.GetSnapshot(MultiChannelBufferManager.MaxPoints);
                xData = snapshot.xData;
                yData = snapshot.yData;
                count = snapshot.count;
            }

            if (count == 0 || xData == null || yData == null)
            {
                MessageBox.Show("저장할 데이터가 없습니다.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv",
                FileName = $"OCT_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;

            var names = new List<string>();
            var columns = new List<double[]>();

            // 화면 표시 여부와 무관하게 IA/IB/IC 를 모두 저장한다(IN 은 버퍼에만 둔다).
            var skipped = new List<string>();
            foreach (var ch in _channels)
            {
                if (ch.SourceIndex < 0 || ch.SourceIndex >= yData.Length) { skipped.Add(ch.Name); continue; }

                float[] src = yData[ch.SourceIndex];
                int n = Math.Min(count, src.Length);
                var col = new double[n];
                for (int i = 0; i < n; i++) col[i] = src[i];

                names.Add(ch.Name);
                columns.Add(col);
            }

            if (skipped.Count > 0)
            {
                MessageBox.Show($"채널 인덱스가 범위를 벗어나 저장에서 빠지는 채널이 있습니다: {string.Join(", ", skipped)}",
                    "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            if (columns.Count == 0)
            {
                MessageBox.Show("저장할 채널이 없습니다. 채널 인덱스를 확인해 주세요.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool success = CsvConverter.ExportChannelsToOrigin(sfd.FileName, xData, names, columns, "raw");

            if (success) MessageBox.Show("OCT 데이터 저장 성공! (Origin 호환)", "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else MessageBox.Show("저장에 실패했습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // ================= 종료 =================
        public void ShutdownAll()
        {
            if (_shuttingDown) return;
            _shuttingDown = true;

            try { _acquireWatchdog.Stop(); _acquireWatchdog.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex); }
            TearDownPipeline();
        }
    }
}
