using OCTOVT_ETHERNET_IEC61850.ViewModel;
using System;
using System.Windows.Forms;

namespace OCTOVT_ETHERNET_IEC61850
{
    /// <summary>
    /// 사인 피팅 결과를 보여 주는 독립 창.
    ///
    /// 메인 화면에는 그래프와 전압/오차만 남기기 위해 분리했다.
    /// 값 갱신은 UpdateValues 로만 들어오고, 창이 닫혀 있어도 메인 화면이 마지막 값을 들고 있어서
    /// 다시 열면 곧바로 현재 값이 보인다.
    /// </summary>
    public partial class FitResultForm : Form
    {
        /// <summary>true 일 때만 실제로 닫힌다. 사용자가 X 를 눌러도 평소에는 숨기기만 한다.</summary>
        private bool _allowClose;

        public FitResultForm()
        {
            InitializeComponent();
            Clear();
        }

        /// <summary>값이 없는 상태로 되돌린다.</summary>
        public void Clear()
        {
            lblAcValue.Text = "---";
            lblDcValue.Text = "---";
            lblFreqValue.Text = "---";
            lblRmseValue.Text = "---";
            lblSegmentsValue.Text = "---";
            lblState.Text = "no data";
            lblState.ForeColor = SystemColors.GrayText;
        }

        /// <summary>
        /// 피팅 결과를 반영한다. 분석 스레드에서 불릴 수 있으므로 스스로 UI 스레드로 넘긴다.
        /// </summary>
        public void UpdateValues(AnalysisResult result)
        {
            if (IsDisposed) return;

            if (IsHandleCreated && InvokeRequired)
            {
                try { BeginInvoke(new Action<AnalysisResult>(UpdateValues), result); }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
                return;
            }

            if (!result.Success)
            {
                // 거절된 결과는 값을 덮어쓰지 않는다. 마지막으로 성공한 값을 그대로 두고 상태만 바꾼다.
                lblState.Text = result.Reason ?? "fit rejected";
                lblState.ForeColor = Color.Firebrick;
                return;
            }

            lblAcValue.Text = $"{(result.Amplitude * 1000):F4} mV";
            lblDcValue.Text = $"{result.DcOffset:F4} V";
            lblFreqValue.Text = $"{result.Frequency:F4} Hz";
            lblRmseValue.Text = $"{(result.Rmse * 1000):F6} mV";
            lblSegmentsValue.Text = result.TotalSegments > 0
                ? $"{result.AcceptedSegments} / {result.TotalSegments}"
                : "---";

            lblState.Text = "converged";
            lblState.ForeColor = Color.DarkGreen;
        }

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

        /// <summary>X 로 숨겨졌을 때 알린다. 메인 화면 버튼 표시를 되돌리는 용도.</summary>
        public event Action? ClosedByUser;

        /// <summary>메인 화면 종료 시 호출한다. 이때만 실제로 닫힌다.</summary>
        public void ForceClose()
        {
            _allowClose = true;
            try { Close(); } catch (ObjectDisposedException) { }
        }
    }
}
