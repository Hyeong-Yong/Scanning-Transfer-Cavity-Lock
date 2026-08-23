using OCTOVT_ETHERNET_IEC61850.ViewModel;
using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace OCTOVT_ETHERNET_IEC61850
{
    /// <summary>
    /// 필터/안정화 파라미터 조작 패널.
    ///
    /// 메인 화면에는 그래프만 남기기 위해 Notch / Kalman / Output Stabilizer 컨트롤을 여기로 뺐다.
    /// 모드리스로 띄우므로 그래프 반응을 보면서 값을 조정할 수 있다.
    ///
    /// 상태는 이 폼이 아니라 항상 매니저(AnalysisManager / TrendChartManager)가 들고 있다.
    /// 폼은 생성 시 매니저에서 현재값을 읽어 위젯에 채우고, 이후에는 위젯 -> 매니저 한 방향으로만 쓴다.
    /// 그래야 폼을 닫았다 열어도 화면과 실제 동작이 어긋나지 않는다.
    /// </summary>
    public partial class ControllerForm : Form
    {
        private readonly AnalysisManager _analysisManager;
        private readonly TrendChartManager _trendChartManager;

        /// <summary>초기값 주입 중에는 ValueChanged 콜백이 매니저를 되받아 쓰지 않게 막는다.</summary>
        private bool _loading;

        /// <summary>true 일 때만 실제로 닫힌다. 사용자가 X 를 눌러도 평소에는 숨기기만 한다.</summary>
        private bool _allowClose;

        public ControllerForm(AnalysisManager analysisManager, TrendChartManager trendChartManager)
        {
            _analysisManager = analysisManager ?? throw new ArgumentNullException(nameof(analysisManager));
            _trendChartManager = trendChartManager ?? throw new ArgumentNullException(nameof(trendChartManager));

            InitializeComponent();
            LoadFromManagers();
        }

        // ================= 초기값 주입 =================

        /// <summary>NumericUpDown 범위를 벗어난 값을 넣으면 예외가 난다. 항상 이 함수로 넣는다.</summary>
        private static void SetNum(NumericUpDown box, double value)
        {
            decimal v;
            try { v = (decimal)value; }
            catch (OverflowException) { v = box.Minimum; }

            if (v < box.Minimum) v = box.Minimum;
            if (v > box.Maximum) v = box.Maximum;
            box.Value = v;
        }

        private static void SetTrack(TrackBar bar, int value)
        {
            if (value < bar.Minimum) value = bar.Minimum;
            if (value > bar.Maximum) value = bar.Maximum;
            bar.Value = value;
        }

        private void LoadFromManagers()
        {
            _loading = true;
            try
            {
                // ---- Notch ----
                SetTrack(trkNotchQ, _analysisManager.LpfQvalue);
                lblNotchQValue.Text = trkNotchQ.Value.ToString();

                // ---- Kalman ----
                // 기본값 근거는 SignalFilter / TrendChartManager 주석 참고.
                // 정상상태 거동은 Qx/R, Qv/R 비율로만 결정된다.
                numQx.DecimalPlaces = 4;
                numQx.Increment = 0.0001m;
                numQx.Minimum = 0.0001m;
                numQx.Maximum = 100m;

                numQv.DecimalPlaces = 6;
                numQv.Increment = 0.005m;
                numQv.Minimum = 0.000001m;
                numQv.Maximum = 1m;

                numR.DecimalPlaces = 1;
                numR.Increment = 1.0m;
                numR.Minimum = 0.1m;
                numR.Maximum = 10000m;

                var kalman = _trendChartManager.GetKalmanParameters();
                SetNum(numQx, kalman.Qx);
                SetNum(numQv, kalman.Qv);
                SetNum(numR, kalman.R);

                // ---- Stabilizer ----
                // Hold band 가 스펙을 직접 보장한다: 출력 변동 폭(p-p)은 이 값의 2배를 넘지 않는다.
                //   0.100 -> p-p 0.200 %  (154 kV 기준 폭 308 V)
                numStabTrack.DecimalPlaces = 2;
                numStabTrack.Increment = 0.5m;
                numStabTrack.Minimum = 0.00m;
                numStabTrack.Maximum = 100m;

                numStabBand.DecimalPlaces = 3;
                numStabBand.Increment = 0.01m;
                numStabBand.Minimum = 0.000m;
                numStabBand.Maximum = 100m;

                numStabRelease.DecimalPlaces = 2;
                numStabRelease.Increment = 0.5m;
                numStabRelease.Minimum = 0.01m;
                numStabRelease.Maximum = 100m;

                // Raw 편차 되살리기 비율. 0 이면 순수 안정화 출력(기존과 동일).
                numStabRawWeight.DecimalPlaces = 2;
                numStabRawWeight.Increment = 0.5m;
                numStabRawWeight.Minimum = 0.00m;
                numStabRawWeight.Maximum = 100m;

                var stabilizer = _trendChartManager.Stabilizer;
                SetNum(numStabTrack, stabilizer.TrackingPercent);
                SetNum(numStabBand, stabilizer.MaxDeviationPercent);
                SetNum(numStabRelease, stabilizer.ReleasePercent);
                SetNum(numStabRawWeight, stabilizer.RawWeightPercent);
            }
            finally
            {
                _loading = false;
            }

            UpdateNotchButton();
            UpdateDriftButton();
            UpdateStabilizerButton();
            RefreshStabilizerStatus();
        }

        // ================= Notch =================
        private void UpdateNotchButton()
        {
            bool on = _analysisManager.IsNotchOn;
            btnNotch.Text = on ? "Notch ON" : "Notch OFF";
            btnNotch.BackColor = on ? Color.LightGreen : SystemColors.Control;
        }

        private void btnNotch_Click(object? sender, EventArgs e)
        {
            _analysisManager.IsNotchOn = !_analysisManager.IsNotchOn;
            UpdateNotchButton();
        }

        private void trkNotchQ_Scroll(object? sender, EventArgs e)
        {
            if (_loading) return;
            _analysisManager.LpfQvalue = trkNotchQ.Value;
            lblNotchQValue.Text = trkNotchQ.Value.ToString();
        }

        // ================= Kalman =================
        private void numKalmanParams_ValueChanged(object? sender, EventArgs e)
        {
            if (_loading) return;
            _trendChartManager.UpdateKalmanParameters(
                (double)numQx.Value, (double)numQv.Value, (double)numR.Value);
        }

        private void UpdateDriftButton()
        {
            bool on = _trendChartManager.IsDriftCompensationEnabled;
            btnToggleDrift.Text = on ? "Drift Compensated (Zero Fixed)" : "Drift Tracking (Raw)";
            btnToggleDrift.BackColor = on ? Color.LightGreen : SystemColors.Control;
        }

        private void btnToggleDrift_Click(object? sender, EventArgs e)
        {
            _trendChartManager.IsDriftCompensationEnabled = !_trendChartManager.IsDriftCompensationEnabled;
            UpdateDriftButton();
        }

        // ================= Stabilizer =================
        private void ApplyStabilizerParameters()
        {
            var stabilizer = _trendChartManager.Stabilizer;
            stabilizer.TrackingPercent = (double)numStabTrack.Value;
            stabilizer.MaxDeviationPercent = (double)numStabBand.Value;
            stabilizer.ReleasePercent = (double)numStabRelease.Value;
            stabilizer.RawWeightPercent = (double)numStabRawWeight.Value;
        }

        private void UpdateStabilizerButton()
        {
            bool on = _trendChartManager.IsStabilizerEnabled;
            btnStabilizer.Text = on ? "Stabilizer ON" : "Stabilizer OFF";
            btnStabilizer.BackColor = on ? Color.LightGreen : SystemColors.Control;
            btnStabRelock.Enabled = on;
        }

        /// <summary>
        /// 안정화기가 지금 무엇을 하고 있는지 반드시 보여 준다.
        /// 잠긴 상태의 표시값은 실제 측정과 벌어져 있을 수 있어서,
        /// 이 라벨이 없으면 운전원이 고정된 값을 실측으로 오해한다.
        ///
        /// 분석 스레드에서도 불릴 수 있으므로 스스로 UI 스레드로 넘긴다.
        /// </summary>
        public void RefreshStabilizerStatus()
        {
            if (IsDisposed) return;

            if (IsHandleCreated && InvokeRequired)
            {
                try { BeginInvoke(new Action(RefreshStabilizerStatus)); }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException ex) { Debug.WriteLine($"[Controller] {ex.Message}"); }
                return;
            }

            var stabilizer = _trendChartManager.Stabilizer;

            if (!_trendChartManager.IsStabilizerEnabled)
            {
                lblStabStatus.Text = "OFF - showing Kalman output as-is.";
                lblStabStatus.ForeColor = SystemColors.ControlText;
                return;
            }

            // Raw weight 를 켜면 밴드만으로는 변동 폭이 보장되지 않는다.
            // 사용자가 스펙(0.2% 등)을 잘못 믿지 않도록 문구를 바꿔 준다.
            string bandLine = numStabRawWeight.Value <= 0
                ? $"hold band ±{numStabBand.Value:F3}%  (p-p ≤ {(numStabBand.Value * 2m):F3}%)"
                : $"hold band ±{numStabBand.Value:F3}%  (p-p ≤ {(numStabBand.Value * 2m):F3}% + Raw p-p ×{(numStabRawWeight.Value / 100m):F3})";

            lblStabStatus.Text = stabilizer.DescribeStatus() + Environment.NewLine + bandLine;

            // 밴드 끝에 붙었다 = 표시값을 붙잡아 두느라 실측과 벌어지고 있다는 뜻.
            lblStabStatus.ForeColor = stabilizer.IsClamped
                ? Color.Firebrick
                : (stabilizer.IsLocked ? Color.DarkGreen : Color.DarkOrange);
        }

        private void btnStabilizer_Click(object? sender, EventArgs e)
        {
            _trendChartManager.SetStabilizerEnabled(!_trendChartManager.IsStabilizerEnabled);
            ApplyStabilizerParameters();
            UpdateStabilizerButton();
            RefreshStabilizerStatus();
            _trendChartManager.Redraw();
        }

        private void btnStabRelock_Click(object? sender, EventArgs e)
        {
            if (!_trendChartManager.IsStabilizerEnabled) return;

            // 사용자가 직접 누른 것이므로 정착 판정을 기다리지 않고 최근 값으로 즉시 잠근다.
            _trendChartManager.Stabilizer.LockNow();
            RefreshStabilizerStatus();
        }

        private void numStabilizerParams_ValueChanged(object? sender, EventArgs e)
        {
            if (_loading) return;
            ApplyStabilizerParameters();
            RefreshStabilizerStatus();
        }

        // ================= 창 수명 =================

        /// <summary>
        /// 사용자가 X 를 눌러도 폼을 파괴하지 않고 숨기기만 한다.
        /// 파괴해 버리면 다시 열 때마다 위젯을 새로 만들어야 하고,
        /// 그 사이 매니저 상태와 어긋날 여지가 생긴다.
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ClosedByUser?.Invoke();
                return;
            }
            base.OnFormClosing(e);
        }

        /// <summary>X 로 숨겨졌을 때 알린다. 메인 화면의 Controller 버튼 표시를 되돌리는 용도.</summary>
        public event Action? ClosedByUser;

        /// <summary>메인 화면 종료 시 호출한다. 이때만 실제로 닫힌다.</summary>
        public void ForceClose()
        {
            _allowClose = true;
            try { Close(); } catch (ObjectDisposedException) { }
        }
    }
}
