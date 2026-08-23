namespace OCTOVT_ETHERNET_IEC61850
{
    partial class ucOvtCalibView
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
        /// 예전처럼 절대좌표로 찍으면 908 x 366 기준 좌표가 좌상단에 몰리고 나머지가 빈 회색으로 남는다.
        /// 그래서 루트를 TableLayoutPanel 로 두고, 안쪽은 전부 Dock 으로만 배치한다.
        ///
        /// 배치
        ///   [ 좌측 440px 고정 ]                      [ 나머지 전부 ]
        ///     ① 실시간 측정값   (고정 84)              교정 곡선 그래프
        ///     ② 포인트 추가     (고정 104)
        ///     ③ 교정 데이터     (남는 높이 전부)
        ///     ④ 계산 및 적용    (고정 158)
        /// </summary>
        private void InitializeComponent()
        {
            tlpRoot = new TableLayoutPanel();
            tlpLeft = new TableLayoutPanel();
            grpLive = new GroupBox();
            lblLiveCaption = new Label();
            lblLiveAmp = new Label();
            grpAdd = new GroupBox();
            lblAppliedCaption = new Label();
            txtAppliedVoltage = new TextBox();
            btnAddPoint = new Button();
            grpTable = new GroupBox();
            dgvLookupTable = new DataGridView();
            pnlTableButtons = new Panel();
            btnDeleteSelected = new Button();
            btnClearTable = new Button();
            grpApply = new GroupBox();
            btnCalculate = new Button();
            btnApply = new Button();
            lblResult = new Label();
            grpChart = new GroupBox();
            OvtCalPlot = new ScottPlot.WinForms.FormsPlot();
            tlpRoot.SuspendLayout();
            tlpLeft.SuspendLayout();
            grpLive.SuspendLayout();
            grpAdd.SuspendLayout();
            grpTable.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvLookupTable).BeginInit();
            pnlTableButtons.SuspendLayout();
            grpApply.SuspendLayout();
            grpChart.SuspendLayout();
            SuspendLayout();
            // 
            // tlpRoot
            // 
            tlpRoot.ColumnCount = 2;
            tlpRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 440F));
            tlpRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpRoot.Controls.Add(tlpLeft, 0, 0);
            tlpRoot.Controls.Add(grpChart, 1, 0);
            tlpRoot.Dock = DockStyle.Fill;
            tlpRoot.Location = new Point(0, 0);
            tlpRoot.Name = "tlpRoot";
            tlpRoot.Padding = new Padding(10);
            tlpRoot.RowCount = 1;
            tlpRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpRoot.Size = new Size(1188, 590);
            tlpRoot.TabIndex = 0;
            // 
            // tlpLeft
            // 
            tlpLeft.ColumnCount = 1;
            tlpLeft.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpLeft.Controls.Add(grpLive, 0, 0);
            tlpLeft.Controls.Add(grpAdd, 0, 1);
            tlpLeft.Controls.Add(grpTable, 0, 2);
            tlpLeft.Controls.Add(grpApply, 0, 3);
            tlpLeft.Dock = DockStyle.Fill;
            tlpLeft.Location = new Point(10, 10);
            tlpLeft.Margin = new Padding(0, 0, 6, 0);
            tlpLeft.Name = "tlpLeft";
            tlpLeft.RowCount = 4;
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 84F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 104F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 158F));
            tlpLeft.Size = new Size(434, 570);
            tlpLeft.TabIndex = 0;
            // 
            // grpLive
            // 
            grpLive.Controls.Add(lblLiveCaption);
            grpLive.Controls.Add(lblLiveAmp);
            grpLive.Dock = DockStyle.Fill;
            grpLive.Location = new Point(0, 0);
            grpLive.Margin = new Padding(0, 0, 0, 8);
            grpLive.Name = "grpLive";
            grpLive.Size = new Size(434, 76);
            grpLive.TabIndex = 1;
            grpLive.TabStop = false;
            grpLive.Text = "① 실시간 측정값";
            // 
            // lblLiveCaption
            // 
            lblLiveCaption.AutoSize = true;
            lblLiveCaption.Location = new Point(16, 36);
            lblLiveCaption.Name = "lblLiveCaption";
            lblLiveCaption.Size = new Size(120, 15);
            lblLiveCaption.TabIndex = 0;
            lblLiveCaption.Text = "Measured Amplitude";
            // 
            // lblLiveAmp
            // 
            lblLiveAmp.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            lblLiveAmp.ForeColor = Color.Firebrick;
            lblLiveAmp.Location = new Point(190, 26);
            lblLiveAmp.Name = "lblLiveAmp";
            lblLiveAmp.Size = new Size(228, 34);
            lblLiveAmp.TabIndex = 1;
            lblLiveAmp.Text = "-- [mV]";
            lblLiveAmp.TextAlign = ContentAlignment.MiddleRight;
            // 
            // grpAdd
            // 
            grpAdd.Controls.Add(lblAppliedCaption);
            grpAdd.Controls.Add(txtAppliedVoltage);
            grpAdd.Controls.Add(btnAddPoint);
            grpAdd.Dock = DockStyle.Fill;
            grpAdd.Location = new Point(0, 84);
            grpAdd.Margin = new Padding(0, 0, 0, 8);
            grpAdd.Name = "grpAdd";
            grpAdd.Size = new Size(434, 96);
            grpAdd.TabIndex = 2;
            grpAdd.TabStop = false;
            grpAdd.Text = "② 교정 포인트 추가";
            // 
            // lblAppliedCaption
            // 
            lblAppliedCaption.AutoSize = true;
            lblAppliedCaption.Location = new Point(16, 32);
            lblAppliedCaption.Name = "lblAppliedCaption";
            lblAppliedCaption.Size = new Size(120, 15);
            lblAppliedCaption.TabIndex = 0;
            lblAppliedCaption.Text = "Applied Voltage [kV]";
            // 
            // txtAppliedVoltage
            // 
            txtAppliedVoltage.Location = new Point(190, 28);
            txtAppliedVoltage.Name = "txtAppliedVoltage";
            txtAppliedVoltage.Size = new Size(228, 23);
            txtAppliedVoltage.TabIndex = 1;
            txtAppliedVoltage.TextAlign = HorizontalAlignment.Right;
            // 
            // btnAddPoint
            // 
            btnAddPoint.Location = new Point(16, 58);
            btnAddPoint.Name = "btnAddPoint";
            btnAddPoint.Size = new Size(402, 28);
            btnAddPoint.TabIndex = 2;
            btnAddPoint.Text = "Add Point  (현재 측정값 + 위 전압)";
            btnAddPoint.UseVisualStyleBackColor = true;
            btnAddPoint.Click += btnAddPoint_Click;
            // 
            // grpTable
            // 
            // Dock 은 나중에 Add 한 컨트롤이 먼저 자리를 차지한다.
            // Fill 인 그리드를 먼저 넣고 Bottom 패널을 나중에 넣어야 버튼 줄이 아래에 남는다.
            grpTable.Controls.Add(dgvLookupTable);
            grpTable.Controls.Add(pnlTableButtons);
            grpTable.Dock = DockStyle.Fill;
            grpTable.Location = new Point(0, 188);
            grpTable.Margin = new Padding(0, 0, 0, 8);
            grpTable.Name = "grpTable";
            grpTable.Padding = new Padding(10, 6, 10, 10);
            grpTable.Size = new Size(434, 216);
            grpTable.TabIndex = 3;
            grpTable.TabStop = false;
            grpTable.Text = "③ 교정 데이터";
            // 
            // dgvLookupTable
            // 
            dgvLookupTable.AllowUserToAddRows = false;
            dgvLookupTable.AllowUserToDeleteRows = false;
            dgvLookupTable.AllowUserToResizeRows = false;
            dgvLookupTable.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvLookupTable.BackgroundColor = SystemColors.Window;
            dgvLookupTable.BorderStyle = BorderStyle.FixedSingle;
            dgvLookupTable.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgvLookupTable.Dock = DockStyle.Fill;
            dgvLookupTable.Location = new Point(10, 22);
            dgvLookupTable.MultiSelect = false;
            dgvLookupTable.Name = "dgvLookupTable";
            dgvLookupTable.RowHeadersVisible = false;
            dgvLookupTable.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvLookupTable.Size = new Size(414, 146);
            dgvLookupTable.TabIndex = 0;
            // 
            // pnlTableButtons
            // 
            pnlTableButtons.Controls.Add(btnDeleteSelected);
            pnlTableButtons.Controls.Add(btnClearTable);
            pnlTableButtons.Dock = DockStyle.Bottom;
            pnlTableButtons.Location = new Point(10, 168);
            pnlTableButtons.Name = "pnlTableButtons";
            pnlTableButtons.Padding = new Padding(0, 8, 0, 0);
            pnlTableButtons.Size = new Size(414, 38);
            pnlTableButtons.TabIndex = 1;
            // 
            // btnDeleteSelected
            // 
            btnDeleteSelected.Location = new Point(0, 8);
            btnDeleteSelected.Name = "btnDeleteSelected";
            btnDeleteSelected.Size = new Size(150, 28);
            btnDeleteSelected.TabIndex = 0;
            btnDeleteSelected.Text = "Delete Row";
            btnDeleteSelected.UseVisualStyleBackColor = true;
            btnDeleteSelected.Click += btnDeleteSelected_Click;
            // 
            // btnClearTable
            // 
            btnClearTable.ForeColor = Color.Firebrick;
            btnClearTable.Location = new Point(264, 8);
            btnClearTable.Name = "btnClearTable";
            btnClearTable.Size = new Size(150, 28);
            btnClearTable.TabIndex = 1;
            btnClearTable.Text = "Clear All + Reset";
            btnClearTable.UseVisualStyleBackColor = true;
            btnClearTable.Click += btnClearTable_Click;
            // 
            // grpApply
            // 
            grpApply.Controls.Add(btnCalculate);
            grpApply.Controls.Add(btnApply);
            grpApply.Controls.Add(lblResult);
            grpApply.Dock = DockStyle.Fill;
            grpApply.Location = new Point(0, 412);
            grpApply.Margin = new Padding(0);
            grpApply.Name = "grpApply";
            grpApply.Size = new Size(434, 158);
            grpApply.TabIndex = 4;
            grpApply.TabStop = false;
            grpApply.Text = "④ 계산 및 적용";
            // 
            // btnCalculate
            // 
            btnCalculate.Location = new Point(16, 26);
            btnCalculate.Name = "btnCalculate";
            btnCalculate.Size = new Size(196, 30);
            btnCalculate.TabIndex = 0;
            btnCalculate.Text = "Calculate Fit  (미리보기)";
            btnCalculate.UseVisualStyleBackColor = true;
            btnCalculate.Click += btnCalculate_Click;
            // 
            // btnApply
            // 
            btnApply.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnApply.Location = new Point(222, 26);
            btnApply.Name = "btnApply";
            btnApply.Size = new Size(196, 30);
            btnApply.TabIndex = 1;
            btnApply.Text = "Apply && Save";
            btnApply.UseVisualStyleBackColor = true;
            btnApply.Click += btnApply_Click;
            // 
            // lblResult
            // 
            lblResult.BackColor = SystemColors.Window;
            lblResult.BorderStyle = BorderStyle.FixedSingle;
            lblResult.Location = new Point(16, 64);
            lblResult.Name = "lblResult";
            lblResult.Padding = new Padding(6, 4, 6, 4);
            lblResult.Size = new Size(402, 80);
            lblResult.TabIndex = 2;
            // 
            // grpChart
            // 
            grpChart.Controls.Add(OvtCalPlot);
            grpChart.Dock = DockStyle.Fill;
            grpChart.Location = new Point(450, 10);
            grpChart.Margin = new Padding(6, 0, 0, 0);
            grpChart.Name = "grpChart";
            grpChart.Padding = new Padding(8, 6, 8, 8);
            grpChart.Size = new Size(728, 570);
            grpChart.TabIndex = 1;
            grpChart.TabStop = false;
            grpChart.Text = "교정 곡선";
            // 
            // OvtCalPlot
            // 
            OvtCalPlot.Dock = DockStyle.Fill;
            OvtCalPlot.Location = new Point(8, 22);
            OvtCalPlot.Name = "OvtCalPlot";
            OvtCalPlot.Size = new Size(712, 540);
            OvtCalPlot.TabIndex = 0;
            // 
            // ucOvtCalibView
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tlpRoot);
            Name = "ucOvtCalibView";
            Size = new Size(1188, 590);
            VisibleChanged += ucOvtCalibView_VisibleChanged;
            tlpRoot.ResumeLayout(false);
            tlpLeft.ResumeLayout(false);
            grpLive.ResumeLayout(false);
            grpLive.PerformLayout();
            grpAdd.ResumeLayout(false);
            grpAdd.PerformLayout();
            grpTable.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvLookupTable).EndInit();
            pnlTableButtons.ResumeLayout(false);
            grpApply.ResumeLayout(false);
            grpChart.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel tlpRoot;
        private TableLayoutPanel tlpLeft;
        private GroupBox grpLive;
        private Label lblLiveCaption;
        private Label lblLiveAmp;
        private GroupBox grpAdd;
        private Label lblAppliedCaption;
        private TextBox txtAppliedVoltage;
        private Button btnAddPoint;
        private GroupBox grpTable;
        private DataGridView dgvLookupTable;
        private Panel pnlTableButtons;
        private Button btnDeleteSelected;
        private Button btnClearTable;
        private GroupBox grpApply;
        private Button btnCalculate;
        private Button btnApply;
        private Label lblResult;
        private GroupBox grpChart;
        private ScottPlot.WinForms.FormsPlot OvtCalPlot;
    }
}
