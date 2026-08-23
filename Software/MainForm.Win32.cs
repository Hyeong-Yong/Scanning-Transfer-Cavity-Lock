using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OCTOVT_ETHERNET_IEC61850
{
    public partial class MainForm 
    {
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private extern static bool ReleaseCapture();

        // 64비트에서 wParam/lParam 은 포인터 크기이므로 int 가 아니라 IntPtr 로 마샬링해야 한다.
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        private extern static IntPtr SendMessage(IntPtr hWnd, int wMsg, IntPtr wParam, IntPtr lParam);

        /// <summary>LPARAM 에 POINT 로 담긴 화면 좌표를 부호를 보존해 꺼낸다.</summary>
        private static Point LParamToScreenPoint(IntPtr lParam)
        {
            int packed = unchecked((int)lParam.ToInt64());
            // 다중 모니터에서는 좌표가 음수일 수 있으므로 반드시 short 로 부호 확장해야 한다.
            return new Point((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF));
        }

        private void panelTitleBar_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.Clicks == 2)
                {
                    ToggleMaximize();
                }
                else
                {
                    ReleaseCapture();
                    // WM_SYSCOMMAND(0x0112) + SC_MOVE|HTCAPTION(0xF012) : 타이틀바 드래그 이동
                    SendMessage(this.Handle, 0x0112, (IntPtr)0xF012, IntPtr.Zero);
                }
            }
        }

        private void panelTitleBar_MouseDoubleClick(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Clicks == 2)
            {
                ToggleMaximize();
            }
        }

        private void btnMaximize_Click(object? sender, EventArgs e) => ToggleMaximize();
        private void btnMinimize_Click(object? sender, EventArgs e)
        {
            // 최대화 상태에서 담아 두면 '이전 크기'가 최대화 크기로 덮여,
            // 나중에 복원할 때 창이 전체화면 크기로 돌아온다.
            if (this.WindowState == FormWindowState.Normal) formSize = this.ClientSize;
            this.WindowState = FormWindowState.Minimized;
        }
        private void MainForm_SizeChanged(object? sender, EventArgs e)
        {
            switch (this.WindowState)
            {
                case FormWindowState.Maximized:
                    this.Padding = new Padding(0, 12, 12, 0);
                    break;
                case FormWindowState.Normal:
                    if (this.Padding.Top != borderSize)
                        this.Padding = new Padding(borderSize);
                    break;
            }
        }

        private void ToggleMaximize()
        {
            if (this.WindowState == FormWindowState.Normal)
            {
                formSize = this.ClientSize;
                this.WindowState = FormWindowState.Maximized;
            }
            else
            {
                this.WindowState = FormWindowState.Normal;
                if (!formSize.IsEmpty) this.Size = formSize;   // 크기가 0으로 접히는 것 방지
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCCALCSIZE = 0x0083;
            const int WM_SYSCOMMAND = 0x0112;
            const int SC_MINIMIZE = 0xF020;
            const int SC_RESTORE = 0xF120;
            const int WM_NCHITTEST = 0x0084;
            const int resizeAreaSize = 10;

            const int HTCLIENT = 1;
            const int HTLEFT = 10;
            const int HTRIGHT = 11;
            const int HTTOP = 12;
            const int HTTOPLEFT = 13;
            const int HTTOPRIGHT = 14;
            const int HTBOTTOM = 15;
            const int HTBOTTOMLEFT = 16;
            const int HTBOTTOMRIGHT = 17;

            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (this.WindowState == FormWindowState.Normal)
                {
                    if (m.Result.ToInt64() == HTCLIENT)
                    {
                        Point screenPoint = LParamToScreenPoint(m.LParam);
                        Point clientPoint = this.PointToClient(screenPoint);

                        if (clientPoint.Y <= resizeAreaSize)
                        {
                            if (clientPoint.X <= resizeAreaSize) m.Result = (IntPtr)HTTOPLEFT;
                            else if (clientPoint.X < (this.Width - resizeAreaSize)) m.Result = (IntPtr)HTTOP;
                            else m.Result = (IntPtr)HTTOPRIGHT;
                        }
                        else if (clientPoint.Y <= (this.Height - resizeAreaSize))
                        {
                            if (clientPoint.X <= resizeAreaSize) m.Result = (IntPtr)HTLEFT;
                            else if (clientPoint.X > (this.Width - resizeAreaSize)) m.Result = (IntPtr)HTRIGHT;
                        }
                        else
                        {
                            if (clientPoint.X <= resizeAreaSize) m.Result = (IntPtr)HTBOTTOMLEFT;
                            else if (clientPoint.X < (this.Width - resizeAreaSize)) m.Result = (IntPtr)HTBOTTOM;
                            else m.Result = (IntPtr)HTBOTTOMRIGHT;
                        }
                    }
                }
                return;
            }

            if (m.Msg == WM_NCCALCSIZE && m.WParam.ToInt64() == 1) return;

            if (m.Msg == WM_SYSCOMMAND)
            {
                int wParam = unchecked((int)m.WParam.ToInt64()) & 0xFFF0;
                if (wParam == SC_MINIMIZE && this.WindowState == FormWindowState.Normal)
                    formSize = this.ClientSize;
            }
            base.WndProc(ref m);
        }
    }
}