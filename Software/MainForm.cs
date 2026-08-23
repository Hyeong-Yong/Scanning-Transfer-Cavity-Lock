using System.Diagnostics;

namespace OCTOVT_ETHERNET_IEC61850
{
    public partial class MainForm : Form
    {
        // 현재 어떤 화면이 켜져 있는지 추적하는 변수
        private UserControl? _currentView;
        private readonly ucOvtView _ucOvtView;
        private readonly ucOctView _ucOctView;

        private const int MenuExpandedWidth = 300;
        private const int MenuCollapsedWidth = 100;

        private bool _menuExpanded;
        private int borderSize = 2;
        private Size formSize; // 최소화/복원 시 유지할 폼 크기

        public MainForm()
        {
            InitializeComponent();

            // 교정 화면은 사이드바 화면 전환이 아니라 OVT 화면의 [Calibration] 버튼으로
            // 독립 창(CalibForm)에서 띄운다. 화면을 갈아 끼우면 교정 중에 실측 파형을 볼 수 없다.
            _ucOvtView = new ucOvtView { Dock = DockStyle.Fill };
            _ucOctView = new ucOctView { Dock = DockStyle.Fill };

            InitializeViews();

            // 시작 시 메뉴를 접힌 상태로 두려면 false 로 바꾸면 된다.
            SetMenuExpanded(true);

            this.Padding = new Padding(borderSize);            // Border size
            this.BackColor = Color.FromArgb(98, 102, 244);     // Border color
        }

        private void InitializeViews()
        {
            panelMainView.Controls.Add(_ucOvtView);
            panelMainView.Controls.Add(_ucOctView);

            _ucOvtView.Visible = false;
            _ucOctView.Visible = false;

            ChangeView(_ucOvtView);
        }

        private void ChangeView(UserControl? newView)
        {
            if (newView == null || _currentView == newView) return;

            if (_currentView != null) _currentView.Visible = false;

            newView.Visible = true;
            _currentView = newView;
        }

        // ================= 메뉴 =================
        /// <summary>
        /// 메뉴 폭을 명시적인 상태 변수로 관리한다.
        /// 예전 구현은 현재 Width 를 기준으로 분기해서, 디자이너 폭(148)에서는
        /// 이름과 반대로 메뉴를 '펼치는' 동작을 했다.
        /// </summary>
        private void SetMenuExpanded(bool expanded)
        {
            _menuExpanded = expanded;

            panelMenu.Width = expanded ? MenuExpandedWidth : MenuCollapsedWidth;
            pictureBox1.Visible = expanded;
            btnMenu.Dock = expanded ? DockStyle.None : DockStyle.Top;

            foreach (Button menuButton in panelMenu.Controls.OfType<Button>())
            {
                if (expanded)
                {
                    // Tag 가 지정되지 않은 버튼이 추가되어도 NRE 가 나지 않게 한다.
                    menuButton.Text = "    " + (menuButton.Tag?.ToString() ?? string.Empty);
                    menuButton.ImageAlign = ContentAlignment.MiddleLeft;
                    menuButton.Padding = new Padding(10, 15, 15, 0);
                }
                else
                {
                    menuButton.Text = string.Empty;
                    menuButton.ImageAlign = ContentAlignment.MiddleCenter;
                    menuButton.Padding = new Padding(0);
                }
            }
        }

        private void CollapseMenu() => SetMenuExpanded(false);
        private void ToggleMenu() => SetMenuExpanded(!_menuExpanded);

        // ================= 폼 수명 주기 =================
        private void MainForm_Load(object? sender, EventArgs e) => formSize = this.ClientSize;

        private void btnClose_Click(object? sender, EventArgs e) => this.Close();

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            // X 버튼, Alt+F4, btnClose 등 어떤 경로로 닫히든 하드웨어와 타이머를 먼저 정리한다.
            // 정리하지 않으면 pcap 장치가 열린 채 남고, 살아 있는 타이머가
            // 이미 Dispose 된 컨트롤을 건드려 종료 도중에 프로세스가 죽는다.
            try { _ucOvtView?.ShutdownAll(); }
            catch (Exception ex) { Debug.WriteLine($"FormClosing OVT 정리 중 에러: {ex}"); }

            try { _ucOctView?.ShutdownAll(); }
            catch (Exception ex) { Debug.WriteLine($"FormClosing OCT 정리 중 에러: {ex}"); }
        }

        private void btnExit_Click(object? sender, EventArgs e) => this.Close();

        private void btnMenu_Click(object? sender, EventArgs e) => ToggleMenu();
        private void btnOvtView_Click(object? sender, EventArgs e) => ChangeView(_ucOvtView);
        private void btnOctView_Click(object? sender, EventArgs e) => ChangeView(_ucOctView);

        private void panelMainView_Paint(object? sender, PaintEventArgs e)
        {
        }
    }
}
