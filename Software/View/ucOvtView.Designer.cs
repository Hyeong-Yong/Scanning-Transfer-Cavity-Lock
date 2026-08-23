namespace OCTOVT_ETHERNET_IEC61850
{
    partial class ucOvtView
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region 구성 요소 디자이너에서 생성한 코드

        /// <summary>
        /// 이 화면은 MainForm 에서 Dock=Fill 로 붙는다(호스트 패널 1188 x 590).
        /// 예전에는 모든 컨트롤이 908 x 366 기준 절대좌표라 좌상단에 몰리고
        /// 오른쪽·아래가 빈 공간으로 남았다. 루트를 TableLayoutPanel 로 두고 Dock 으로 배치한다.
        ///
        /// 배치
        ///   [ 좌측 340px 고정 ]              [ 나머지 전부 ]
        ///     Connection  (84)                 Optical Signal 차트 (50%)
        ///     Run/Acquire (66)                 Voltage 차트        (50%)
        ///     Averaging   (112)
        ///     Fit Result  (28+86+38)
        ///     X/Y axis    (111)
        ///     Controller/Calibration (나머지)
        /// </summary>
        private void InitializeComponent()
        {
            tlpRoot = new TableLayoutPanel();
            tlpLeft = new TableLayoutPanel();
            grpConnection = new GroupBox();
            grpRun = new GroupBox();
            tlpAxis = new TableLayoutPanel();
            pnlWindows = new Panel();
            tlpCharts = new TableLayoutPanel();
            grpWave = new GroupBox();
            pnlWaveBar = new Panel();
            grpTrend = new GroupBox();
            pnlTrendBar = new Panel();
            lblInterface = new Label();
            cmbInterface = new ComboBox();
            lbl_SampleRate = new Label();
            btnOvtRun = new Button();
            BtnOvtAcquire = new Button();
            tableLayoutPanel1 = new TableLayoutPanel();
            label2 = new Label();
            btnOvtAcquireAvg = new Button();
            numUpDown_avgCount = new NumericUpDown();
            lbl_countState = new Label();
            lbl_EstimatedVoltage = new Label();
            groupBox2 = new GroupBox();
            lbl_manualMaxXaxis = new Label();
            lbl_manualMinXaxis = new Label();
            radioBtn_manual_X_axis = new RadioButton();
            numUpDown_Max_Xvalue = new NumericUpDown();
            radioBtn_auto_X_axis = new RadioButton();
            numUpDown_Min_Xvalue = new NumericUpDown();
            groupBox1 = new GroupBox();
            lbl_manualMaxYaxis = new Label();
            radioBtn_manual_Y_axis = new RadioButton();
            lbl_manualMinYaxis = new Label();
            numUpDown_Max_Yvalue = new NumericUpDown();
            radioBtn_auto_Y_axis = new RadioButton();
            numUpDown_Min_Yvalue = new NumericUpDown();
            btnController = new Button();
            btnCalibration = new Button();
            OvtPlot = new ScottPlot.WinForms.FormsPlot();
            btn_saveWaveformCsv = new Button();
            TrendPlot = new ScottPlot.WinForms.FormsPlot();
            chkShowRaw = new CheckBox();
            chkShowKalman = new CheckBox();
            chkShowStabilized = new CheckBox();
            btnClearData = new Button();
            btnClearChart = new Button();
            pnlVoltage = new Panel();
            lblVoltageError = new Label();
            grpVoltageError = new GroupBox();
            lblRatedRatio = new Label();
            numRatedRatio = new NumericUpDown();
            lblPrimaryVoltage = new Label();
            numPrimaryVoltage = new NumericUpDown();
            btnFitResult = new Button();
            btn_saveVoltageChartCsv = new Button();
            tlpRoot.SuspendLayout();
            tlpLeft.SuspendLayout();
            grpConnection.SuspendLayout();
            grpRun.SuspendLayout();
            tableLayoutPanel1.SuspendLayout();
            tlpAxis.SuspendLayout();
            groupBox2.SuspendLayout();
            groupBox1.SuspendLayout();
            pnlWindows.SuspendLayout();
            pnlVoltage.SuspendLayout();
            grpVoltageError.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numRatedRatio).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numPrimaryVoltage).BeginInit();
            tlpCharts.SuspendLayout();
            grpWave.SuspendLayout();
            pnlWaveBar.SuspendLayout();
            grpTrend.SuspendLayout();
            pnlTrendBar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numUpDown_avgCount).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Xvalue).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Xvalue).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Yvalue).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Yvalue).BeginInit();
            SuspendLayout();
            // 
            // tlpRoot
            // 
            tlpRoot.ColumnCount = 2;
            tlpRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340F));
            tlpRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpRoot.Controls.Add(tlpLeft, 0, 0);
            tlpRoot.Controls.Add(tlpCharts, 1, 0);
            tlpRoot.Dock = DockStyle.Fill;
            tlpRoot.Location = new Point(0, 0);
            tlpRoot.Name = "tlpRoot";
            tlpRoot.Padding = new Padding(8);
            tlpRoot.RowCount = 1;
            tlpRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpRoot.Size = new Size(1188, 590);
            tlpRoot.TabIndex = 0;
            // 
            // tlpLeft
            // 
            tlpLeft.ColumnCount = 1;
            tlpLeft.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpLeft.Controls.Add(grpConnection, 0, 0);
            tlpLeft.Controls.Add(grpRun, 0, 1);
            tlpLeft.Controls.Add(tableLayoutPanel1, 0, 2);
            tlpLeft.Controls.Add(pnlVoltage, 0, 3);
            tlpLeft.Controls.Add(grpVoltageError, 0, 4);
            tlpLeft.Controls.Add(tlpAxis, 0, 5);
            tlpLeft.Controls.Add(pnlWindows, 0, 6);
            tlpLeft.Dock = DockStyle.Fill;
            tlpLeft.Margin = new Padding(0, 0, 8, 0);
            tlpLeft.Name = "tlpLeft";
            tlpLeft.RowCount = 7;
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 104F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 111F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpLeft.TabIndex = 0;
            // 
            // grpConnection
            // 
            grpConnection.Controls.Add(lblInterface);
            grpConnection.Controls.Add(cmbInterface);
            grpConnection.Controls.Add(lbl_SampleRate);
            grpConnection.Dock = DockStyle.Fill;
            grpConnection.Margin = new Padding(0, 0, 0, 6);
            grpConnection.Name = "grpConnection";
            grpConnection.TabIndex = 1;
            grpConnection.TabStop = false;
            grpConnection.Text = "Connection";
            // 
            // lblInterface
            // 
            lblInterface.AutoSize = true;
            lblInterface.Name = "lblInterface";
            lblInterface.Size = new Size(56, 15);
            lblInterface.TabIndex = 72;
            lblInterface.Text = "Interface";
            lblInterface.Location = new Point(12, 26);
            // 
            // cmbInterface
            // 
            cmbInterface.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbInterface.DropDownWidth = 260;
            cmbInterface.FormattingEnabled = true;
            cmbInterface.Name = "cmbInterface";
            cmbInterface.TabIndex = 73;
            cmbInterface.DropDown += cmbInterface_DropDown;
            cmbInterface.Location = new Point(78, 22);
            cmbInterface.Size = new Size(240, 23);
            // 
            // lbl_SampleRate
            // 
            lbl_SampleRate.AutoSize = true;
            lbl_SampleRate.FlatStyle = FlatStyle.Flat;
            lbl_SampleRate.Margin = new Padding(2, 0, 2, 0);
            lbl_SampleRate.Name = "lbl_SampleRate";
            lbl_SampleRate.Size = new Size(88, 15);
            lbl_SampleRate.TabIndex = 65;
            lbl_SampleRate.Location = new Point(12, 50);
            lbl_SampleRate.Text = "Sampling Rate: -- Hz";
            // 
            // grpRun
            // 
            grpRun.Controls.Add(btnOvtRun);
            grpRun.Controls.Add(BtnOvtAcquire);
            grpRun.Dock = DockStyle.Fill;
            grpRun.Margin = new Padding(0, 0, 0, 6);
            grpRun.Name = "grpRun";
            grpRun.TabIndex = 2;
            grpRun.TabStop = false;
            grpRun.Text = "Measurement";
            // 
            // btnOvtRun
            // 
            btnOvtRun.Margin = new Padding(2, 1, 2, 1);
            btnOvtRun.Name = "btnOvtRun";
            btnOvtRun.TabIndex = 54;
            btnOvtRun.Text = "Run";
            btnOvtRun.UseVisualStyleBackColor = true;
            btnOvtRun.Click += btnOvtRun_Click;
            btnOvtRun.Location = new Point(12, 18);
            btnOvtRun.Size = new Size(150, 30);
            // 
            // BtnOvtAcquire
            // 
            BtnOvtAcquire.Margin = new Padding(2, 1, 2, 1);
            BtnOvtAcquire.Name = "BtnOvtAcquire";
            BtnOvtAcquire.TabIndex = 66;
            BtnOvtAcquire.Text = "Acquire";
            BtnOvtAcquire.UseVisualStyleBackColor = true;
            BtnOvtAcquire.Click += BtnOvtAcquire_Click;
            BtnOvtAcquire.Location = new Point(170, 18);
            BtnOvtAcquire.Size = new Size(150, 30);
            // 
            // tableLayoutPanel1
            // 
            tableLayoutPanel1.ColumnCount = 1;
            tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel1.Controls.Add(btnOvtAcquireAvg, 0, 1);
            tableLayoutPanel1.Controls.Add(numUpDown_avgCount, 0, 2);
            tableLayoutPanel1.Controls.Add(lbl_countState, 0, 3);
            tableLayoutPanel1.Controls.Add(label2, 0, 0);
            tableLayoutPanel1.Location = new Point(27, 160);
            tableLayoutPanel1.Name = "tableLayoutPanel1";
            tableLayoutPanel1.RowCount = 4;
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
            tableLayoutPanel1.Size = new Size(213, 100);
            tableLayoutPanel1.TabIndex = 57;
            tableLayoutPanel1.Dock = DockStyle.Fill;
            tableLayoutPanel1.Margin = new Padding(0, 0, 0, 6);
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.BackColor = SystemColors.ActiveCaption;
            label2.Dock = DockStyle.Fill;
            label2.Location = new Point(3, 0);
            label2.Name = "label2";
            label2.Size = new Size(207, 20);
            label2.TabIndex = 37;
            label2.Text = "Averaging";
            label2.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // btnOvtAcquireAvg
            // 
            btnOvtAcquireAvg.Dock = DockStyle.Fill;
            btnOvtAcquireAvg.Location = new Point(2, 21);
            btnOvtAcquireAvg.Margin = new Padding(2, 1, 2, 1);
            btnOvtAcquireAvg.Name = "btnOvtAcquireAvg";
            btnOvtAcquireAvg.Size = new Size(209, 28);
            btnOvtAcquireAvg.TabIndex = 33;
            btnOvtAcquireAvg.Text = "Acquire (averaged)";
            btnOvtAcquireAvg.UseVisualStyleBackColor = true;
            btnOvtAcquireAvg.Click += btnOvtAcquireAvg_Click;
            // 
            // numUpDown_avgCount
            // 
            numUpDown_avgCount.Dock = DockStyle.Fill;
            numUpDown_avgCount.Location = new Point(3, 53);
            numUpDown_avgCount.Maximum = new decimal(new int[] { 100, 0, 0, 0 });
            numUpDown_avgCount.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            numUpDown_avgCount.Value = new decimal(new int[] { 10, 0, 0, 0 });
            numUpDown_avgCount.Name = "numUpDown_avgCount";
            numUpDown_avgCount.Size = new Size(207, 23);
            numUpDown_avgCount.TabIndex = 35;
            numUpDown_avgCount.TextAlign = HorizontalAlignment.Center;
            // 
            // lbl_countState
            // 
            lbl_countState.AutoSize = true;
            lbl_countState.Dock = DockStyle.Fill;
            lbl_countState.Location = new Point(3, 80);
            lbl_countState.Name = "lbl_countState";
            lbl_countState.Size = new Size(207, 20);
            lbl_countState.TabIndex = 36;
            lbl_countState.Text = "Count : 0";
            lbl_countState.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lbl_EstimatedVoltage
            // 
            lbl_EstimatedVoltage.Name = "lbl_EstimatedVoltage";
            lbl_EstimatedVoltage.TabIndex = 68;
            lbl_EstimatedVoltage.Text = "Voltage : --- [kV]";
            lbl_EstimatedVoltage.AutoSize = false;
            lbl_EstimatedVoltage.BackColor = SystemColors.ControlLightLight;
            lbl_EstimatedVoltage.BorderStyle = BorderStyle.FixedSingle;
            lbl_EstimatedVoltage.Dock = DockStyle.Top;
            lbl_EstimatedVoltage.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lbl_EstimatedVoltage.Size = new Size(332, 29);
            lbl_EstimatedVoltage.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // pnlVoltage
            // 
            // Dock 은 나중에 Add 한 컨트롤이 먼저 자리를 차지한다.
            // 오차(Fill)를 먼저 넣고 전압(Top)을 나중에 넣어야 전압이 위로 온다.
            pnlVoltage.Controls.Add(lblVoltageError);
            pnlVoltage.Controls.Add(lbl_EstimatedVoltage);
            pnlVoltage.Dock = DockStyle.Fill;
            pnlVoltage.Margin = new Padding(0, 0, 0, 6);
            pnlVoltage.Name = "pnlVoltage";
            pnlVoltage.TabIndex = 98;
            // 
            // lblVoltageError
            // 
            lblVoltageError.BackColor = SystemColors.ControlLightLight;
            lblVoltageError.BorderStyle = BorderStyle.FixedSingle;
            lblVoltageError.Dock = DockStyle.Fill;
            lblVoltageError.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblVoltageError.Name = "lblVoltageError";
            lblVoltageError.TabIndex = 99;
            lblVoltageError.Text = "Voltage Error : --- [%]";
            lblVoltageError.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // grpVoltageError
            // 
            grpVoltageError.Controls.Add(lblRatedRatio);
            grpVoltageError.Controls.Add(numRatedRatio);
            grpVoltageError.Controls.Add(lblPrimaryVoltage);
            grpVoltageError.Controls.Add(numPrimaryVoltage);
            grpVoltageError.Dock = DockStyle.Fill;
            grpVoltageError.Margin = new Padding(0, 0, 0, 6);
            grpVoltageError.Name = "grpVoltageError";
            grpVoltageError.TabIndex = 100;
            grpVoltageError.TabStop = false;
            grpVoltageError.Text = "Voltage Error   ε% = (Kn × Us − Up) / Up × 100";
            // 
            // lblRatedRatio
            // 
            lblRatedRatio.AutoSize = true;
            lblRatedRatio.Location = new Point(14, 28);
            lblRatedRatio.Name = "lblRatedRatio";
            lblRatedRatio.Size = new Size(120, 15);
            lblRatedRatio.TabIndex = 101;
            lblRatedRatio.Text = "Rated ratio  Kn";
            // 
            // numRatedRatio
            // 
            numRatedRatio.Location = new Point(170, 24);
            numRatedRatio.Name = "numRatedRatio";
            numRatedRatio.Size = new Size(150, 23);
            numRatedRatio.TabIndex = 102;
            numRatedRatio.TextAlign = HorizontalAlignment.Right;
            numRatedRatio.ValueChanged += numVoltageErrorParams_ValueChanged;
            // 
            // lblPrimaryVoltage
            // 
            lblPrimaryVoltage.AutoSize = true;
            lblPrimaryVoltage.Location = new Point(14, 56);
            lblPrimaryVoltage.Name = "lblPrimaryVoltage";
            lblPrimaryVoltage.Size = new Size(120, 15);
            lblPrimaryVoltage.TabIndex = 103;
            lblPrimaryVoltage.Text = "Primary  Up [kV]";
            // 
            // numPrimaryVoltage
            // 
            numPrimaryVoltage.Location = new Point(170, 52);
            numPrimaryVoltage.Name = "numPrimaryVoltage";
            numPrimaryVoltage.Size = new Size(150, 23);
            numPrimaryVoltage.TabIndex = 104;
            numPrimaryVoltage.TextAlign = HorizontalAlignment.Right;
            numPrimaryVoltage.ValueChanged += numVoltageErrorParams_ValueChanged;
            // 
            // btnFitResult
            // 
            btnFitResult.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnFitResult.Location = new Point(0, 38);
            btnFitResult.Name = "btnFitResult";
            btnFitResult.Size = new Size(328, 30);
            btnFitResult.TabIndex = 105;
            btnFitResult.Text = "Fit Result";
            btnFitResult.UseVisualStyleBackColor = true;
            btnFitResult.Click += btnFitResult_Click;
            // 
            // tlpAxis
            // 
            tlpAxis.ColumnCount = 2;
            tlpAxis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpAxis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpAxis.Controls.Add(groupBox2, 0, 0);
            tlpAxis.Controls.Add(groupBox1, 1, 0);
            tlpAxis.Dock = DockStyle.Fill;
            tlpAxis.Margin = new Padding(0, 0, 0, 6);
            tlpAxis.Name = "tlpAxis";
            tlpAxis.RowCount = 1;
            tlpAxis.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpAxis.TabIndex = 6;
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(lbl_manualMaxXaxis);
            groupBox2.Controls.Add(lbl_manualMinXaxis);
            groupBox2.Controls.Add(radioBtn_manual_X_axis);
            groupBox2.Controls.Add(numUpDown_Max_Xvalue);
            groupBox2.Controls.Add(radioBtn_auto_X_axis);
            groupBox2.Controls.Add(numUpDown_Min_Xvalue);
            groupBox2.Location = new Point(749, 31);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(150, 105);
            groupBox2.TabIndex = 61;
            groupBox2.TabStop = false;
            groupBox2.Text = "X-axis [ms]";
            groupBox2.Dock = DockStyle.Fill;
            groupBox2.Margin = new Padding(0, 0, 3, 0);
            // 
            // lbl_manualMaxXaxis
            // 
            lbl_manualMaxXaxis.AutoSize = true;
            lbl_manualMaxXaxis.Location = new Point(22, 75);
            lbl_manualMaxXaxis.Name = "lbl_manualMaxXaxis";
            lbl_manualMaxXaxis.Size = new Size(30, 15);
            lbl_manualMaxXaxis.TabIndex = 47;
            lbl_manualMaxXaxis.Text = "Max";
            // 
            // lbl_manualMinXaxis
            // 
            lbl_manualMinXaxis.AutoSize = true;
            lbl_manualMinXaxis.Location = new Point(22, 46);
            lbl_manualMinXaxis.Name = "lbl_manualMinXaxis";
            lbl_manualMinXaxis.Size = new Size(28, 15);
            lbl_manualMinXaxis.TabIndex = 46;
            lbl_manualMinXaxis.Text = "Min";
            // 
            // radioBtn_manual_X_axis
            // 
            radioBtn_manual_X_axis.AutoSize = true;
            radioBtn_manual_X_axis.Location = new Point(66, 21);
            radioBtn_manual_X_axis.Name = "radioBtn_manual_X_axis";
            radioBtn_manual_X_axis.Size = new Size(65, 19);
            radioBtn_manual_X_axis.TabIndex = 1;
            radioBtn_manual_X_axis.TabStop = true;
            radioBtn_manual_X_axis.Text = "Manual";
            radioBtn_manual_X_axis.UseVisualStyleBackColor = true;
            radioBtn_manual_X_axis.CheckedChanged += radioBtn_ScaleMaxMin_X_CheckedChanged;
            // 
            // numUpDown_Max_Xvalue
            // 
            numUpDown_Max_Xvalue.Location = new Point(62, 73);
            numUpDown_Max_Xvalue.Maximum = new decimal(new int[] { 3500, 0, 0, 0 });
            numUpDown_Max_Xvalue.Name = "numUpDown_Max_Xvalue";
            numUpDown_Max_Xvalue.Size = new Size(69, 23);
            numUpDown_Max_Xvalue.TabIndex = 43;
            numUpDown_Max_Xvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Max_Xvalue.Value = new decimal(new int[] { 1, 0, 0, 0 });
            numUpDown_Max_Xvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            // 
            // radioBtn_auto_X_axis
            // 
            radioBtn_auto_X_axis.AutoSize = true;
            radioBtn_auto_X_axis.Location = new Point(9, 21);
            radioBtn_auto_X_axis.Name = "radioBtn_auto_X_axis";
            radioBtn_auto_X_axis.Size = new Size(51, 19);
            radioBtn_auto_X_axis.TabIndex = 0;
            radioBtn_auto_X_axis.TabStop = true;
            radioBtn_auto_X_axis.Text = "Auto";
            radioBtn_auto_X_axis.UseVisualStyleBackColor = true;
            radioBtn_auto_X_axis.CheckedChanged += radioBtn_ScaleMaxMin_X_CheckedChanged;
            // 
            // numUpDown_Min_Xvalue
            // 
            numUpDown_Min_Xvalue.Location = new Point(62, 44);
            numUpDown_Min_Xvalue.Maximum = new decimal(new int[] { 3499, 0, 0, 0 });
            numUpDown_Min_Xvalue.Name = "numUpDown_Min_Xvalue";
            numUpDown_Min_Xvalue.Size = new Size(69, 23);
            numUpDown_Min_Xvalue.TabIndex = 42;
            numUpDown_Min_Xvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Min_Xvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(lbl_manualMaxYaxis);
            groupBox1.Controls.Add(radioBtn_manual_Y_axis);
            groupBox1.Controls.Add(lbl_manualMinYaxis);
            groupBox1.Controls.Add(numUpDown_Max_Yvalue);
            groupBox1.Controls.Add(radioBtn_auto_Y_axis);
            groupBox1.Controls.Add(numUpDown_Min_Yvalue);
            groupBox1.Location = new Point(919, 31);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(150, 105);
            groupBox1.TabIndex = 60;
            groupBox1.TabStop = false;
            groupBox1.Text = "Y-axis [mV]";
            groupBox1.Dock = DockStyle.Fill;
            groupBox1.Margin = new Padding(3, 0, 0, 0);
            // 
            // lbl_manualMaxYaxis
            // 
            lbl_manualMaxYaxis.AutoSize = true;
            lbl_manualMaxYaxis.Location = new Point(22, 75);
            lbl_manualMaxYaxis.Name = "lbl_manualMaxYaxis";
            lbl_manualMaxYaxis.Size = new Size(30, 15);
            lbl_manualMaxYaxis.TabIndex = 49;
            lbl_manualMaxYaxis.Text = "Max";
            // 
            // radioBtn_manual_Y_axis
            // 
            radioBtn_manual_Y_axis.AutoSize = true;
            radioBtn_manual_Y_axis.Location = new Point(66, 22);
            radioBtn_manual_Y_axis.Name = "radioBtn_manual_Y_axis";
            radioBtn_manual_Y_axis.Size = new Size(65, 19);
            radioBtn_manual_Y_axis.TabIndex = 1;
            radioBtn_manual_Y_axis.TabStop = true;
            radioBtn_manual_Y_axis.Text = "Manual";
            radioBtn_manual_Y_axis.UseVisualStyleBackColor = true;
            radioBtn_manual_Y_axis.CheckedChanged += radioBtn_ScaleMaxMin_Y_CheckedChanged;
            // 
            // lbl_manualMinYaxis
            // 
            lbl_manualMinYaxis.AutoSize = true;
            lbl_manualMinYaxis.Location = new Point(22, 46);
            lbl_manualMinYaxis.Name = "lbl_manualMinYaxis";
            lbl_manualMinYaxis.Size = new Size(28, 15);
            lbl_manualMinYaxis.TabIndex = 48;
            lbl_manualMinYaxis.Text = "Min";
            // 
            // numUpDown_Max_Yvalue
            // 
            numUpDown_Max_Yvalue.Location = new Point(62, 73);
            numUpDown_Max_Yvalue.Maximum = new decimal(new int[] { 4000, 0, 0, 0 });
            numUpDown_Max_Yvalue.Name = "numUpDown_Max_Yvalue";
            numUpDown_Max_Yvalue.Size = new Size(69, 23);
            numUpDown_Max_Yvalue.TabIndex = 43;
            numUpDown_Max_Yvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Max_Yvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            // 
            // radioBtn_auto_Y_axis
            // 
            radioBtn_auto_Y_axis.AutoSize = true;
            radioBtn_auto_Y_axis.Location = new Point(6, 21);
            radioBtn_auto_Y_axis.Name = "radioBtn_auto_Y_axis";
            radioBtn_auto_Y_axis.Size = new Size(51, 19);
            radioBtn_auto_Y_axis.TabIndex = 0;
            radioBtn_auto_Y_axis.TabStop = true;
            radioBtn_auto_Y_axis.Text = "Auto";
            radioBtn_auto_Y_axis.UseVisualStyleBackColor = true;
            radioBtn_auto_Y_axis.CheckedChanged += radioBtn_ScaleMaxMin_Y_CheckedChanged;
            // 
            // numUpDown_Min_Yvalue
            // 
            numUpDown_Min_Yvalue.Location = new Point(62, 44);
            numUpDown_Min_Yvalue.Maximum = new decimal(new int[] { 3300, 0, 0, 0 });
            numUpDown_Min_Yvalue.Name = "numUpDown_Min_Yvalue";
            numUpDown_Min_Yvalue.Size = new Size(69, 23);
            numUpDown_Min_Yvalue.TabIndex = 42;
            numUpDown_Min_Yvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Min_Yvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            // 
            // pnlWindows
            // 
            pnlWindows.Controls.Add(btnController);
            pnlWindows.Controls.Add(btnCalibration);
            pnlWindows.Controls.Add(btnFitResult);
            pnlWindows.Dock = DockStyle.Fill;
            pnlWindows.Margin = new Padding(0);
            pnlWindows.Name = "pnlWindows";
            pnlWindows.TabIndex = 7;
            // 
            // btnController
            // 
            btnController.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnController.Name = "btnController";
            btnController.TabIndex = 95;
            btnController.Text = "Controller";
            btnController.UseVisualStyleBackColor = true;
            btnController.Click += btnController_Click;
            btnController.Location = new Point(0, 4);
            btnController.Size = new Size(160, 30);
            // 
            // btnCalibration
            // 
            btnCalibration.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnCalibration.Name = "btnCalibration";
            btnCalibration.TabIndex = 96;
            btnCalibration.Text = "Calibration";
            btnCalibration.UseVisualStyleBackColor = true;
            btnCalibration.Click += btnCalibration_Click;
            btnCalibration.Location = new Point(168, 4);
            btnCalibration.Size = new Size(160, 30);
            // 
            // tlpCharts
            // 
            tlpCharts.ColumnCount = 1;
            tlpCharts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpCharts.Controls.Add(grpWave, 0, 0);
            tlpCharts.Controls.Add(grpTrend, 0, 1);
            tlpCharts.Dock = DockStyle.Fill;
            tlpCharts.Margin = new Padding(0);
            tlpCharts.Name = "tlpCharts";
            tlpCharts.RowCount = 2;
            tlpCharts.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tlpCharts.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tlpCharts.TabIndex = 1;
            // 
            // grpWave
            // 
            grpWave.Controls.Add(OvtPlot);
            grpWave.Controls.Add(pnlWaveBar);
            grpWave.Dock = DockStyle.Fill;
            grpWave.Margin = new Padding(0, 0, 0, 6);
            grpWave.Name = "grpWave";
            grpWave.Padding = new Padding(8, 4, 8, 6);
            grpWave.TabIndex = 2;
            grpWave.TabStop = false;
            grpWave.Text = "Optical Signal";
            // 
            // OvtPlot
            // 
            OvtPlot.Location = new Point(251, 17);
            OvtPlot.Name = "OvtPlot";
            OvtPlot.Size = new Size(480, 243);
            OvtPlot.TabIndex = 69;
            OvtPlot.Dock = DockStyle.Fill;
            // 
            // pnlWaveBar
            // 
            pnlWaveBar.Controls.Add(btn_saveWaveformCsv);
            pnlWaveBar.Dock = DockStyle.Bottom;
            pnlWaveBar.Name = "pnlWaveBar";
            pnlWaveBar.Size = new Size(100, 36);
            pnlWaveBar.TabIndex = 3;
            // 
            // btn_saveWaveformCsv
            // 
            btn_saveWaveformCsv.Name = "btn_saveWaveformCsv";
            btn_saveWaveformCsv.TabIndex = 58;
            btn_saveWaveformCsv.UseVisualStyleBackColor = true;
            btn_saveWaveformCsv.Click += btn_saveWaveformCsv_Click;
            btn_saveWaveformCsv.Location = new Point(0, 5);
            btn_saveWaveformCsv.Size = new Size(220, 28);
            btn_saveWaveformCsv.Text = "Save Data (Optical signal)";
            // 
            // grpTrend
            // 
            grpTrend.Controls.Add(TrendPlot);
            grpTrend.Controls.Add(pnlTrendBar);
            grpTrend.Dock = DockStyle.Fill;
            grpTrend.Margin = new Padding(0);
            grpTrend.Name = "grpTrend";
            grpTrend.Padding = new Padding(8, 4, 8, 6);
            grpTrend.TabIndex = 4;
            grpTrend.TabStop = false;
            grpTrend.Text = "Voltage Chart";
            // 
            // TrendPlot
            // 
            TrendPlot.Location = new Point(251, 255);
            TrendPlot.Name = "TrendPlot";
            TrendPlot.Size = new Size(480, 212);
            TrendPlot.TabIndex = 70;
            TrendPlot.Dock = DockStyle.Fill;
            // 
            // pnlTrendBar
            // 
            pnlTrendBar.Controls.Add(chkShowRaw);
            pnlTrendBar.Controls.Add(chkShowKalman);
            pnlTrendBar.Controls.Add(chkShowStabilized);
            pnlTrendBar.Controls.Add(btnClearData);
            pnlTrendBar.Controls.Add(btnClearChart);
            pnlTrendBar.Controls.Add(btn_saveVoltageChartCsv);
            pnlTrendBar.Dock = DockStyle.Bottom;
            pnlTrendBar.Name = "pnlTrendBar";
            pnlTrendBar.Size = new Size(100, 36);
            pnlTrendBar.TabIndex = 5;
            // 
            // chkShowRaw
            // 
            chkShowRaw.AutoSize = true;
            chkShowRaw.Checked = true;
            chkShowRaw.CheckState = CheckState.Checked;
            chkShowRaw.Name = "chkShowRaw";
            chkShowRaw.Size = new Size(50, 19);
            chkShowRaw.TabIndex = 90;
            chkShowRaw.Text = "Raw";
            chkShowRaw.UseVisualStyleBackColor = true;
            chkShowRaw.CheckedChanged += chkTrendSeries_CheckedChanged;
            chkShowRaw.Location = new Point(0, 9);
            // 
            // chkShowKalman
            // 
            chkShowKalman.AutoSize = true;
            chkShowKalman.Checked = true;
            chkShowKalman.CheckState = CheckState.Checked;
            chkShowKalman.Name = "chkShowKalman";
            chkShowKalman.Size = new Size(68, 19);
            chkShowKalman.TabIndex = 91;
            chkShowKalman.Text = "Kalman";
            chkShowKalman.UseVisualStyleBackColor = true;
            chkShowKalman.CheckedChanged += chkTrendSeries_CheckedChanged;
            chkShowKalman.Location = new Point(66, 9);
            // 
            // chkShowStabilized
            // 
            chkShowStabilized.AutoSize = true;
            chkShowStabilized.Checked = true;
            chkShowStabilized.CheckState = CheckState.Checked;
            chkShowStabilized.Name = "chkShowStabilized";
            chkShowStabilized.Size = new Size(83, 19);
            chkShowStabilized.TabIndex = 92;
            chkShowStabilized.Text = "Stabilized";
            chkShowStabilized.UseVisualStyleBackColor = true;
            chkShowStabilized.CheckedChanged += chkTrendSeries_CheckedChanged;
            chkShowStabilized.Location = new Point(148, 9);
            // 
            // btnClearData
            // 
            btnClearData.Name = "btnClearData";
            btnClearData.TabIndex = 75;
            btnClearData.Text = "Clear (Controller)";
            btnClearData.UseVisualStyleBackColor = true;
            btnClearData.Click += btnClearData_Click;
            btnClearData.Location = new Point(250, 4);
            btnClearData.Size = new Size(150, 28);
            // 
            // btnClearChart
            // 
            btnClearChart.Location = new Point(408, 4);
            btnClearChart.Name = "btnClearChart";
            btnClearChart.Size = new Size(120, 28);
            btnClearChart.TabIndex = 97;
            btnClearChart.Text = "Clear (Chart)";
            btnClearChart.UseVisualStyleBackColor = true;
            btnClearChart.Click += btnClearChart_Click;
            // 
            // btn_saveVoltageChartCsv
            // 
            btn_saveVoltageChartCsv.Name = "btn_saveVoltageChartCsv";
            btn_saveVoltageChartCsv.TabIndex = 58;
            btn_saveVoltageChartCsv.UseVisualStyleBackColor = true;
            btn_saveVoltageChartCsv.Click += btn_saveVoltageChartCsv_Click;
            btn_saveVoltageChartCsv.Location = new Point(538, 4);
            btn_saveVoltageChartCsv.Size = new Size(190, 28);
            btn_saveVoltageChartCsv.Text = "Save Data (Voltage)";
            // 
            // ucOvtView
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tlpRoot);
            Name = "ucOvtView";
            Size = new Size(1188, 590);
            Load += ucOvtView_Load;
            pnlTrendBar.ResumeLayout(false);
            pnlTrendBar.PerformLayout();
            grpTrend.ResumeLayout(false);
            grpTrend.PerformLayout();
            pnlWaveBar.ResumeLayout(false);
            pnlWaveBar.PerformLayout();
            grpWave.ResumeLayout(false);
            grpWave.PerformLayout();
            tlpCharts.ResumeLayout(false);
            tlpCharts.PerformLayout();
            grpVoltageError.ResumeLayout(false);
            grpVoltageError.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numRatedRatio).EndInit();
            ((System.ComponentModel.ISupportInitialize)numPrimaryVoltage).EndInit();
            pnlVoltage.ResumeLayout(false);
            pnlWindows.ResumeLayout(false);
            pnlWindows.PerformLayout();
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            tlpAxis.ResumeLayout(false);
            tlpAxis.PerformLayout();
            tableLayoutPanel1.ResumeLayout(false);
            tableLayoutPanel1.PerformLayout();
            grpRun.ResumeLayout(false);
            grpRun.PerformLayout();
            grpConnection.ResumeLayout(false);
            grpConnection.PerformLayout();
            tlpLeft.ResumeLayout(false);
            tlpLeft.PerformLayout();
            tlpRoot.ResumeLayout(false);
            tlpRoot.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numUpDown_avgCount).EndInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Xvalue).EndInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Xvalue).EndInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Yvalue).EndInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Yvalue).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel tlpRoot;
        private TableLayoutPanel tlpLeft;
        private GroupBox grpConnection;
        private GroupBox grpRun;
        private TableLayoutPanel tlpAxis;
        private Panel pnlWindows;
        private TableLayoutPanel tlpCharts;
        private GroupBox grpWave;
        private Panel pnlWaveBar;
        private GroupBox grpTrend;
        private Panel pnlTrendBar;
        private Label lblInterface;
        private ComboBox cmbInterface;
        private Label lbl_SampleRate;
        private Button btnOvtRun;
        private Button BtnOvtAcquire;
        private TableLayoutPanel tableLayoutPanel1;
        private Label label2;
        private Button btnOvtAcquireAvg;
        private NumericUpDown numUpDown_avgCount;
        private Label lbl_countState;
        private Label lbl_EstimatedVoltage;
        private GroupBox groupBox2;
        private Label lbl_manualMaxXaxis;
        private Label lbl_manualMinXaxis;
        private RadioButton radioBtn_manual_X_axis;
        private NumericUpDown numUpDown_Max_Xvalue;
        private RadioButton radioBtn_auto_X_axis;
        private NumericUpDown numUpDown_Min_Xvalue;
        private GroupBox groupBox1;
        private Label lbl_manualMaxYaxis;
        private RadioButton radioBtn_manual_Y_axis;
        private Label lbl_manualMinYaxis;
        private NumericUpDown numUpDown_Max_Yvalue;
        private RadioButton radioBtn_auto_Y_axis;
        private NumericUpDown numUpDown_Min_Yvalue;
        private Button btnController;
        private Button btnCalibration;
        private ScottPlot.WinForms.FormsPlot OvtPlot;
        private Button btn_saveWaveformCsv;
        private ScottPlot.WinForms.FormsPlot TrendPlot;
        private CheckBox chkShowRaw;
        private CheckBox chkShowKalman;
        private CheckBox chkShowStabilized;
        private Button btnClearData;
        private Button btnClearChart;
        private Panel pnlVoltage;
        private Label lblVoltageError;
        private GroupBox grpVoltageError;
        private Label lblRatedRatio;
        private NumericUpDown numRatedRatio;
        private Label lblPrimaryVoltage;
        private NumericUpDown numPrimaryVoltage;
        private Button btnFitResult;
        private Button btn_saveVoltageChartCsv;
    }
}
