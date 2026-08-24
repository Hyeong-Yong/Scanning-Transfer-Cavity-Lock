namespace StclMonitor
{
    partial class MainForm
    {
        /// <summary>Container for the two Windows Forms timers.</summary>
        private System.ComponentModel.IContainer components = null!;

        // ------------------------------------------------------------------ root
        private System.Windows.Forms.TableLayoutPanel tlpRoot = null!;
        private System.Windows.Forms.Timer timerChart = null!;
        private System.Windows.Forms.Timer timerReadout = null!;

        // ------------------------------------------------------------ column 1: system
        private System.Windows.Forms.GroupBox grpSystem = null!;
        private System.Windows.Forms.TableLayoutPanel tlpSystem = null!;
        private System.Windows.Forms.Label lblIp = null!;
        private System.Windows.Forms.TextBox txtIp = null!;
        private System.Windows.Forms.Label lblPort = null!;
        private System.Windows.Forms.NumericUpDown numPort = null!;
        private System.Windows.Forms.Button btnConnect = null!;
        private System.Windows.Forms.Panel pnlConnLed = null!;
        private System.Windows.Forms.Button btnStream = null!;
        private System.Windows.Forms.Button btnLock = null!;
        private System.Windows.Forms.Panel pnlLockLed = null!;
        private System.Windows.Forms.Label lblAdcBits = null!;
        private System.Windows.Forms.ComboBox cmbAdcBits = null!;
        private System.Windows.Forms.Button btnApplyAdcBits = null!;
        private System.Windows.Forms.Label lblRxCount = null!;
        private System.Windows.Forms.Label lblScanRate = null!;
        private System.Windows.Forms.CheckBox chkCsvLog = null!;
        private System.Windows.Forms.Label lblCsvPath = null!;
        private System.Windows.Forms.GroupBox grpError = null!;
        private System.Windows.Forms.TableLayoutPanel tlpError = null!;
        private System.Windows.Forms.Panel pnlErrLed = null!;
        private System.Windows.Forms.Label lblErrCode = null!;
        private System.Windows.Forms.TextBox txtErrLog = null!;
        private System.Windows.Forms.Button btnClearErrors = null!;

        // ------------------------------------------------------------ column 2: modify
        private System.Windows.Forms.GroupBox grpModify = null!;
        private System.Windows.Forms.TableLayoutPanel tlpModify = null!;
        private System.Windows.Forms.Label lblMCavityKp = null!;
        private System.Windows.Forms.TextBox txtCavityKp = null!;
        private System.Windows.Forms.Label lblMCavityKi = null!;
        private System.Windows.Forms.TextBox txtCavityKi = null!;
        private System.Windows.Forms.Label lblMLaserKp = null!;
        private System.Windows.Forms.TextBox txtLaserKp = null!;
        private System.Windows.Forms.Label lblMLaserKi = null!;
        private System.Windows.Forms.TextBox txtLaserKi = null!;
        private System.Windows.Forms.Label lblMLaserKd = null!;
        private System.Windows.Forms.TextBox txtLaserKd = null!;
        private System.Windows.Forms.Label lblMLaserRef = null!;
        private System.Windows.Forms.TextBox txtLaserRef = null!;
        private System.Windows.Forms.Label lblMCavityRef = null!;
        private System.Windows.Forms.TextBox txtCavityRef = null!;
        private System.Windows.Forms.Label lblMThreshHigh = null!;
        private System.Windows.Forms.NumericUpDown numThreshHigh = null!;
        private System.Windows.Forms.Label lblMThreshLow = null!;
        private System.Windows.Forms.NumericUpDown numThreshLow = null!;
        private System.Windows.Forms.Label lblMStride = null!;
        private System.Windows.Forms.NumericUpDown numStride = null!;
        private System.Windows.Forms.Label lblMRoiHalf = null!;
        private System.Windows.Forms.NumericUpDown numRoiHalf = null!;
        private System.Windows.Forms.Label lblMFitHalf = null!;
        private System.Windows.Forms.NumericUpDown numFitHalf = null!;
        private System.Windows.Forms.TableLayoutPanel tlpModifyButtons = null!;
        private System.Windows.Forms.Button btnApplyGains = null!;
        private System.Windows.Forms.Button btnApplySetpoints = null!;
        private System.Windows.Forms.Button btnApplyThresholds = null!;
        private System.Windows.Forms.Button btnApplySearch = null!;
        private System.Windows.Forms.Button btnCaptureReference = null!;
        private System.Windows.Forms.Button btnSaveFlash = null!;
        private System.Windows.Forms.Button btnRestoreDefaults = null!;

        // -------------------------------------------------------------- column 3: read
        private System.Windows.Forms.GroupBox grpRead = null!;
        private System.Windows.Forms.TableLayoutPanel tlpRead = null!;
        private System.Windows.Forms.Label lblRCavityKp = null!;
        private System.Windows.Forms.TextBox txtReadCavityKp = null!;
        private System.Windows.Forms.Button btnPullCavityKp = null!;
        private System.Windows.Forms.Label lblRCavityKi = null!;
        private System.Windows.Forms.TextBox txtReadCavityKi = null!;
        private System.Windows.Forms.Button btnPullCavityKi = null!;
        private System.Windows.Forms.Label lblRLaserKp = null!;
        private System.Windows.Forms.TextBox txtReadLaserKp = null!;
        private System.Windows.Forms.Button btnPullLaserKp = null!;
        private System.Windows.Forms.Label lblRLaserKi = null!;
        private System.Windows.Forms.TextBox txtReadLaserKi = null!;
        private System.Windows.Forms.Button btnPullLaserKi = null!;
        private System.Windows.Forms.Label lblRLaserKd = null!;
        private System.Windows.Forms.TextBox txtReadLaserKd = null!;
        private System.Windows.Forms.Button btnPullLaserKd = null!;
        private System.Windows.Forms.Label lblRLaserRef = null!;
        private System.Windows.Forms.TextBox txtReadLaserRef = null!;
        private System.Windows.Forms.Button btnPullLaserRef = null!;
        private System.Windows.Forms.Label lblRCavityRef = null!;
        private System.Windows.Forms.TextBox txtReadCavityRef = null!;
        private System.Windows.Forms.Button btnPullCavityRef = null!;
        private System.Windows.Forms.Label lblRThreshHigh = null!;
        private System.Windows.Forms.TextBox txtReadThreshHigh = null!;
        private System.Windows.Forms.Button btnPullThreshHigh = null!;
        private System.Windows.Forms.Label lblRThreshLow = null!;
        private System.Windows.Forms.TextBox txtReadThreshLow = null!;
        private System.Windows.Forms.Button btnPullThreshLow = null!;
        private System.Windows.Forms.Label lblRStride = null!;
        private System.Windows.Forms.TextBox txtReadStride = null!;
        private System.Windows.Forms.Button btnPullStride = null!;
        private System.Windows.Forms.Label lblRRoiHalf = null!;
        private System.Windows.Forms.TextBox txtReadRoiHalf = null!;
        private System.Windows.Forms.Button btnPullRoiHalf = null!;
        private System.Windows.Forms.Label lblRFitHalf = null!;
        private System.Windows.Forms.TextBox txtReadFitHalf = null!;
        private System.Windows.Forms.Button btnPullFitHalf = null!;
        private System.Windows.Forms.Button btnPullAll = null!;
        private System.Windows.Forms.Label lblBoardState = null!;
        private System.Windows.Forms.TextBox txtBoardState = null!;

        // ------------------------------------------------------------- column 4: chart
        private System.Windows.Forms.TableLayoutPanel tlpChart = null!;
        private System.Windows.Forms.GroupBox grpChart = null!;
        private ScottPlot.WinForms.FormsPlot formsPlot = null!;
        private System.Windows.Forms.TableLayoutPanel tlpReadouts = null!;

        private System.Windows.Forms.GroupBox grpPeaks = null!;
        private System.Windows.Forms.TableLayoutPanel tlpPeaks = null!;
        private System.Windows.Forms.Label lblPeak1 = null!;
        private System.Windows.Forms.Label lblPeak2 = null!;
        private System.Windows.Forms.Label lblPeak3 = null!;
        private System.Windows.Forms.Label lblPeak4 = null!;
        private System.Windows.Forms.Label lblPeak5 = null!;
        private System.Windows.Forms.Label lblPeak6 = null!;
        private System.Windows.Forms.TextBox txtPeak1 = null!;
        private System.Windows.Forms.TextBox txtPeak2 = null!;
        private System.Windows.Forms.TextBox txtPeak3 = null!;
        private System.Windows.Forms.TextBox txtPeak4 = null!;
        private System.Windows.Forms.TextBox txtPeak5 = null!;
        private System.Windows.Forms.TextBox txtPeak6 = null!;
        private System.Windows.Forms.Button btnCopyPeak1 = null!;
        private System.Windows.Forms.Button btnCopyPeak2 = null!;
        private System.Windows.Forms.Button btnCopyPeak3 = null!;
        private System.Windows.Forms.Button btnCopyPeak4 = null!;
        private System.Windows.Forms.Button btnCopyPeak5 = null!;
        private System.Windows.Forms.Button btnCopyPeak6 = null!;
        private System.Windows.Forms.Button btnCopyAllPeaks = null!;

        private System.Windows.Forms.GroupBox grpPoints = null!;
        private System.Windows.Forms.TableLayoutPanel tlpPoints = null!;
        private System.Windows.Forms.Label lblPoint1 = null!;
        private System.Windows.Forms.Label lblPoint2 = null!;
        private System.Windows.Forms.Label lblPoint3 = null!;
        private System.Windows.Forms.Label lblPoint4 = null!;
        private System.Windows.Forms.Label lblPoint5 = null!;
        private System.Windows.Forms.Label lblPoint6 = null!;
        private System.Windows.Forms.TextBox txtPoints1 = null!;
        private System.Windows.Forms.TextBox txtPoints2 = null!;
        private System.Windows.Forms.TextBox txtPoints3 = null!;
        private System.Windows.Forms.TextBox txtPoints4 = null!;
        private System.Windows.Forms.TextBox txtPoints5 = null!;
        private System.Windows.Forms.TextBox txtPoints6 = null!;
        private System.Windows.Forms.Label lblLastPeak = null!;
        private System.Windows.Forms.Label lblPointsPerPeak = null!;

        private System.Windows.Forms.GroupBox grpSignals = null!;
        private System.Windows.Forms.TableLayoutPanel tlpSignals = null!;
        private System.Windows.Forms.Label lblLaserErrorCap = null!;
        private System.Windows.Forms.TextBox txtLaserError = null!;
        private System.Windows.Forms.Label lblCavityErrorCap = null!;
        private System.Windows.Forms.TextBox txtCavityError = null!;
        private System.Windows.Forms.Label lblRFinalCap = null!;
        private System.Windows.Forms.TextBox txtRFinal = null!;
        private System.Windows.Forms.Label lblRUpCap = null!;
        private System.Windows.Forms.TextBox txtRUp = null!;
        private System.Windows.Forms.Label lblRDnCap = null!;
        private System.Windows.Forms.TextBox txtRDn = null!;
        private System.Windows.Forms.Label lblCavityOutCap = null!;
        private System.Windows.Forms.TextBox txtCavityOut = null!;
        private System.Windows.Forms.Label lblLaserOutCap = null!;
        private System.Windows.Forms.TextBox txtLaserOut = null!;

        /// <summary>Clean up any resources being used.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null)
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();

            this.tlpRoot = new System.Windows.Forms.TableLayoutPanel();
            this.timerChart = new System.Windows.Forms.Timer(this.components);
            this.timerReadout = new System.Windows.Forms.Timer(this.components);

            this.grpSystem = new System.Windows.Forms.GroupBox();
            this.tlpSystem = new System.Windows.Forms.TableLayoutPanel();
            this.lblIp = new System.Windows.Forms.Label();
            this.txtIp = new System.Windows.Forms.TextBox();
            this.lblPort = new System.Windows.Forms.Label();
            this.numPort = new System.Windows.Forms.NumericUpDown();
            this.btnConnect = new System.Windows.Forms.Button();
            this.pnlConnLed = new System.Windows.Forms.Panel();
            this.btnStream = new System.Windows.Forms.Button();
            this.btnLock = new System.Windows.Forms.Button();
            this.pnlLockLed = new System.Windows.Forms.Panel();
            this.lblAdcBits = new System.Windows.Forms.Label();
            this.cmbAdcBits = new System.Windows.Forms.ComboBox();
            this.btnApplyAdcBits = new System.Windows.Forms.Button();
            this.lblRxCount = new System.Windows.Forms.Label();
            this.lblScanRate = new System.Windows.Forms.Label();
            this.chkCsvLog = new System.Windows.Forms.CheckBox();
            this.lblCsvPath = new System.Windows.Forms.Label();
            this.grpError = new System.Windows.Forms.GroupBox();
            this.tlpError = new System.Windows.Forms.TableLayoutPanel();
            this.pnlErrLed = new System.Windows.Forms.Panel();
            this.lblErrCode = new System.Windows.Forms.Label();
            this.txtErrLog = new System.Windows.Forms.TextBox();
            this.btnClearErrors = new System.Windows.Forms.Button();

            this.grpModify = new System.Windows.Forms.GroupBox();
            this.tlpModify = new System.Windows.Forms.TableLayoutPanel();
            this.lblMCavityKp = new System.Windows.Forms.Label();
            this.txtCavityKp = new System.Windows.Forms.TextBox();
            this.lblMCavityKi = new System.Windows.Forms.Label();
            this.txtCavityKi = new System.Windows.Forms.TextBox();
            this.lblMLaserKp = new System.Windows.Forms.Label();
            this.txtLaserKp = new System.Windows.Forms.TextBox();
            this.lblMLaserKi = new System.Windows.Forms.Label();
            this.txtLaserKi = new System.Windows.Forms.TextBox();
            this.lblMLaserKd = new System.Windows.Forms.Label();
            this.txtLaserKd = new System.Windows.Forms.TextBox();
            this.lblMLaserRef = new System.Windows.Forms.Label();
            this.txtLaserRef = new System.Windows.Forms.TextBox();
            this.lblMCavityRef = new System.Windows.Forms.Label();
            this.txtCavityRef = new System.Windows.Forms.TextBox();
            this.lblMThreshHigh = new System.Windows.Forms.Label();
            this.numThreshHigh = new System.Windows.Forms.NumericUpDown();
            this.lblMThreshLow = new System.Windows.Forms.Label();
            this.numThreshLow = new System.Windows.Forms.NumericUpDown();
            this.lblMStride = new System.Windows.Forms.Label();
            this.numStride = new System.Windows.Forms.NumericUpDown();
            this.lblMRoiHalf = new System.Windows.Forms.Label();
            this.numRoiHalf = new System.Windows.Forms.NumericUpDown();
            this.lblMFitHalf = new System.Windows.Forms.Label();
            this.numFitHalf = new System.Windows.Forms.NumericUpDown();
            this.tlpModifyButtons = new System.Windows.Forms.TableLayoutPanel();
            this.btnApplyGains = new System.Windows.Forms.Button();
            this.btnApplySetpoints = new System.Windows.Forms.Button();
            this.btnApplyThresholds = new System.Windows.Forms.Button();
            this.btnApplySearch = new System.Windows.Forms.Button();
            this.btnCaptureReference = new System.Windows.Forms.Button();
            this.btnSaveFlash = new System.Windows.Forms.Button();
            this.btnRestoreDefaults = new System.Windows.Forms.Button();

            this.grpRead = new System.Windows.Forms.GroupBox();
            this.tlpRead = new System.Windows.Forms.TableLayoutPanel();
            this.lblRCavityKp = new System.Windows.Forms.Label();
            this.txtReadCavityKp = new System.Windows.Forms.TextBox();
            this.btnPullCavityKp = new System.Windows.Forms.Button();
            this.lblRCavityKi = new System.Windows.Forms.Label();
            this.txtReadCavityKi = new System.Windows.Forms.TextBox();
            this.btnPullCavityKi = new System.Windows.Forms.Button();
            this.lblRLaserKp = new System.Windows.Forms.Label();
            this.txtReadLaserKp = new System.Windows.Forms.TextBox();
            this.btnPullLaserKp = new System.Windows.Forms.Button();
            this.lblRLaserKi = new System.Windows.Forms.Label();
            this.txtReadLaserKi = new System.Windows.Forms.TextBox();
            this.btnPullLaserKi = new System.Windows.Forms.Button();
            this.lblRLaserKd = new System.Windows.Forms.Label();
            this.txtReadLaserKd = new System.Windows.Forms.TextBox();
            this.btnPullLaserKd = new System.Windows.Forms.Button();
            this.lblRLaserRef = new System.Windows.Forms.Label();
            this.txtReadLaserRef = new System.Windows.Forms.TextBox();
            this.btnPullLaserRef = new System.Windows.Forms.Button();
            this.lblRCavityRef = new System.Windows.Forms.Label();
            this.txtReadCavityRef = new System.Windows.Forms.TextBox();
            this.btnPullCavityRef = new System.Windows.Forms.Button();
            this.lblRThreshHigh = new System.Windows.Forms.Label();
            this.txtReadThreshHigh = new System.Windows.Forms.TextBox();
            this.btnPullThreshHigh = new System.Windows.Forms.Button();
            this.lblRThreshLow = new System.Windows.Forms.Label();
            this.txtReadThreshLow = new System.Windows.Forms.TextBox();
            this.btnPullThreshLow = new System.Windows.Forms.Button();
            this.lblRStride = new System.Windows.Forms.Label();
            this.txtReadStride = new System.Windows.Forms.TextBox();
            this.btnPullStride = new System.Windows.Forms.Button();
            this.lblRRoiHalf = new System.Windows.Forms.Label();
            this.txtReadRoiHalf = new System.Windows.Forms.TextBox();
            this.btnPullRoiHalf = new System.Windows.Forms.Button();
            this.lblRFitHalf = new System.Windows.Forms.Label();
            this.txtReadFitHalf = new System.Windows.Forms.TextBox();
            this.btnPullFitHalf = new System.Windows.Forms.Button();
            this.btnPullAll = new System.Windows.Forms.Button();
            this.lblBoardState = new System.Windows.Forms.Label();
            this.txtBoardState = new System.Windows.Forms.TextBox();

            this.tlpChart = new System.Windows.Forms.TableLayoutPanel();
            this.grpChart = new System.Windows.Forms.GroupBox();
            this.formsPlot = new ScottPlot.WinForms.FormsPlot();
            this.tlpReadouts = new System.Windows.Forms.TableLayoutPanel();

            this.grpPeaks = new System.Windows.Forms.GroupBox();
            this.tlpPeaks = new System.Windows.Forms.TableLayoutPanel();
            this.lblPeak1 = new System.Windows.Forms.Label();
            this.lblPeak2 = new System.Windows.Forms.Label();
            this.lblPeak3 = new System.Windows.Forms.Label();
            this.lblPeak4 = new System.Windows.Forms.Label();
            this.lblPeak5 = new System.Windows.Forms.Label();
            this.lblPeak6 = new System.Windows.Forms.Label();
            this.txtPeak1 = new System.Windows.Forms.TextBox();
            this.txtPeak2 = new System.Windows.Forms.TextBox();
            this.txtPeak3 = new System.Windows.Forms.TextBox();
            this.txtPeak4 = new System.Windows.Forms.TextBox();
            this.txtPeak5 = new System.Windows.Forms.TextBox();
            this.txtPeak6 = new System.Windows.Forms.TextBox();
            this.btnCopyPeak1 = new System.Windows.Forms.Button();
            this.btnCopyPeak2 = new System.Windows.Forms.Button();
            this.btnCopyPeak3 = new System.Windows.Forms.Button();
            this.btnCopyPeak4 = new System.Windows.Forms.Button();
            this.btnCopyPeak5 = new System.Windows.Forms.Button();
            this.btnCopyPeak6 = new System.Windows.Forms.Button();
            this.btnCopyAllPeaks = new System.Windows.Forms.Button();

            this.grpPoints = new System.Windows.Forms.GroupBox();
            this.tlpPoints = new System.Windows.Forms.TableLayoutPanel();
            this.lblPoint1 = new System.Windows.Forms.Label();
            this.lblPoint2 = new System.Windows.Forms.Label();
            this.lblPoint3 = new System.Windows.Forms.Label();
            this.lblPoint4 = new System.Windows.Forms.Label();
            this.lblPoint5 = new System.Windows.Forms.Label();
            this.lblPoint6 = new System.Windows.Forms.Label();
            this.txtPoints1 = new System.Windows.Forms.TextBox();
            this.txtPoints2 = new System.Windows.Forms.TextBox();
            this.txtPoints3 = new System.Windows.Forms.TextBox();
            this.txtPoints4 = new System.Windows.Forms.TextBox();
            this.txtPoints5 = new System.Windows.Forms.TextBox();
            this.txtPoints6 = new System.Windows.Forms.TextBox();
            this.lblLastPeak = new System.Windows.Forms.Label();
            this.lblPointsPerPeak = new System.Windows.Forms.Label();

            this.grpSignals = new System.Windows.Forms.GroupBox();
            this.tlpSignals = new System.Windows.Forms.TableLayoutPanel();
            this.lblLaserErrorCap = new System.Windows.Forms.Label();
            this.txtLaserError = new System.Windows.Forms.TextBox();
            this.lblCavityErrorCap = new System.Windows.Forms.Label();
            this.txtCavityError = new System.Windows.Forms.TextBox();
            this.lblRFinalCap = new System.Windows.Forms.Label();
            this.txtRFinal = new System.Windows.Forms.TextBox();
            this.lblRUpCap = new System.Windows.Forms.Label();
            this.txtRUp = new System.Windows.Forms.TextBox();
            this.lblRDnCap = new System.Windows.Forms.Label();
            this.txtRDn = new System.Windows.Forms.TextBox();
            this.lblCavityOutCap = new System.Windows.Forms.Label();
            this.txtCavityOut = new System.Windows.Forms.TextBox();
            this.lblLaserOutCap = new System.Windows.Forms.Label();
            this.txtLaserOut = new System.Windows.Forms.TextBox();

            this.tlpRoot.SuspendLayout();
            this.grpSystem.SuspendLayout();
            this.tlpSystem.SuspendLayout();
            this.grpError.SuspendLayout();
            this.tlpError.SuspendLayout();
            this.grpModify.SuspendLayout();
            this.tlpModify.SuspendLayout();
            this.tlpModifyButtons.SuspendLayout();
            this.grpRead.SuspendLayout();
            this.tlpRead.SuspendLayout();
            this.tlpChart.SuspendLayout();
            this.grpChart.SuspendLayout();
            this.tlpReadouts.SuspendLayout();
            this.grpPeaks.SuspendLayout();
            this.tlpPeaks.SuspendLayout();
            this.grpPoints.SuspendLayout();
            this.tlpPoints.SuspendLayout();
            this.grpSignals.SuspendLayout();
            this.tlpSignals.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numPort)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numThreshHigh)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numThreshLow)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numStride)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiHalf)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numFitHalf)).BeginInit();
            this.SuspendLayout();

            // ============================================================== timers
            this.timerChart.Interval = 50;                  // 20 fps chart redraw
            this.timerChart.Tick += new System.EventHandler(this.timerChart_Tick);

            this.timerReadout.Interval = 200;               // 5 Hz numeric readouts
            this.timerReadout.Tick += new System.EventHandler(this.timerReadout_Tick);

            // ============================================================== tlpRoot
            this.tlpRoot.ColumnCount = 4;
            this.tlpRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 250F));
            this.tlpRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 268F));
            this.tlpRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 276F));
            this.tlpRoot.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpRoot.RowCount = 1;
            this.tlpRoot.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpRoot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpRoot.Location = new System.Drawing.Point(0, 0);
            this.tlpRoot.Name = "tlpRoot";
            this.tlpRoot.Padding = new System.Windows.Forms.Padding(6);
            this.tlpRoot.Size = new System.Drawing.Size(1280, 760);
            this.tlpRoot.TabIndex = 0;

            // ============================================================== grpSystem
            this.grpSystem.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpSystem.Location = new System.Drawing.Point(9, 9);
            this.grpSystem.Name = "grpSystem";
            this.grpSystem.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpSystem.Size = new System.Drawing.Size(244, 742);
            this.grpSystem.TabIndex = 0;
            this.grpSystem.TabStop = false;
            this.grpSystem.Text = "System && debug";

            this.tlpSystem.ColumnCount = 3;
            this.tlpSystem.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 80F));
            this.tlpSystem.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpSystem.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 26F));
            this.tlpSystem.RowCount = 12;
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 30F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 24F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            this.tlpSystem.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpSystem.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpSystem.Location = new System.Drawing.Point(6, 19);
            this.tlpSystem.Name = "tlpSystem";
            this.tlpSystem.Size = new System.Drawing.Size(232, 717);
            this.tlpSystem.TabIndex = 0;

            this.lblIp.AutoSize = false;
            this.lblIp.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblIp.Name = "lblIp";
            this.lblIp.TabIndex = 0;
            this.lblIp.Text = "Device IP";
            this.lblIp.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtIp.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtIp.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtIp.Name = "txtIp";
            this.txtIp.Size = new System.Drawing.Size(140, 23);
            this.txtIp.TabIndex = 1;
            this.txtIp.Text = "192.168.50.200";

            this.lblPort.AutoSize = false;
            this.lblPort.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPort.Name = "lblPort";
            this.lblPort.TabIndex = 2;
            this.lblPort.Text = "Port";
            this.lblPort.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.numPort.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.numPort.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.numPort.Maximum = new decimal(new int[] { 65535, 0, 0, 0 });
            this.numPort.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numPort.Name = "numPort";
            this.numPort.Size = new System.Drawing.Size(140, 23);
            this.numPort.TabIndex = 3;
            this.numPort.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.numPort.Value = new decimal(new int[] { 5100, 0, 0, 0 });

            this.btnConnect.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnConnect.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnConnect.Name = "btnConnect";
            this.btnConnect.TabIndex = 4;
            this.btnConnect.Text = "Connect";
            this.btnConnect.UseVisualStyleBackColor = true;
            this.btnConnect.Click += new System.EventHandler(this.btnConnect_Click);

            this.pnlConnLed.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.pnlConnLed.BackColor = System.Drawing.Color.FromArgb(90, 90, 90);
            this.pnlConnLed.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnlConnLed.Name = "pnlConnLed";
            this.pnlConnLed.Size = new System.Drawing.Size(18, 18);
            this.pnlConnLed.TabIndex = 5;

            this.btnStream.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnStream.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnStream.Name = "btnStream";
            this.btnStream.TabIndex = 6;
            this.btnStream.Text = "Start streaming";
            this.btnStream.UseVisualStyleBackColor = true;
            this.btnStream.Click += new System.EventHandler(this.btnStream_Click);

            this.btnLock.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnLock.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnLock.Name = "btnLock";
            this.btnLock.TabIndex = 7;
            this.btnLock.Text = "Engage lock";
            this.btnLock.UseVisualStyleBackColor = true;
            this.btnLock.Click += new System.EventHandler(this.btnLock_Click);

            this.pnlLockLed.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.pnlLockLed.BackColor = System.Drawing.Color.FromArgb(90, 90, 90);
            this.pnlLockLed.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnlLockLed.Name = "pnlLockLed";
            this.pnlLockLed.Size = new System.Drawing.Size(18, 18);
            this.pnlLockLed.TabIndex = 8;

            this.lblAdcBits.AutoSize = false;
            this.lblAdcBits.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblAdcBits.Name = "lblAdcBits";
            this.lblAdcBits.TabIndex = 9;
            this.lblAdcBits.Text = "ADC bits";
            this.lblAdcBits.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.cmbAdcBits.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.cmbAdcBits.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbAdcBits.Items.AddRange(new object[] { "12", "16" });
            this.cmbAdcBits.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.cmbAdcBits.Name = "cmbAdcBits";
            this.cmbAdcBits.Size = new System.Drawing.Size(140, 23);
            this.cmbAdcBits.TabIndex = 10;

            this.btnApplyAdcBits.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnApplyAdcBits.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.btnApplyAdcBits.Name = "btnApplyAdcBits";
            this.btnApplyAdcBits.TabIndex = 11;
            this.btnApplyAdcBits.Text = "Apply ADC resolution";
            this.btnApplyAdcBits.UseVisualStyleBackColor = true;
            this.btnApplyAdcBits.Click += new System.EventHandler(this.btnApplyAdcBits_Click);

            this.lblRxCount.AutoSize = false;
            this.lblRxCount.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRxCount.Name = "lblRxCount";
            this.lblRxCount.TabIndex = 12;
            this.lblRxCount.Text = "rx 0  tx 0  dropped 0";
            this.lblRxCount.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblScanRate.AutoSize = false;
            this.lblScanRate.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblScanRate.Name = "lblScanRate";
            this.lblScanRate.TabIndex = 13;
            this.lblScanRate.Text = "scans 0   0.0 Hz";
            this.lblScanRate.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.chkCsvLog.AutoSize = false;
            this.chkCsvLog.Dock = System.Windows.Forms.DockStyle.Fill;
            this.chkCsvLog.Name = "chkCsvLog";
            this.chkCsvLog.TabIndex = 14;
            this.chkCsvLog.Text = "Log scans to CSV";
            this.chkCsvLog.UseVisualStyleBackColor = true;
            this.chkCsvLog.CheckedChanged += new System.EventHandler(this.chkCsvLog_CheckedChanged);

            this.lblCsvPath.AutoSize = false;
            this.lblCsvPath.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblCsvPath.ForeColor = System.Drawing.Color.FromArgb(80, 80, 80);
            this.lblCsvPath.Name = "lblCsvPath";
            this.lblCsvPath.TabIndex = 15;
            this.lblCsvPath.Text = "(not logging)";
            this.lblCsvPath.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            // ------------------------------------------------------------- grpError
            this.grpError.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpError.Name = "grpError";
            this.grpError.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpError.TabIndex = 16;
            this.grpError.TabStop = false;
            this.grpError.Text = "Error Information";

            this.tlpError.ColumnCount = 2;
            this.tlpError.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 26F));
            this.tlpError.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpError.RowCount = 3;
            this.tlpError.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 26F));
            this.tlpError.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpError.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 30F));
            this.tlpError.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpError.Name = "tlpError";
            this.tlpError.TabIndex = 0;

            this.pnlErrLed.Anchor = System.Windows.Forms.AnchorStyles.None;
            this.pnlErrLed.BackColor = System.Drawing.Color.FromArgb(90, 90, 90);
            this.pnlErrLed.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnlErrLed.Name = "pnlErrLed";
            this.pnlErrLed.Size = new System.Drawing.Size(18, 18);
            this.pnlErrLed.TabIndex = 0;

            this.lblErrCode.AutoSize = false;
            this.lblErrCode.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblErrCode.Name = "lblErrCode";
            this.lblErrCode.TabIndex = 1;
            this.lblErrCode.Text = "error 0x0000";
            this.lblErrCode.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtErrLog.BackColor = System.Drawing.Color.White;
            this.txtErrLog.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtErrLog.Multiline = true;
            this.txtErrLog.Name = "txtErrLog";
            this.txtErrLog.ReadOnly = true;
            this.txtErrLog.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtErrLog.TabIndex = 2;
            this.txtErrLog.WordWrap = true;

            this.btnClearErrors.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnClearErrors.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnClearErrors.Name = "btnClearErrors";
            this.btnClearErrors.TabIndex = 3;
            this.btnClearErrors.Text = "Clear log";
            this.btnClearErrors.UseVisualStyleBackColor = true;
            this.btnClearErrors.Click += new System.EventHandler(this.btnClearErrors_Click);

            this.tlpError.Controls.Add(this.pnlErrLed, 0, 0);
            this.tlpError.Controls.Add(this.lblErrCode, 1, 0);
            this.tlpError.Controls.Add(this.txtErrLog, 0, 1);
            this.tlpError.Controls.Add(this.btnClearErrors, 0, 2);
            this.tlpError.SetColumnSpan(this.txtErrLog, 2);
            this.tlpError.SetColumnSpan(this.btnClearErrors, 2);
            this.grpError.Controls.Add(this.tlpError);

            this.tlpSystem.Controls.Add(this.lblIp, 0, 0);
            this.tlpSystem.Controls.Add(this.txtIp, 1, 0);
            this.tlpSystem.Controls.Add(this.lblPort, 0, 1);
            this.tlpSystem.Controls.Add(this.numPort, 1, 1);
            this.tlpSystem.Controls.Add(this.btnConnect, 0, 2);
            this.tlpSystem.Controls.Add(this.pnlConnLed, 2, 2);
            this.tlpSystem.Controls.Add(this.btnStream, 0, 3);
            this.tlpSystem.Controls.Add(this.btnLock, 0, 4);
            this.tlpSystem.Controls.Add(this.pnlLockLed, 2, 4);
            this.tlpSystem.Controls.Add(this.lblAdcBits, 0, 5);
            this.tlpSystem.Controls.Add(this.cmbAdcBits, 1, 5);
            this.tlpSystem.Controls.Add(this.btnApplyAdcBits, 0, 6);
            this.tlpSystem.Controls.Add(this.lblRxCount, 0, 7);
            this.tlpSystem.Controls.Add(this.lblScanRate, 0, 8);
            this.tlpSystem.Controls.Add(this.chkCsvLog, 0, 9);
            this.tlpSystem.Controls.Add(this.lblCsvPath, 0, 10);
            this.tlpSystem.Controls.Add(this.grpError, 0, 11);
            this.tlpSystem.SetColumnSpan(this.txtIp, 2);
            this.tlpSystem.SetColumnSpan(this.numPort, 2);
            this.tlpSystem.SetColumnSpan(this.btnConnect, 2);
            this.tlpSystem.SetColumnSpan(this.btnStream, 3);
            this.tlpSystem.SetColumnSpan(this.btnLock, 2);
            this.tlpSystem.SetColumnSpan(this.cmbAdcBits, 2);
            this.tlpSystem.SetColumnSpan(this.btnApplyAdcBits, 3);
            this.tlpSystem.SetColumnSpan(this.lblRxCount, 3);
            this.tlpSystem.SetColumnSpan(this.lblScanRate, 3);
            this.tlpSystem.SetColumnSpan(this.chkCsvLog, 3);
            this.tlpSystem.SetColumnSpan(this.lblCsvPath, 3);
            this.tlpSystem.SetColumnSpan(this.grpError, 3);
            this.grpSystem.Controls.Add(this.tlpSystem);

            // ============================================================== grpModify
            this.grpModify.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpModify.Name = "grpModify";
            this.grpModify.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpModify.TabIndex = 1;
            this.grpModify.TabStop = false;
            this.grpModify.Text = "Modify settings";

            this.tlpModify.ColumnCount = 2;
            this.tlpModify.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 152F));
            this.tlpModify.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpModify.RowCount = 14;
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 254F));
            this.tlpModify.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpModify.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpModify.Name = "tlpModify";
            this.tlpModify.TabIndex = 0;

            this.lblMCavityKp.AutoSize = false;
            this.lblMCavityKp.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMCavityKp.Name = "lblMCavityKp";
            this.lblMCavityKp.TabIndex = 0;
            this.lblMCavityKp.Text = "Cavity proportional gain";
            this.lblMCavityKp.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtCavityKp.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtCavityKp.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtCavityKp.Name = "txtCavityKp";
            this.txtCavityKp.Size = new System.Drawing.Size(90, 23);
            this.txtCavityKp.TabIndex = 1;
            this.txtCavityKp.Text = "0.7";
            this.txtCavityKp.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblMCavityKi.AutoSize = false;
            this.lblMCavityKi.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMCavityKi.Name = "lblMCavityKi";
            this.lblMCavityKi.TabIndex = 2;
            this.lblMCavityKi.Text = "Cavity integrator gain";
            this.lblMCavityKi.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtCavityKi.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtCavityKi.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtCavityKi.Name = "txtCavityKi";
            this.txtCavityKi.Size = new System.Drawing.Size(90, 23);
            this.txtCavityKi.TabIndex = 3;
            this.txtCavityKi.Text = "1.5";
            this.txtCavityKi.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblMLaserKp.AutoSize = false;
            this.lblMLaserKp.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMLaserKp.Name = "lblMLaserKp";
            this.lblMLaserKp.TabIndex = 4;
            this.lblMLaserKp.Text = "Laser proportional gain";
            this.lblMLaserKp.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtLaserKp.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtLaserKp.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtLaserKp.Name = "txtLaserKp";
            this.txtLaserKp.Size = new System.Drawing.Size(90, 23);
            this.txtLaserKp.TabIndex = 5;
            this.txtLaserKp.Text = "-0.6";
            this.txtLaserKp.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblMLaserKi.AutoSize = false;
            this.lblMLaserKi.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMLaserKi.Name = "lblMLaserKi";
            this.lblMLaserKi.TabIndex = 6;
            this.lblMLaserKi.Text = "Laser integrator gain";
            this.lblMLaserKi.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtLaserKi.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtLaserKi.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtLaserKi.Name = "txtLaserKi";
            this.txtLaserKi.Size = new System.Drawing.Size(90, 23);
            this.txtLaserKi.TabIndex = 7;
            this.txtLaserKi.Text = "-1.5";
            this.txtLaserKi.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblMLaserKd.AutoSize = false;
            this.lblMLaserKd.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMLaserKd.Name = "lblMLaserKd";
            this.lblMLaserKd.TabIndex = 8;
            this.lblMLaserKd.Text = "Laser derivative gain";
            this.lblMLaserKd.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtLaserKd.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtLaserKd.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtLaserKd.Name = "txtLaserKd";
            this.txtLaserKd.Size = new System.Drawing.Size(90, 23);
            this.txtLaserKd.TabIndex = 9;
            this.txtLaserKd.Text = "-0.01";
            this.txtLaserKd.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblMLaserRef.AutoSize = false;
            this.lblMLaserRef.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMLaserRef.Name = "lblMLaserRef";
            this.lblMLaserRef.TabIndex = 10;
            this.lblMLaserRef.Text = "Laser frequency setpoint";
            this.lblMLaserRef.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtLaserRef.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtLaserRef.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtLaserRef.Name = "txtLaserRef";
            this.txtLaserRef.Size = new System.Drawing.Size(90, 23);
            this.txtLaserRef.TabIndex = 11;
            this.txtLaserRef.Text = "0.5";
            this.txtLaserRef.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblMCavityRef.AutoSize = false;
            this.lblMCavityRef.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMCavityRef.Name = "lblMCavityRef";
            this.lblMCavityRef.TabIndex = 12;
            this.lblMCavityRef.Text = "Cavity offset setpoint";
            this.lblMCavityRef.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtCavityRef.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtCavityRef.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtCavityRef.Name = "txtCavityRef";
            this.txtCavityRef.Size = new System.Drawing.Size(90, 23);
            this.txtCavityRef.TabIndex = 13;
            this.txtCavityRef.Text = "0";
            this.txtCavityRef.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblMThreshHigh.AutoSize = false;
            this.lblMThreshHigh.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMThreshHigh.Name = "lblMThreshHigh";
            this.lblMThreshHigh.TabIndex = 14;
            this.lblMThreshHigh.Text = "High threshold";
            this.lblMThreshHigh.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.numThreshHigh.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.numThreshHigh.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.numThreshHigh.Maximum = new decimal(new int[] { 65535, 0, 0, 0 });
            this.numThreshHigh.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numThreshHigh.Name = "numThreshHigh";
            this.numThreshHigh.Size = new System.Drawing.Size(90, 23);
            this.numThreshHigh.TabIndex = 15;
            this.numThreshHigh.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.numThreshHigh.Value = new decimal(new int[] { 160, 0, 0, 0 });

            this.lblMThreshLow.AutoSize = false;
            this.lblMThreshLow.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMThreshLow.Name = "lblMThreshLow";
            this.lblMThreshLow.TabIndex = 16;
            this.lblMThreshLow.Text = "Low threshold";
            this.lblMThreshLow.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.numThreshLow.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.numThreshLow.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.numThreshLow.Maximum = new decimal(new int[] { 65535, 0, 0, 0 });
            this.numThreshLow.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numThreshLow.Name = "numThreshLow";
            this.numThreshLow.Size = new System.Drawing.Size(90, 23);
            this.numThreshLow.TabIndex = 17;
            this.numThreshLow.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.numThreshLow.Value = new decimal(new int[] { 40, 0, 0, 0 });

            this.lblMStride.AutoSize = false;
            this.lblMStride.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMStride.Name = "lblMStride";
            this.lblMStride.TabIndex = 18;
            this.lblMStride.Text = "Search stride";
            this.lblMStride.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.numStride.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.numStride.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.numStride.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            this.numStride.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numStride.Name = "numStride";
            this.numStride.Size = new System.Drawing.Size(90, 23);
            this.numStride.TabIndex = 19;
            this.numStride.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.numStride.Value = new decimal(new int[] { 1, 0, 0, 0 });

            this.lblMRoiHalf.AutoSize = false;
            this.lblMRoiHalf.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMRoiHalf.Name = "lblMRoiHalf";
            this.lblMRoiHalf.TabIndex = 20;
            this.lblMRoiHalf.Text = "ROI half width";
            this.lblMRoiHalf.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.numRoiHalf.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.numRoiHalf.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.numRoiHalf.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            this.numRoiHalf.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numRoiHalf.Name = "numRoiHalf";
            this.numRoiHalf.Size = new System.Drawing.Size(90, 23);
            this.numRoiHalf.TabIndex = 21;
            this.numRoiHalf.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.numRoiHalf.Value = new decimal(new int[] { 40, 0, 0, 0 });

            this.lblMFitHalf.AutoSize = false;
            this.lblMFitHalf.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblMFitHalf.Name = "lblMFitHalf";
            this.lblMFitHalf.TabIndex = 22;
            this.lblMFitHalf.Text = "Fit half width";
            this.lblMFitHalf.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.numFitHalf.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.numFitHalf.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.numFitHalf.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            this.numFitHalf.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numFitHalf.Name = "numFitHalf";
            this.numFitHalf.Size = new System.Drawing.Size(90, 23);
            this.numFitHalf.TabIndex = 23;
            this.numFitHalf.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.numFitHalf.Value = new decimal(new int[] { 3, 0, 0, 0 });

            // -------------------------------------------------- tlpModifyButtons
            this.tlpModifyButtons.ColumnCount = 1;
            this.tlpModifyButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpModifyButtons.RowCount = 8;
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpModifyButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpModifyButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpModifyButtons.Margin = new System.Windows.Forms.Padding(0, 6, 0, 0);
            this.tlpModifyButtons.Name = "tlpModifyButtons";
            this.tlpModifyButtons.TabIndex = 24;

            this.btnApplyGains.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnApplyGains.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnApplyGains.Name = "btnApplyGains";
            this.btnApplyGains.TabIndex = 0;
            this.btnApplyGains.Text = "Apply gains";
            this.btnApplyGains.UseVisualStyleBackColor = true;
            this.btnApplyGains.Click += new System.EventHandler(this.btnApplyGains_Click);

            this.btnApplySetpoints.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnApplySetpoints.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnApplySetpoints.Name = "btnApplySetpoints";
            this.btnApplySetpoints.TabIndex = 1;
            this.btnApplySetpoints.Text = "Apply setpoints";
            this.btnApplySetpoints.UseVisualStyleBackColor = true;
            this.btnApplySetpoints.Click += new System.EventHandler(this.btnApplySetpoints_Click);

            this.btnApplyThresholds.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnApplyThresholds.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnApplyThresholds.Name = "btnApplyThresholds";
            this.btnApplyThresholds.TabIndex = 2;
            this.btnApplyThresholds.Text = "Apply thresholds";
            this.btnApplyThresholds.UseVisualStyleBackColor = true;
            this.btnApplyThresholds.Click += new System.EventHandler(this.btnApplyThresholds_Click);

            this.btnApplySearch.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnApplySearch.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnApplySearch.Name = "btnApplySearch";
            this.btnApplySearch.TabIndex = 3;
            this.btnApplySearch.Text = "Apply search config";
            this.btnApplySearch.UseVisualStyleBackColor = true;
            this.btnApplySearch.Click += new System.EventHandler(this.btnApplySearch_Click);

            this.btnCaptureReference.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCaptureReference.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnCaptureReference.Name = "btnCaptureReference";
            this.btnCaptureReference.TabIndex = 4;
            this.btnCaptureReference.Text = "Capture reference";
            this.btnCaptureReference.UseVisualStyleBackColor = true;
            this.btnCaptureReference.Click += new System.EventHandler(this.btnCaptureReference_Click);

            this.btnSaveFlash.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnSaveFlash.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnSaveFlash.Name = "btnSaveFlash";
            this.btnSaveFlash.TabIndex = 5;
            this.btnSaveFlash.Text = "Save to flash";
            this.btnSaveFlash.UseVisualStyleBackColor = true;
            this.btnSaveFlash.Click += new System.EventHandler(this.btnSaveFlash_Click);

            this.btnRestoreDefaults.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnRestoreDefaults.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnRestoreDefaults.Name = "btnRestoreDefaults";
            this.btnRestoreDefaults.TabIndex = 6;
            this.btnRestoreDefaults.Text = "Restore defaults";
            this.btnRestoreDefaults.UseVisualStyleBackColor = true;
            this.btnRestoreDefaults.Click += new System.EventHandler(this.btnRestoreDefaults_Click);

            this.tlpModifyButtons.Controls.Add(this.btnApplyGains, 0, 0);
            this.tlpModifyButtons.Controls.Add(this.btnApplySetpoints, 0, 1);
            this.tlpModifyButtons.Controls.Add(this.btnApplyThresholds, 0, 2);
            this.tlpModifyButtons.Controls.Add(this.btnApplySearch, 0, 3);
            this.tlpModifyButtons.Controls.Add(this.btnCaptureReference, 0, 4);
            this.tlpModifyButtons.Controls.Add(this.btnSaveFlash, 0, 5);
            this.tlpModifyButtons.Controls.Add(this.btnRestoreDefaults, 0, 6);

            this.tlpModify.Controls.Add(this.lblMCavityKp, 0, 0);
            this.tlpModify.Controls.Add(this.txtCavityKp, 1, 0);
            this.tlpModify.Controls.Add(this.lblMCavityKi, 0, 1);
            this.tlpModify.Controls.Add(this.txtCavityKi, 1, 1);
            this.tlpModify.Controls.Add(this.lblMLaserKp, 0, 2);
            this.tlpModify.Controls.Add(this.txtLaserKp, 1, 2);
            this.tlpModify.Controls.Add(this.lblMLaserKi, 0, 3);
            this.tlpModify.Controls.Add(this.txtLaserKi, 1, 3);
            this.tlpModify.Controls.Add(this.lblMLaserKd, 0, 4);
            this.tlpModify.Controls.Add(this.txtLaserKd, 1, 4);
            this.tlpModify.Controls.Add(this.lblMLaserRef, 0, 5);
            this.tlpModify.Controls.Add(this.txtLaserRef, 1, 5);
            this.tlpModify.Controls.Add(this.lblMCavityRef, 0, 6);
            this.tlpModify.Controls.Add(this.txtCavityRef, 1, 6);
            this.tlpModify.Controls.Add(this.lblMThreshHigh, 0, 7);
            this.tlpModify.Controls.Add(this.numThreshHigh, 1, 7);
            this.tlpModify.Controls.Add(this.lblMThreshLow, 0, 8);
            this.tlpModify.Controls.Add(this.numThreshLow, 1, 8);
            this.tlpModify.Controls.Add(this.lblMStride, 0, 9);
            this.tlpModify.Controls.Add(this.numStride, 1, 9);
            this.tlpModify.Controls.Add(this.lblMRoiHalf, 0, 10);
            this.tlpModify.Controls.Add(this.numRoiHalf, 1, 10);
            this.tlpModify.Controls.Add(this.lblMFitHalf, 0, 11);
            this.tlpModify.Controls.Add(this.numFitHalf, 1, 11);
            this.tlpModify.Controls.Add(this.tlpModifyButtons, 0, 12);
            this.tlpModify.SetColumnSpan(this.tlpModifyButtons, 2);
            this.grpModify.Controls.Add(this.tlpModify);

            // ================================================================ grpRead
            this.grpRead.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpRead.Name = "grpRead";
            this.grpRead.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpRead.TabIndex = 2;
            this.grpRead.TabStop = false;
            this.grpRead.Text = "Read values";

            this.tlpRead.ColumnCount = 3;
            this.tlpRead.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 112F));
            this.tlpRead.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpRead.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            this.tlpRead.RowCount = 15;
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 34F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 22F));
            this.tlpRead.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpRead.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpRead.Name = "tlpRead";
            this.tlpRead.TabIndex = 0;

            this.lblRCavityKp.AutoSize = false;
            this.lblRCavityKp.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRCavityKp.Name = "lblRCavityKp";
            this.lblRCavityKp.TabIndex = 0;
            this.lblRCavityKp.Text = "Cavity P gain";
            this.lblRCavityKp.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadCavityKp.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadCavityKp.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadCavityKp.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadCavityKp.Name = "txtReadCavityKp";
            this.txtReadCavityKp.ReadOnly = true;
            this.txtReadCavityKp.Size = new System.Drawing.Size(90, 23);
            this.txtReadCavityKp.TabIndex = 1;
            this.txtReadCavityKp.TabStop = false;
            this.txtReadCavityKp.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullCavityKp.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullCavityKp.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullCavityKp.Name = "btnPullCavityKp";
            this.btnPullCavityKp.TabIndex = 2;
            this.btnPullCavityKp.TabStop = false;
            this.btnPullCavityKp.Tag = "cavity_kp";
            this.btnPullCavityKp.Text = "Pull";
            this.btnPullCavityKp.UseVisualStyleBackColor = true;
            this.btnPullCavityKp.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRCavityKi.AutoSize = false;
            this.lblRCavityKi.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRCavityKi.Name = "lblRCavityKi";
            this.lblRCavityKi.TabIndex = 3;
            this.lblRCavityKi.Text = "Cavity I gain";
            this.lblRCavityKi.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadCavityKi.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadCavityKi.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadCavityKi.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadCavityKi.Name = "txtReadCavityKi";
            this.txtReadCavityKi.ReadOnly = true;
            this.txtReadCavityKi.Size = new System.Drawing.Size(90, 23);
            this.txtReadCavityKi.TabIndex = 4;
            this.txtReadCavityKi.TabStop = false;
            this.txtReadCavityKi.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullCavityKi.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullCavityKi.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullCavityKi.Name = "btnPullCavityKi";
            this.btnPullCavityKi.TabIndex = 5;
            this.btnPullCavityKi.TabStop = false;
            this.btnPullCavityKi.Tag = "cavity_ki";
            this.btnPullCavityKi.Text = "Pull";
            this.btnPullCavityKi.UseVisualStyleBackColor = true;
            this.btnPullCavityKi.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRLaserKp.AutoSize = false;
            this.lblRLaserKp.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRLaserKp.Name = "lblRLaserKp";
            this.lblRLaserKp.TabIndex = 6;
            this.lblRLaserKp.Text = "Laser P gain";
            this.lblRLaserKp.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadLaserKp.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadLaserKp.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadLaserKp.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadLaserKp.Name = "txtReadLaserKp";
            this.txtReadLaserKp.ReadOnly = true;
            this.txtReadLaserKp.Size = new System.Drawing.Size(90, 23);
            this.txtReadLaserKp.TabIndex = 7;
            this.txtReadLaserKp.TabStop = false;
            this.txtReadLaserKp.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullLaserKp.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullLaserKp.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullLaserKp.Name = "btnPullLaserKp";
            this.btnPullLaserKp.TabIndex = 8;
            this.btnPullLaserKp.TabStop = false;
            this.btnPullLaserKp.Tag = "laser_kp";
            this.btnPullLaserKp.Text = "Pull";
            this.btnPullLaserKp.UseVisualStyleBackColor = true;
            this.btnPullLaserKp.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRLaserKi.AutoSize = false;
            this.lblRLaserKi.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRLaserKi.Name = "lblRLaserKi";
            this.lblRLaserKi.TabIndex = 9;
            this.lblRLaserKi.Text = "Laser I gain";
            this.lblRLaserKi.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadLaserKi.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadLaserKi.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadLaserKi.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadLaserKi.Name = "txtReadLaserKi";
            this.txtReadLaserKi.ReadOnly = true;
            this.txtReadLaserKi.Size = new System.Drawing.Size(90, 23);
            this.txtReadLaserKi.TabIndex = 10;
            this.txtReadLaserKi.TabStop = false;
            this.txtReadLaserKi.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullLaserKi.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullLaserKi.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullLaserKi.Name = "btnPullLaserKi";
            this.btnPullLaserKi.TabIndex = 11;
            this.btnPullLaserKi.TabStop = false;
            this.btnPullLaserKi.Tag = "laser_ki";
            this.btnPullLaserKi.Text = "Pull";
            this.btnPullLaserKi.UseVisualStyleBackColor = true;
            this.btnPullLaserKi.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRLaserKd.AutoSize = false;
            this.lblRLaserKd.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRLaserKd.Name = "lblRLaserKd";
            this.lblRLaserKd.TabIndex = 12;
            this.lblRLaserKd.Text = "Laser D gain";
            this.lblRLaserKd.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadLaserKd.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadLaserKd.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadLaserKd.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadLaserKd.Name = "txtReadLaserKd";
            this.txtReadLaserKd.ReadOnly = true;
            this.txtReadLaserKd.Size = new System.Drawing.Size(90, 23);
            this.txtReadLaserKd.TabIndex = 13;
            this.txtReadLaserKd.TabStop = false;
            this.txtReadLaserKd.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullLaserKd.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullLaserKd.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullLaserKd.Name = "btnPullLaserKd";
            this.btnPullLaserKd.TabIndex = 14;
            this.btnPullLaserKd.TabStop = false;
            this.btnPullLaserKd.Tag = "laser_kd";
            this.btnPullLaserKd.Text = "Pull";
            this.btnPullLaserKd.UseVisualStyleBackColor = true;
            this.btnPullLaserKd.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRLaserRef.AutoSize = false;
            this.lblRLaserRef.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRLaserRef.Name = "lblRLaserRef";
            this.lblRLaserRef.TabIndex = 15;
            this.lblRLaserRef.Text = "Laser setpoint";
            this.lblRLaserRef.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadLaserRef.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadLaserRef.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadLaserRef.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadLaserRef.Name = "txtReadLaserRef";
            this.txtReadLaserRef.ReadOnly = true;
            this.txtReadLaserRef.Size = new System.Drawing.Size(90, 23);
            this.txtReadLaserRef.TabIndex = 16;
            this.txtReadLaserRef.TabStop = false;
            this.txtReadLaserRef.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullLaserRef.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullLaserRef.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullLaserRef.Name = "btnPullLaserRef";
            this.btnPullLaserRef.TabIndex = 17;
            this.btnPullLaserRef.TabStop = false;
            this.btnPullLaserRef.Tag = "laser_ref";
            this.btnPullLaserRef.Text = "Pull";
            this.btnPullLaserRef.UseVisualStyleBackColor = true;
            this.btnPullLaserRef.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRCavityRef.AutoSize = false;
            this.lblRCavityRef.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRCavityRef.Name = "lblRCavityRef";
            this.lblRCavityRef.TabIndex = 18;
            this.lblRCavityRef.Text = "Cavity setpoint";
            this.lblRCavityRef.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadCavityRef.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadCavityRef.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadCavityRef.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadCavityRef.Name = "txtReadCavityRef";
            this.txtReadCavityRef.ReadOnly = true;
            this.txtReadCavityRef.Size = new System.Drawing.Size(90, 23);
            this.txtReadCavityRef.TabIndex = 19;
            this.txtReadCavityRef.TabStop = false;
            this.txtReadCavityRef.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullCavityRef.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullCavityRef.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullCavityRef.Name = "btnPullCavityRef";
            this.btnPullCavityRef.TabIndex = 20;
            this.btnPullCavityRef.TabStop = false;
            this.btnPullCavityRef.Tag = "cavity_ref";
            this.btnPullCavityRef.Text = "Pull";
            this.btnPullCavityRef.UseVisualStyleBackColor = true;
            this.btnPullCavityRef.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRThreshHigh.AutoSize = false;
            this.lblRThreshHigh.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRThreshHigh.Name = "lblRThreshHigh";
            this.lblRThreshHigh.TabIndex = 21;
            this.lblRThreshHigh.Text = "High threshold";
            this.lblRThreshHigh.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadThreshHigh.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadThreshHigh.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadThreshHigh.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadThreshHigh.Name = "txtReadThreshHigh";
            this.txtReadThreshHigh.ReadOnly = true;
            this.txtReadThreshHigh.Size = new System.Drawing.Size(90, 23);
            this.txtReadThreshHigh.TabIndex = 22;
            this.txtReadThreshHigh.TabStop = false;
            this.txtReadThreshHigh.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullThreshHigh.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullThreshHigh.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullThreshHigh.Name = "btnPullThreshHigh";
            this.btnPullThreshHigh.TabIndex = 23;
            this.btnPullThreshHigh.TabStop = false;
            this.btnPullThreshHigh.Tag = "threshold_high";
            this.btnPullThreshHigh.Text = "Pull";
            this.btnPullThreshHigh.UseVisualStyleBackColor = true;
            this.btnPullThreshHigh.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRThreshLow.AutoSize = false;
            this.lblRThreshLow.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRThreshLow.Name = "lblRThreshLow";
            this.lblRThreshLow.TabIndex = 24;
            this.lblRThreshLow.Text = "Low threshold";
            this.lblRThreshLow.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadThreshLow.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadThreshLow.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadThreshLow.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadThreshLow.Name = "txtReadThreshLow";
            this.txtReadThreshLow.ReadOnly = true;
            this.txtReadThreshLow.Size = new System.Drawing.Size(90, 23);
            this.txtReadThreshLow.TabIndex = 25;
            this.txtReadThreshLow.TabStop = false;
            this.txtReadThreshLow.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullThreshLow.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullThreshLow.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullThreshLow.Name = "btnPullThreshLow";
            this.btnPullThreshLow.TabIndex = 26;
            this.btnPullThreshLow.TabStop = false;
            this.btnPullThreshLow.Tag = "threshold_low";
            this.btnPullThreshLow.Text = "Pull";
            this.btnPullThreshLow.UseVisualStyleBackColor = true;
            this.btnPullThreshLow.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRStride.AutoSize = false;
            this.lblRStride.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRStride.Name = "lblRStride";
            this.lblRStride.TabIndex = 27;
            this.lblRStride.Text = "Search stride";
            this.lblRStride.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadStride.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadStride.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadStride.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadStride.Name = "txtReadStride";
            this.txtReadStride.ReadOnly = true;
            this.txtReadStride.Size = new System.Drawing.Size(90, 23);
            this.txtReadStride.TabIndex = 28;
            this.txtReadStride.TabStop = false;
            this.txtReadStride.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullStride.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullStride.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullStride.Name = "btnPullStride";
            this.btnPullStride.TabIndex = 29;
            this.btnPullStride.TabStop = false;
            this.btnPullStride.Tag = "stride";
            this.btnPullStride.Text = "Pull";
            this.btnPullStride.UseVisualStyleBackColor = true;
            this.btnPullStride.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRRoiHalf.AutoSize = false;
            this.lblRRoiHalf.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRRoiHalf.Name = "lblRRoiHalf";
            this.lblRRoiHalf.TabIndex = 30;
            this.lblRRoiHalf.Text = "ROI half width";
            this.lblRRoiHalf.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadRoiHalf.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadRoiHalf.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadRoiHalf.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadRoiHalf.Name = "txtReadRoiHalf";
            this.txtReadRoiHalf.ReadOnly = true;
            this.txtReadRoiHalf.Size = new System.Drawing.Size(90, 23);
            this.txtReadRoiHalf.TabIndex = 31;
            this.txtReadRoiHalf.TabStop = false;
            this.txtReadRoiHalf.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullRoiHalf.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullRoiHalf.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullRoiHalf.Name = "btnPullRoiHalf";
            this.btnPullRoiHalf.TabIndex = 32;
            this.btnPullRoiHalf.TabStop = false;
            this.btnPullRoiHalf.Tag = "roi_half";
            this.btnPullRoiHalf.Text = "Pull";
            this.btnPullRoiHalf.UseVisualStyleBackColor = true;
            this.btnPullRoiHalf.Click += new System.EventHandler(this.btnPullValue_Click);

            this.lblRFitHalf.AutoSize = false;
            this.lblRFitHalf.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRFitHalf.Name = "lblRFitHalf";
            this.lblRFitHalf.TabIndex = 33;
            this.lblRFitHalf.Text = "Fit half width";
            this.lblRFitHalf.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtReadFitHalf.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtReadFitHalf.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtReadFitHalf.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtReadFitHalf.Name = "txtReadFitHalf";
            this.txtReadFitHalf.ReadOnly = true;
            this.txtReadFitHalf.Size = new System.Drawing.Size(90, 23);
            this.txtReadFitHalf.TabIndex = 34;
            this.txtReadFitHalf.TabStop = false;
            this.txtReadFitHalf.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnPullFitHalf.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullFitHalf.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnPullFitHalf.Name = "btnPullFitHalf";
            this.btnPullFitHalf.TabIndex = 35;
            this.btnPullFitHalf.TabStop = false;
            this.btnPullFitHalf.Tag = "fit_half";
            this.btnPullFitHalf.Text = "Pull";
            this.btnPullFitHalf.UseVisualStyleBackColor = true;
            this.btnPullFitHalf.Click += new System.EventHandler(this.btnPullValue_Click);

            this.btnPullAll.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnPullAll.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnPullAll.Name = "btnPullAll";
            this.btnPullAll.TabIndex = 36;
            this.btnPullAll.Text = "Pull all board values into the edit fields";
            this.btnPullAll.UseVisualStyleBackColor = true;
            this.btnPullAll.Click += new System.EventHandler(this.btnPullAll_Click);

            this.lblBoardState.AutoSize = false;
            this.lblBoardState.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblBoardState.Name = "lblBoardState";
            this.lblBoardState.TabIndex = 37;
            this.lblBoardState.Text = "Board state";
            this.lblBoardState.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtBoardState.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtBoardState.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtBoardState.Multiline = true;
            this.txtBoardState.Name = "txtBoardState";
            this.txtBoardState.ReadOnly = true;
            this.txtBoardState.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtBoardState.TabIndex = 38;
            this.txtBoardState.TabStop = false;
            this.txtBoardState.WordWrap = false;

            this.tlpRead.Controls.Add(this.lblRCavityKp, 0, 0);
            this.tlpRead.Controls.Add(this.txtReadCavityKp, 1, 0);
            this.tlpRead.Controls.Add(this.btnPullCavityKp, 2, 0);
            this.tlpRead.Controls.Add(this.lblRCavityKi, 0, 1);
            this.tlpRead.Controls.Add(this.txtReadCavityKi, 1, 1);
            this.tlpRead.Controls.Add(this.btnPullCavityKi, 2, 1);
            this.tlpRead.Controls.Add(this.lblRLaserKp, 0, 2);
            this.tlpRead.Controls.Add(this.txtReadLaserKp, 1, 2);
            this.tlpRead.Controls.Add(this.btnPullLaserKp, 2, 2);
            this.tlpRead.Controls.Add(this.lblRLaserKi, 0, 3);
            this.tlpRead.Controls.Add(this.txtReadLaserKi, 1, 3);
            this.tlpRead.Controls.Add(this.btnPullLaserKi, 2, 3);
            this.tlpRead.Controls.Add(this.lblRLaserKd, 0, 4);
            this.tlpRead.Controls.Add(this.txtReadLaserKd, 1, 4);
            this.tlpRead.Controls.Add(this.btnPullLaserKd, 2, 4);
            this.tlpRead.Controls.Add(this.lblRLaserRef, 0, 5);
            this.tlpRead.Controls.Add(this.txtReadLaserRef, 1, 5);
            this.tlpRead.Controls.Add(this.btnPullLaserRef, 2, 5);
            this.tlpRead.Controls.Add(this.lblRCavityRef, 0, 6);
            this.tlpRead.Controls.Add(this.txtReadCavityRef, 1, 6);
            this.tlpRead.Controls.Add(this.btnPullCavityRef, 2, 6);
            this.tlpRead.Controls.Add(this.lblRThreshHigh, 0, 7);
            this.tlpRead.Controls.Add(this.txtReadThreshHigh, 1, 7);
            this.tlpRead.Controls.Add(this.btnPullThreshHigh, 2, 7);
            this.tlpRead.Controls.Add(this.lblRThreshLow, 0, 8);
            this.tlpRead.Controls.Add(this.txtReadThreshLow, 1, 8);
            this.tlpRead.Controls.Add(this.btnPullThreshLow, 2, 8);
            this.tlpRead.Controls.Add(this.lblRStride, 0, 9);
            this.tlpRead.Controls.Add(this.txtReadStride, 1, 9);
            this.tlpRead.Controls.Add(this.btnPullStride, 2, 9);
            this.tlpRead.Controls.Add(this.lblRRoiHalf, 0, 10);
            this.tlpRead.Controls.Add(this.txtReadRoiHalf, 1, 10);
            this.tlpRead.Controls.Add(this.btnPullRoiHalf, 2, 10);
            this.tlpRead.Controls.Add(this.lblRFitHalf, 0, 11);
            this.tlpRead.Controls.Add(this.txtReadFitHalf, 1, 11);
            this.tlpRead.Controls.Add(this.btnPullFitHalf, 2, 11);
            this.tlpRead.Controls.Add(this.btnPullAll, 0, 12);
            this.tlpRead.Controls.Add(this.lblBoardState, 0, 13);
            this.tlpRead.Controls.Add(this.txtBoardState, 0, 14);
            this.tlpRead.SetColumnSpan(this.btnPullAll, 3);
            this.tlpRead.SetColumnSpan(this.lblBoardState, 3);
            this.tlpRead.SetColumnSpan(this.txtBoardState, 3);
            this.grpRead.Controls.Add(this.tlpRead);

            // =============================================================== tlpChart
            this.tlpChart.ColumnCount = 1;
            this.tlpChart.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpChart.RowCount = 2;
            this.tlpChart.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpChart.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 250F));
            this.tlpChart.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpChart.Margin = new System.Windows.Forms.Padding(0);
            this.tlpChart.Name = "tlpChart";
            this.tlpChart.TabIndex = 3;

            this.grpChart.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpChart.Name = "grpChart";
            this.grpChart.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpChart.TabIndex = 0;
            this.grpChart.TabStop = false;
            this.grpChart.Text = "Peak time chart";

            this.formsPlot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.formsPlot.Name = "formsPlot";
            this.formsPlot.TabIndex = 0;

            this.grpChart.Controls.Add(this.formsPlot);

            this.tlpReadouts.ColumnCount = 3;
            this.tlpReadouts.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 42F));
            this.tlpReadouts.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tlpReadouts.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 38F));
            this.tlpReadouts.RowCount = 1;
            this.tlpReadouts.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpReadouts.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpReadouts.Margin = new System.Windows.Forms.Padding(0);
            this.tlpReadouts.Name = "tlpReadouts";
            this.tlpReadouts.TabIndex = 1;

            // --------------------------------------------------------------- grpPeaks
            this.grpPeaks.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpPeaks.Name = "grpPeaks";
            this.grpPeaks.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpPeaks.TabIndex = 0;
            this.grpPeaks.TabStop = false;
            this.grpPeaks.Text = "Peak times (us)";

            this.tlpPeaks.ColumnCount = 3;
            this.tlpPeaks.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 62F));
            this.tlpPeaks.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpPeaks.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 48F));
            this.tlpPeaks.RowCount = 8;
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpPeaks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpPeaks.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpPeaks.Name = "tlpPeaks";
            this.tlpPeaks.TabIndex = 0;

            this.lblPeak1.AutoSize = false;
            this.lblPeak1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPeak1.Name = "lblPeak1";
            this.lblPeak1.TabIndex = 0;
            this.lblPeak1.Text = "1  up M1";
            this.lblPeak1.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPeak2.AutoSize = false;
            this.lblPeak2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPeak2.Name = "lblPeak2";
            this.lblPeak2.TabIndex = 1;
            this.lblPeak2.Text = "2  up S";
            this.lblPeak2.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPeak3.AutoSize = false;
            this.lblPeak3.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPeak3.Name = "lblPeak3";
            this.lblPeak3.TabIndex = 2;
            this.lblPeak3.Text = "3  up M2";
            this.lblPeak3.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPeak4.AutoSize = false;
            this.lblPeak4.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPeak4.Name = "lblPeak4";
            this.lblPeak4.TabIndex = 3;
            this.lblPeak4.Text = "4  dn M1";
            this.lblPeak4.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPeak5.AutoSize = false;
            this.lblPeak5.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPeak5.Name = "lblPeak5";
            this.lblPeak5.TabIndex = 4;
            this.lblPeak5.Text = "5  dn S";
            this.lblPeak5.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPeak6.AutoSize = false;
            this.lblPeak6.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPeak6.Name = "lblPeak6";
            this.lblPeak6.TabIndex = 5;
            this.lblPeak6.Text = "6  dn M2";
            this.lblPeak6.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtPeak1.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPeak1.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPeak1.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPeak1.Name = "txtPeak1";
            this.txtPeak1.ReadOnly = true;
            this.txtPeak1.Size = new System.Drawing.Size(70, 23);
            this.txtPeak1.TabIndex = 6;
            this.txtPeak1.TabStop = false;
            this.txtPeak1.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPeak2.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPeak2.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPeak2.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPeak2.Name = "txtPeak2";
            this.txtPeak2.ReadOnly = true;
            this.txtPeak2.Size = new System.Drawing.Size(70, 23);
            this.txtPeak2.TabIndex = 7;
            this.txtPeak2.TabStop = false;
            this.txtPeak2.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPeak3.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPeak3.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPeak3.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPeak3.Name = "txtPeak3";
            this.txtPeak3.ReadOnly = true;
            this.txtPeak3.Size = new System.Drawing.Size(70, 23);
            this.txtPeak3.TabIndex = 8;
            this.txtPeak3.TabStop = false;
            this.txtPeak3.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPeak4.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPeak4.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPeak4.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPeak4.Name = "txtPeak4";
            this.txtPeak4.ReadOnly = true;
            this.txtPeak4.Size = new System.Drawing.Size(70, 23);
            this.txtPeak4.TabIndex = 9;
            this.txtPeak4.TabStop = false;
            this.txtPeak4.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPeak5.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPeak5.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPeak5.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPeak5.Name = "txtPeak5";
            this.txtPeak5.ReadOnly = true;
            this.txtPeak5.Size = new System.Drawing.Size(70, 23);
            this.txtPeak5.TabIndex = 10;
            this.txtPeak5.TabStop = false;
            this.txtPeak5.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPeak6.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPeak6.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPeak6.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPeak6.Name = "txtPeak6";
            this.txtPeak6.ReadOnly = true;
            this.txtPeak6.Size = new System.Drawing.Size(70, 23);
            this.txtPeak6.TabIndex = 11;
            this.txtPeak6.TabStop = false;
            this.txtPeak6.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.btnCopyPeak1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCopyPeak1.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnCopyPeak1.Name = "btnCopyPeak1";
            this.btnCopyPeak1.TabIndex = 12;
            this.btnCopyPeak1.TabStop = false;
            this.btnCopyPeak1.Tag = "0";
            this.btnCopyPeak1.Text = "Copy";
            this.btnCopyPeak1.UseVisualStyleBackColor = true;
            this.btnCopyPeak1.Click += new System.EventHandler(this.btnCopyPeak_Click);

            this.btnCopyPeak2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCopyPeak2.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnCopyPeak2.Name = "btnCopyPeak2";
            this.btnCopyPeak2.TabIndex = 13;
            this.btnCopyPeak2.TabStop = false;
            this.btnCopyPeak2.Tag = "1";
            this.btnCopyPeak2.Text = "Copy";
            this.btnCopyPeak2.UseVisualStyleBackColor = true;
            this.btnCopyPeak2.Click += new System.EventHandler(this.btnCopyPeak_Click);

            this.btnCopyPeak3.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCopyPeak3.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnCopyPeak3.Name = "btnCopyPeak3";
            this.btnCopyPeak3.TabIndex = 14;
            this.btnCopyPeak3.TabStop = false;
            this.btnCopyPeak3.Tag = "2";
            this.btnCopyPeak3.Text = "Copy";
            this.btnCopyPeak3.UseVisualStyleBackColor = true;
            this.btnCopyPeak3.Click += new System.EventHandler(this.btnCopyPeak_Click);

            this.btnCopyPeak4.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCopyPeak4.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnCopyPeak4.Name = "btnCopyPeak4";
            this.btnCopyPeak4.TabIndex = 15;
            this.btnCopyPeak4.TabStop = false;
            this.btnCopyPeak4.Tag = "3";
            this.btnCopyPeak4.Text = "Copy";
            this.btnCopyPeak4.UseVisualStyleBackColor = true;
            this.btnCopyPeak4.Click += new System.EventHandler(this.btnCopyPeak_Click);

            this.btnCopyPeak5.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCopyPeak5.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnCopyPeak5.Name = "btnCopyPeak5";
            this.btnCopyPeak5.TabIndex = 16;
            this.btnCopyPeak5.TabStop = false;
            this.btnCopyPeak5.Tag = "4";
            this.btnCopyPeak5.Text = "Copy";
            this.btnCopyPeak5.UseVisualStyleBackColor = true;
            this.btnCopyPeak5.Click += new System.EventHandler(this.btnCopyPeak_Click);

            this.btnCopyPeak6.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCopyPeak6.Margin = new System.Windows.Forms.Padding(2, 2, 2, 2);
            this.btnCopyPeak6.Name = "btnCopyPeak6";
            this.btnCopyPeak6.TabIndex = 17;
            this.btnCopyPeak6.TabStop = false;
            this.btnCopyPeak6.Tag = "5";
            this.btnCopyPeak6.Text = "Copy";
            this.btnCopyPeak6.UseVisualStyleBackColor = true;
            this.btnCopyPeak6.Click += new System.EventHandler(this.btnCopyPeak_Click);

            this.btnCopyAllPeaks.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnCopyAllPeaks.Margin = new System.Windows.Forms.Padding(3, 3, 3, 3);
            this.btnCopyAllPeaks.Name = "btnCopyAllPeaks";
            this.btnCopyAllPeaks.TabIndex = 18;
            this.btnCopyAllPeaks.Text = "All";
            this.btnCopyAllPeaks.UseVisualStyleBackColor = true;
            this.btnCopyAllPeaks.Click += new System.EventHandler(this.btnCopyAllPeaks_Click);

            this.tlpPeaks.Controls.Add(this.lblPeak1, 0, 0);
            this.tlpPeaks.Controls.Add(this.txtPeak1, 1, 0);
            this.tlpPeaks.Controls.Add(this.btnCopyPeak1, 2, 0);
            this.tlpPeaks.Controls.Add(this.lblPeak2, 0, 1);
            this.tlpPeaks.Controls.Add(this.txtPeak2, 1, 1);
            this.tlpPeaks.Controls.Add(this.btnCopyPeak2, 2, 1);
            this.tlpPeaks.Controls.Add(this.lblPeak3, 0, 2);
            this.tlpPeaks.Controls.Add(this.txtPeak3, 1, 2);
            this.tlpPeaks.Controls.Add(this.btnCopyPeak3, 2, 2);
            this.tlpPeaks.Controls.Add(this.lblPeak4, 0, 3);
            this.tlpPeaks.Controls.Add(this.txtPeak4, 1, 3);
            this.tlpPeaks.Controls.Add(this.btnCopyPeak4, 2, 3);
            this.tlpPeaks.Controls.Add(this.lblPeak5, 0, 4);
            this.tlpPeaks.Controls.Add(this.txtPeak5, 1, 4);
            this.tlpPeaks.Controls.Add(this.btnCopyPeak5, 2, 4);
            this.tlpPeaks.Controls.Add(this.lblPeak6, 0, 5);
            this.tlpPeaks.Controls.Add(this.txtPeak6, 1, 5);
            this.tlpPeaks.Controls.Add(this.btnCopyPeak6, 2, 5);
            this.tlpPeaks.Controls.Add(this.btnCopyAllPeaks, 0, 6);
            this.tlpPeaks.SetColumnSpan(this.btnCopyAllPeaks, 3);
            this.grpPeaks.Controls.Add(this.tlpPeaks);

            // -------------------------------------------------------------- grpPoints
            this.grpPoints.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpPoints.Name = "grpPoints";
            this.grpPoints.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpPoints.TabIndex = 1;
            this.grpPoints.TabStop = false;
            this.grpPoints.Text = "Points per peak";

            this.tlpPoints.ColumnCount = 2;
            this.tlpPoints.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 32F));
            this.tlpPoints.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpPoints.RowCount = 9;
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            this.tlpPoints.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpPoints.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpPoints.Name = "tlpPoints";
            this.tlpPoints.TabIndex = 0;

            this.lblPoint1.AutoSize = false;
            this.lblPoint1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPoint1.Name = "lblPoint1";
            this.lblPoint1.TabIndex = 0;
            this.lblPoint1.Text = "P1";
            this.lblPoint1.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPoint2.AutoSize = false;
            this.lblPoint2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPoint2.Name = "lblPoint2";
            this.lblPoint2.TabIndex = 1;
            this.lblPoint2.Text = "P2";
            this.lblPoint2.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPoint3.AutoSize = false;
            this.lblPoint3.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPoint3.Name = "lblPoint3";
            this.lblPoint3.TabIndex = 2;
            this.lblPoint3.Text = "P3";
            this.lblPoint3.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPoint4.AutoSize = false;
            this.lblPoint4.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPoint4.Name = "lblPoint4";
            this.lblPoint4.TabIndex = 3;
            this.lblPoint4.Text = "P4";
            this.lblPoint4.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPoint5.AutoSize = false;
            this.lblPoint5.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPoint5.Name = "lblPoint5";
            this.lblPoint5.TabIndex = 4;
            this.lblPoint5.Text = "P5";
            this.lblPoint5.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPoint6.AutoSize = false;
            this.lblPoint6.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPoint6.Name = "lblPoint6";
            this.lblPoint6.TabIndex = 5;
            this.lblPoint6.Text = "P6";
            this.lblPoint6.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtPoints1.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPoints1.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPoints1.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPoints1.Name = "txtPoints1";
            this.txtPoints1.ReadOnly = true;
            this.txtPoints1.Size = new System.Drawing.Size(50, 23);
            this.txtPoints1.TabIndex = 6;
            this.txtPoints1.TabStop = false;
            this.txtPoints1.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPoints2.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPoints2.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPoints2.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPoints2.Name = "txtPoints2";
            this.txtPoints2.ReadOnly = true;
            this.txtPoints2.Size = new System.Drawing.Size(50, 23);
            this.txtPoints2.TabIndex = 7;
            this.txtPoints2.TabStop = false;
            this.txtPoints2.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPoints3.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPoints3.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPoints3.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPoints3.Name = "txtPoints3";
            this.txtPoints3.ReadOnly = true;
            this.txtPoints3.Size = new System.Drawing.Size(50, 23);
            this.txtPoints3.TabIndex = 8;
            this.txtPoints3.TabStop = false;
            this.txtPoints3.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPoints4.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPoints4.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPoints4.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPoints4.Name = "txtPoints4";
            this.txtPoints4.ReadOnly = true;
            this.txtPoints4.Size = new System.Drawing.Size(50, 23);
            this.txtPoints4.TabIndex = 9;
            this.txtPoints4.TabStop = false;
            this.txtPoints4.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPoints5.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPoints5.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPoints5.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPoints5.Name = "txtPoints5";
            this.txtPoints5.ReadOnly = true;
            this.txtPoints5.Size = new System.Drawing.Size(50, 23);
            this.txtPoints5.TabIndex = 10;
            this.txtPoints5.TabStop = false;
            this.txtPoints5.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.txtPoints6.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtPoints6.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtPoints6.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtPoints6.Name = "txtPoints6";
            this.txtPoints6.ReadOnly = true;
            this.txtPoints6.Size = new System.Drawing.Size(50, 23);
            this.txtPoints6.TabIndex = 11;
            this.txtPoints6.TabStop = false;
            this.txtPoints6.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblLastPeak.AutoSize = false;
            this.lblLastPeak.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblLastPeak.Name = "lblLastPeak";
            this.lblLastPeak.TabIndex = 12;
            this.lblLastPeak.Text = "Last peak: -";
            this.lblLastPeak.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.lblPointsPerPeak.AutoSize = false;
            this.lblPointsPerPeak.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblPointsPerPeak.Name = "lblPointsPerPeak";
            this.lblPointsPerPeak.TabIndex = 13;
            this.lblPointsPerPeak.Text = "Points per peak: -";
            this.lblPointsPerPeak.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.tlpPoints.Controls.Add(this.lblPoint1, 0, 0);
            this.tlpPoints.Controls.Add(this.txtPoints1, 1, 0);
            this.tlpPoints.Controls.Add(this.lblPoint2, 0, 1);
            this.tlpPoints.Controls.Add(this.txtPoints2, 1, 1);
            this.tlpPoints.Controls.Add(this.lblPoint3, 0, 2);
            this.tlpPoints.Controls.Add(this.txtPoints3, 1, 2);
            this.tlpPoints.Controls.Add(this.lblPoint4, 0, 3);
            this.tlpPoints.Controls.Add(this.txtPoints4, 1, 3);
            this.tlpPoints.Controls.Add(this.lblPoint5, 0, 4);
            this.tlpPoints.Controls.Add(this.txtPoints5, 1, 4);
            this.tlpPoints.Controls.Add(this.lblPoint6, 0, 5);
            this.tlpPoints.Controls.Add(this.txtPoints6, 1, 5);
            this.tlpPoints.Controls.Add(this.lblLastPeak, 0, 6);
            this.tlpPoints.Controls.Add(this.lblPointsPerPeak, 0, 7);
            this.tlpPoints.SetColumnSpan(this.lblLastPeak, 2);
            this.tlpPoints.SetColumnSpan(this.lblPointsPerPeak, 2);
            this.grpPoints.Controls.Add(this.tlpPoints);

            // ------------------------------------------------------------- grpSignals
            this.grpSignals.Dock = System.Windows.Forms.DockStyle.Fill;
            this.grpSignals.Name = "grpSignals";
            this.grpSignals.Padding = new System.Windows.Forms.Padding(6, 3, 6, 6);
            this.grpSignals.TabIndex = 2;
            this.grpSignals.TabStop = false;
            this.grpSignals.Text = "Errors && outputs";

            this.tlpSignals.ColumnCount = 2;
            this.tlpSignals.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 78F));
            this.tlpSignals.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpSignals.RowCount = 8;
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 27F));
            this.tlpSignals.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tlpSignals.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tlpSignals.Name = "tlpSignals";
            this.tlpSignals.TabIndex = 0;

            this.lblLaserErrorCap.AutoSize = false;
            this.lblLaserErrorCap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblLaserErrorCap.Name = "lblLaserErrorCap";
            this.lblLaserErrorCap.TabIndex = 0;
            this.lblLaserErrorCap.Text = "Laser error";
            this.lblLaserErrorCap.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtLaserError.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtLaserError.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtLaserError.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtLaserError.Name = "txtLaserError";
            this.txtLaserError.ReadOnly = true;
            this.txtLaserError.Size = new System.Drawing.Size(80, 23);
            this.txtLaserError.TabIndex = 1;
            this.txtLaserError.TabStop = false;
            this.txtLaserError.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblCavityErrorCap.AutoSize = false;
            this.lblCavityErrorCap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblCavityErrorCap.Name = "lblCavityErrorCap";
            this.lblCavityErrorCap.TabIndex = 2;
            this.lblCavityErrorCap.Text = "Cavity error";
            this.lblCavityErrorCap.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtCavityError.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtCavityError.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtCavityError.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtCavityError.Name = "txtCavityError";
            this.txtCavityError.ReadOnly = true;
            this.txtCavityError.Size = new System.Drawing.Size(80, 23);
            this.txtCavityError.TabIndex = 3;
            this.txtCavityError.TabStop = false;
            this.txtCavityError.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblRFinalCap.AutoSize = false;
            this.lblRFinalCap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRFinalCap.Name = "lblRFinalCap";
            this.lblRFinalCap.TabIndex = 4;
            this.lblRFinalCap.Text = "r_final";
            this.lblRFinalCap.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtRFinal.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtRFinal.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtRFinal.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtRFinal.Name = "txtRFinal";
            this.txtRFinal.ReadOnly = true;
            this.txtRFinal.Size = new System.Drawing.Size(80, 23);
            this.txtRFinal.TabIndex = 5;
            this.txtRFinal.TabStop = false;
            this.txtRFinal.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblRUpCap.AutoSize = false;
            this.lblRUpCap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRUpCap.Name = "lblRUpCap";
            this.lblRUpCap.TabIndex = 6;
            this.lblRUpCap.Text = "r_up";
            this.lblRUpCap.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtRUp.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtRUp.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtRUp.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtRUp.Name = "txtRUp";
            this.txtRUp.ReadOnly = true;
            this.txtRUp.Size = new System.Drawing.Size(80, 23);
            this.txtRUp.TabIndex = 7;
            this.txtRUp.TabStop = false;
            this.txtRUp.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblRDnCap.AutoSize = false;
            this.lblRDnCap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblRDnCap.Name = "lblRDnCap";
            this.lblRDnCap.TabIndex = 8;
            this.lblRDnCap.Text = "r_dn";
            this.lblRDnCap.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtRDn.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtRDn.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtRDn.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtRDn.Name = "txtRDn";
            this.txtRDn.ReadOnly = true;
            this.txtRDn.Size = new System.Drawing.Size(80, 23);
            this.txtRDn.TabIndex = 9;
            this.txtRDn.TabStop = false;
            this.txtRDn.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblCavityOutCap.AutoSize = false;
            this.lblCavityOutCap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblCavityOutCap.Name = "lblCavityOutCap";
            this.lblCavityOutCap.TabIndex = 10;
            this.lblCavityOutCap.Text = "Cavity mV";
            this.lblCavityOutCap.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtCavityOut.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtCavityOut.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtCavityOut.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtCavityOut.Name = "txtCavityOut";
            this.txtCavityOut.ReadOnly = true;
            this.txtCavityOut.Size = new System.Drawing.Size(80, 23);
            this.txtCavityOut.TabIndex = 11;
            this.txtCavityOut.TabStop = false;
            this.txtCavityOut.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.lblLaserOutCap.AutoSize = false;
            this.lblLaserOutCap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblLaserOutCap.Name = "lblLaserOutCap";
            this.lblLaserOutCap.TabIndex = 12;
            this.lblLaserOutCap.Text = "Laser mV";
            this.lblLaserOutCap.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;

            this.txtLaserOut.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            this.txtLaserOut.BackColor = System.Drawing.Color.FromArgb(242, 242, 242);
            this.txtLaserOut.Margin = new System.Windows.Forms.Padding(3, 2, 3, 2);
            this.txtLaserOut.Name = "txtLaserOut";
            this.txtLaserOut.ReadOnly = true;
            this.txtLaserOut.Size = new System.Drawing.Size(80, 23);
            this.txtLaserOut.TabIndex = 13;
            this.txtLaserOut.TabStop = false;
            this.txtLaserOut.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;

            this.tlpSignals.Controls.Add(this.lblLaserErrorCap, 0, 0);
            this.tlpSignals.Controls.Add(this.txtLaserError, 1, 0);
            this.tlpSignals.Controls.Add(this.lblCavityErrorCap, 0, 1);
            this.tlpSignals.Controls.Add(this.txtCavityError, 1, 1);
            this.tlpSignals.Controls.Add(this.lblRFinalCap, 0, 2);
            this.tlpSignals.Controls.Add(this.txtRFinal, 1, 2);
            this.tlpSignals.Controls.Add(this.lblRUpCap, 0, 3);
            this.tlpSignals.Controls.Add(this.txtRUp, 1, 3);
            this.tlpSignals.Controls.Add(this.lblRDnCap, 0, 4);
            this.tlpSignals.Controls.Add(this.txtRDn, 1, 4);
            this.tlpSignals.Controls.Add(this.lblCavityOutCap, 0, 5);
            this.tlpSignals.Controls.Add(this.txtCavityOut, 1, 5);
            this.tlpSignals.Controls.Add(this.lblLaserOutCap, 0, 6);
            this.tlpSignals.Controls.Add(this.txtLaserOut, 1, 6);
            this.grpSignals.Controls.Add(this.tlpSignals);

            this.tlpReadouts.Controls.Add(this.grpPeaks, 0, 0);
            this.tlpReadouts.Controls.Add(this.grpPoints, 1, 0);
            this.tlpReadouts.Controls.Add(this.grpSignals, 2, 0);

            this.tlpChart.Controls.Add(this.grpChart, 0, 0);
            this.tlpChart.Controls.Add(this.tlpReadouts, 0, 1);

            // ================================================================== root
            this.tlpRoot.Controls.Add(this.grpSystem, 0, 0);
            this.tlpRoot.Controls.Add(this.grpModify, 1, 0);
            this.tlpRoot.Controls.Add(this.grpRead, 2, 0);
            this.tlpRoot.Controls.Add(this.tlpChart, 3, 0);

            // ================================================================== form
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1280, 760);
            this.Controls.Add(this.tlpRoot);
            this.MinimumSize = new System.Drawing.Size(1296, 799);
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Scanning Transfer Cavity Lock Monitor";
            this.Load += new System.EventHandler(this.MainForm_Load);
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.MainForm_FormClosing);

            ((System.ComponentModel.ISupportInitialize)(this.numFitHalf)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiHalf)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numStride)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numThreshLow)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numThreshHigh)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numPort)).EndInit();
            this.tlpSignals.ResumeLayout(false);
            this.grpSignals.ResumeLayout(false);
            this.tlpPoints.ResumeLayout(false);
            this.grpPoints.ResumeLayout(false);
            this.tlpPeaks.ResumeLayout(false);
            this.grpPeaks.ResumeLayout(false);
            this.tlpReadouts.ResumeLayout(false);
            this.grpChart.ResumeLayout(false);
            this.tlpChart.ResumeLayout(false);
            this.tlpRead.ResumeLayout(false);
            this.grpRead.ResumeLayout(false);
            this.tlpModifyButtons.ResumeLayout(false);
            this.tlpModify.ResumeLayout(false);
            this.grpModify.ResumeLayout(false);
            this.tlpError.ResumeLayout(false);
            this.grpError.ResumeLayout(false);
            this.tlpSystem.ResumeLayout(false);
            this.grpSystem.ResumeLayout(false);
            this.tlpRoot.ResumeLayout(false);
            this.ResumeLayout(false);
        }
    }
}
