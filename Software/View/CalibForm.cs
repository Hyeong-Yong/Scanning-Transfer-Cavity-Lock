using System;
using System.Windows.Forms;

namespace OCTOVT_ETHERNET_IEC61850
{
    /// <summary>
    /// OVT 교정 화면을 담는 독립 창.
    ///
    /// 예전에는 사이드바로 화면을 통째로 갈아 끼웠는데, 교정 작업은 본질적으로
    /// "OVT 파형/추정 전압을 보면서 인가 전압을 입력하는" 일이라 화면이 바뀌면 실측을 볼 수 없었다.
    /// 모드리스 창으로 띄워 두 화면을 나란히 보게 한다.
    ///
    /// 실시간 진폭은 DataMessenger(static 이벤트)로 오므로, 이 창이 어느 화면 위에 떠 있든 그대로 받는다.
    /// ucOvtCalibView 는 VisibleChanged 에서 구독/해지하므로 창을 숨기면 구독도 자동으로 끊긴다.
    /// </summary>
    public partial class CalibForm : Form
    {
        /// <summary>true 일 때만 실제로 닫힌다. 사용자가 X 를 눌러도 평소에는 숨기기만 한다.</summary>
        private bool _allowClose;

        public CalibForm()
        {
            InitializeComponent();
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
