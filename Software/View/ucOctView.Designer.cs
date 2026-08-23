namespace OCTOVT_ETHERNET_IEC61850
{
    partial class ucOctView
    {
        /// <summary> 필수 디자이너 변수입니다. </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 사용 중인 모든 리소스를 정리합니다. </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ShutdownAll();
                if (components != null) components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region 구성 요소 디자이너에서 생성한 코드

        private void InitializeComponent()
        {
            lblInterface = new Label();
            cmbInterface = new ComboBox();
            btnOctRun = new Button();
            btnOctAcquire = new Button();
            btn_saveOctCsv = new Button();
            grpChannels = new GroupBox();
            lblSlotHeader = new Label();
            chkIA = new CheckBox();
            chkIB = new CheckBox();
            chkIC = new CheckBox();
            numChIA = new NumericUpDown();
            numChIB = new NumericUpDown();
            numChIC = new NumericUpDown();
            grpXaxis = new GroupBox();
            radioBtn_auto_X_axis = new RadioButton();
            radioBtn_manual_X_axis = new RadioButton();
            lbl_manualMinXaxis = new Label();
            lbl_manualMaxXaxis = new Label();
            numUpDown_Min_Xvalue = new NumericUpDown();
            numUpDown_Max_Xvalue = new NumericUpDown();
            grpYaxis = new GroupBox();
            radioBtn_auto_Y_axis = new RadioButton();
            radioBtn_manual_Y_axis = new RadioButton();
            lbl_manualMinYaxis = new Label();
            lbl_manualMaxYaxis = new Label();
            numUpDown_Min_Yvalue = new NumericUpDown();
            numUpDown_Max_Yvalue = new NumericUpDown();
            lbl_SampleRate = new Label();
            lbl_countState = new Label();
            OctPlot = new ScottPlot.WinForms.FormsPlot();
            grpChannels.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numChIA).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numChIB).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numChIC).BeginInit();
            grpXaxis.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Xvalue).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Xvalue).BeginInit();
            grpYaxis.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Yvalue).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Yvalue).BeginInit();
            SuspendLayout();
            //
            // lblInterface
            //
            lblInterface.AutoSize = true;
            lblInterface.Location = new Point(12, 11);
            lblInterface.Name = "lblInterface";
            lblInterface.Size = new Size(56, 15);
            lblInterface.TabIndex = 0;
            lblInterface.Text = "Interface";
            //
            // cmbInterface
            //
            cmbInterface.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbInterface.DropDownWidth = 280;
            cmbInterface.FormattingEnabled = true;
            cmbInterface.Location = new Point(74, 7);
            cmbInterface.Name = "cmbInterface";
            cmbInterface.Size = new Size(154, 23);
            cmbInterface.TabIndex = 1;
            cmbInterface.DropDown += cmbInterface_DropDown;
            //
            // btnOctRun
            //
            btnOctRun.Location = new Point(12, 38);
            btnOctRun.Name = "btnOctRun";
            btnOctRun.Size = new Size(105, 34);
            btnOctRun.TabIndex = 2;
            btnOctRun.Text = "Run";
            btnOctRun.UseVisualStyleBackColor = true;
            btnOctRun.Click += btnOctRun_Click;
            //
            // btnOctAcquire
            //
            btnOctAcquire.Location = new Point(123, 38);
            btnOctAcquire.Name = "btnOctAcquire";
            btnOctAcquire.Size = new Size(105, 34);
            btnOctAcquire.TabIndex = 3;
            btnOctAcquire.Text = "Acquire";
            btnOctAcquire.UseVisualStyleBackColor = true;
            btnOctAcquire.Click += btnOctAcquire_Click;
            //
            // btn_saveOctCsv
            //
            btn_saveOctCsv.Location = new Point(12, 78);
            btn_saveOctCsv.Name = "btn_saveOctCsv";
            btn_saveOctCsv.Size = new Size(216, 28);
            btn_saveOctCsv.TabIndex = 4;
            btn_saveOctCsv.Text = "Save CSV (Time, IA, IB, IC)";
            btn_saveOctCsv.UseVisualStyleBackColor = true;
            btn_saveOctCsv.Click += btn_saveOctCsv_Click;
            //
            // grpChannels
            //
            grpChannels.Controls.Add(lblSlotHeader);
            grpChannels.Controls.Add(chkIA);
            grpChannels.Controls.Add(chkIB);
            grpChannels.Controls.Add(chkIC);
            grpChannels.Controls.Add(numChIA);
            grpChannels.Controls.Add(numChIB);
            grpChannels.Controls.Add(numChIC);
            grpChannels.Location = new Point(12, 196);
            grpChannels.Name = "grpChannels";
            grpChannels.Size = new Size(216, 108);
            grpChannels.TabIndex = 6;
            grpChannels.TabStop = false;
            grpChannels.Text = "Channels (show / buffer idx)";
            //
            // lblSlotHeader
            //
            lblSlotHeader.AutoSize = true;
            lblSlotHeader.ForeColor = SystemColors.GrayText;
            lblSlotHeader.Location = new Point(130, 18);
            lblSlotHeader.Name = "lblSlotHeader";
            lblSlotHeader.Size = new Size(48, 15);
            lblSlotHeader.TabIndex = 0;
            lblSlotHeader.Text = "buf idx";
            //
            // chkIA
            //
            chkIA.AutoSize = true;
            chkIA.Location = new Point(12, 38);
            chkIA.Name = "chkIA";
            chkIA.Size = new Size(40, 19);
            chkIA.TabIndex = 1;
            chkIA.Text = "IA";
            chkIA.UseVisualStyleBackColor = true;
            chkIA.CheckedChanged += chkChannel_CheckedChanged;
            //
            // chkIB
            //
            chkIB.AutoSize = true;
            chkIB.Location = new Point(12, 62);
            chkIB.Name = "chkIB";
            chkIB.Size = new Size(40, 19);
            chkIB.TabIndex = 2;
            chkIB.Text = "IB";
            chkIB.UseVisualStyleBackColor = true;
            chkIB.CheckedChanged += chkChannel_CheckedChanged;
            //
            // chkIC
            //
            chkIC.AutoSize = true;
            chkIC.Location = new Point(12, 86);
            chkIC.Name = "chkIC";
            chkIC.Size = new Size(40, 19);
            chkIC.TabIndex = 3;
            chkIC.Text = "IC";
            chkIC.UseVisualStyleBackColor = true;
            chkIC.CheckedChanged += chkChannel_CheckedChanged;
            //
            // numChIA
            //
            numChIA.Location = new Point(130, 36);
            numChIA.Name = "numChIA";
            numChIA.Size = new Size(76, 23);
            numChIA.TabIndex = 4;
            numChIA.TextAlign = HorizontalAlignment.Center;
            numChIA.ValueChanged += numChannelIndex_ValueChanged;
            //
            // numChIB
            //
            numChIB.Location = new Point(130, 60);
            numChIB.Name = "numChIB";
            numChIB.Size = new Size(76, 23);
            numChIB.TabIndex = 5;
            numChIB.TextAlign = HorizontalAlignment.Center;
            numChIB.ValueChanged += numChannelIndex_ValueChanged;
            //
            // numChIC
            //
            numChIC.Location = new Point(130, 84);
            numChIC.Name = "numChIC";
            numChIC.Size = new Size(76, 23);
            numChIC.TabIndex = 6;
            numChIC.TextAlign = HorizontalAlignment.Center;
            numChIC.ValueChanged += numChannelIndex_ValueChanged;
            //
            // grpXaxis
            //
            grpXaxis.Controls.Add(radioBtn_auto_X_axis);
            grpXaxis.Controls.Add(radioBtn_manual_X_axis);
            grpXaxis.Controls.Add(lbl_manualMinXaxis);
            grpXaxis.Controls.Add(lbl_manualMaxXaxis);
            grpXaxis.Controls.Add(numUpDown_Min_Xvalue);
            grpXaxis.Controls.Add(numUpDown_Max_Xvalue);
            grpXaxis.Location = new Point(12, 310);
            grpXaxis.Name = "grpXaxis";
            grpXaxis.Size = new Size(216, 96);
            grpXaxis.TabIndex = 7;
            grpXaxis.TabStop = false;
            grpXaxis.Text = "X axis";
            //
            // radioBtn_auto_X_axis
            //
            radioBtn_auto_X_axis.AutoSize = true;
            radioBtn_auto_X_axis.Location = new Point(12, 22);
            radioBtn_auto_X_axis.Name = "radioBtn_auto_X_axis";
            radioBtn_auto_X_axis.Size = new Size(51, 19);
            radioBtn_auto_X_axis.TabIndex = 0;
            radioBtn_auto_X_axis.TabStop = true;
            radioBtn_auto_X_axis.Text = "Auto";
            radioBtn_auto_X_axis.UseVisualStyleBackColor = true;
            radioBtn_auto_X_axis.CheckedChanged += radioBtn_ScaleMaxMin_X_CheckedChanged;
            //
            // radioBtn_manual_X_axis
            //
            radioBtn_manual_X_axis.AutoSize = true;
            radioBtn_manual_X_axis.Location = new Point(80, 22);
            radioBtn_manual_X_axis.Name = "radioBtn_manual_X_axis";
            radioBtn_manual_X_axis.Size = new Size(65, 19);
            radioBtn_manual_X_axis.TabIndex = 1;
            radioBtn_manual_X_axis.Text = "Manual";
            radioBtn_manual_X_axis.UseVisualStyleBackColor = true;
            radioBtn_manual_X_axis.CheckedChanged += radioBtn_ScaleMaxMin_X_CheckedChanged;
            //
            // lbl_manualMinXaxis
            //
            lbl_manualMinXaxis.AutoSize = true;
            lbl_manualMinXaxis.Location = new Point(12, 48);
            lbl_manualMinXaxis.Name = "lbl_manualMinXaxis";
            lbl_manualMinXaxis.Size = new Size(28, 15);
            lbl_manualMinXaxis.TabIndex = 2;
            lbl_manualMinXaxis.Text = "Min";
            //
            // numUpDown_Min_Xvalue
            //
            numUpDown_Min_Xvalue.Location = new Point(56, 45);
            numUpDown_Min_Xvalue.Name = "numUpDown_Min_Xvalue";
            numUpDown_Min_Xvalue.Size = new Size(150, 23);
            numUpDown_Min_Xvalue.TabIndex = 3;
            numUpDown_Min_Xvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Min_Xvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            //
            // lbl_manualMaxXaxis
            //
            lbl_manualMaxXaxis.AutoSize = true;
            lbl_manualMaxXaxis.Location = new Point(12, 72);
            lbl_manualMaxXaxis.Name = "lbl_manualMaxXaxis";
            lbl_manualMaxXaxis.Size = new Size(30, 15);
            lbl_manualMaxXaxis.TabIndex = 4;
            lbl_manualMaxXaxis.Text = "Max";
            //
            // numUpDown_Max_Xvalue
            //
            numUpDown_Max_Xvalue.Location = new Point(56, 69);
            numUpDown_Max_Xvalue.Name = "numUpDown_Max_Xvalue";
            numUpDown_Max_Xvalue.Size = new Size(150, 23);
            numUpDown_Max_Xvalue.TabIndex = 5;
            numUpDown_Max_Xvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Max_Xvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            //
            // grpYaxis
            //
            grpYaxis.Controls.Add(radioBtn_auto_Y_axis);
            grpYaxis.Controls.Add(radioBtn_manual_Y_axis);
            grpYaxis.Controls.Add(lbl_manualMinYaxis);
            grpYaxis.Controls.Add(lbl_manualMaxYaxis);
            grpYaxis.Controls.Add(numUpDown_Min_Yvalue);
            grpYaxis.Controls.Add(numUpDown_Max_Yvalue);
            grpYaxis.Location = new Point(12, 412);
            grpYaxis.Name = "grpYaxis";
            grpYaxis.Size = new Size(216, 96);
            grpYaxis.TabIndex = 8;
            grpYaxis.TabStop = false;
            grpYaxis.Text = "Y axis";
            //
            // radioBtn_auto_Y_axis
            //
            radioBtn_auto_Y_axis.AutoSize = true;
            radioBtn_auto_Y_axis.Location = new Point(12, 22);
            radioBtn_auto_Y_axis.Name = "radioBtn_auto_Y_axis";
            radioBtn_auto_Y_axis.Size = new Size(51, 19);
            radioBtn_auto_Y_axis.TabIndex = 0;
            radioBtn_auto_Y_axis.TabStop = true;
            radioBtn_auto_Y_axis.Text = "Auto";
            radioBtn_auto_Y_axis.UseVisualStyleBackColor = true;
            radioBtn_auto_Y_axis.CheckedChanged += radioBtn_ScaleMaxMin_Y_CheckedChanged;
            //
            // radioBtn_manual_Y_axis
            //
            radioBtn_manual_Y_axis.AutoSize = true;
            radioBtn_manual_Y_axis.Location = new Point(80, 22);
            radioBtn_manual_Y_axis.Name = "radioBtn_manual_Y_axis";
            radioBtn_manual_Y_axis.Size = new Size(65, 19);
            radioBtn_manual_Y_axis.TabIndex = 1;
            radioBtn_manual_Y_axis.Text = "Manual";
            radioBtn_manual_Y_axis.UseVisualStyleBackColor = true;
            radioBtn_manual_Y_axis.CheckedChanged += radioBtn_ScaleMaxMin_Y_CheckedChanged;
            //
            // lbl_manualMinYaxis
            //
            lbl_manualMinYaxis.AutoSize = true;
            lbl_manualMinYaxis.Location = new Point(12, 48);
            lbl_manualMinYaxis.Name = "lbl_manualMinYaxis";
            lbl_manualMinYaxis.Size = new Size(28, 15);
            lbl_manualMinYaxis.TabIndex = 2;
            lbl_manualMinYaxis.Text = "Min";
            //
            // numUpDown_Min_Yvalue
            //
            numUpDown_Min_Yvalue.Location = new Point(56, 45);
            numUpDown_Min_Yvalue.Name = "numUpDown_Min_Yvalue";
            numUpDown_Min_Yvalue.Size = new Size(150, 23);
            numUpDown_Min_Yvalue.TabIndex = 3;
            numUpDown_Min_Yvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Min_Yvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            //
            // lbl_manualMaxYaxis
            //
            lbl_manualMaxYaxis.AutoSize = true;
            lbl_manualMaxYaxis.Location = new Point(12, 72);
            lbl_manualMaxYaxis.Name = "lbl_manualMaxYaxis";
            lbl_manualMaxYaxis.Size = new Size(30, 15);
            lbl_manualMaxYaxis.TabIndex = 4;
            lbl_manualMaxYaxis.Text = "Max";
            //
            // numUpDown_Max_Yvalue
            //
            numUpDown_Max_Yvalue.Location = new Point(56, 69);
            numUpDown_Max_Yvalue.Name = "numUpDown_Max_Yvalue";
            numUpDown_Max_Yvalue.Size = new Size(150, 23);
            numUpDown_Max_Yvalue.TabIndex = 5;
            numUpDown_Max_Yvalue.TextAlign = HorizontalAlignment.Center;
            numUpDown_Max_Yvalue.ValueChanged += numUpDown_RangeValueXY_ValueChanged;
            //
            // lbl_SampleRate
            //
            lbl_SampleRate.AutoSize = true;
            lbl_SampleRate.Location = new Point(12, 518);
            lbl_SampleRate.Name = "lbl_SampleRate";
            lbl_SampleRate.Size = new Size(88, 15);
            lbl_SampleRate.TabIndex = 9;
            lbl_SampleRate.Text = "Sampling Rate:";
            //
            // lbl_countState
            //
            lbl_countState.AutoSize = true;
            lbl_countState.Location = new Point(12, 538);
            lbl_countState.Name = "lbl_countState";
            lbl_countState.Size = new Size(28, 15);
            lbl_countState.TabIndex = 10;
            lbl_countState.Text = "Idle";
            //
            // OctPlot
            //
            OctPlot.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            OctPlot.Location = new Point(240, 10);
            OctPlot.Name = "OctPlot";
            OctPlot.Size = new Size(996, 548);
            OctPlot.TabIndex = 11;
            //
            // ucOctView
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(OctPlot);
            Controls.Add(lbl_countState);
            Controls.Add(lbl_SampleRate);
            Controls.Add(grpYaxis);
            Controls.Add(grpXaxis);
            Controls.Add(grpChannels);
            Controls.Add(btn_saveOctCsv);
            Controls.Add(btnOctAcquire);
            Controls.Add(btnOctRun);
            Controls.Add(cmbInterface);
            Controls.Add(lblInterface);
            Name = "ucOctView";
            Size = new Size(1248, 570);
            Load += ucOctView_Load;
            grpChannels.ResumeLayout(false);
            grpChannels.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numChIA).EndInit();
            ((System.ComponentModel.ISupportInitialize)numChIB).EndInit();
            ((System.ComponentModel.ISupportInitialize)numChIC).EndInit();
            grpXaxis.ResumeLayout(false);
            grpXaxis.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Xvalue).EndInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Xvalue).EndInit();
            grpYaxis.ResumeLayout(false);
            grpYaxis.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Min_Yvalue).EndInit();
            ((System.ComponentModel.ISupportInitialize)numUpDown_Max_Yvalue).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblInterface;
        private ComboBox cmbInterface;
        private Button btnOctRun;
        private Button btnOctAcquire;
        private Button btn_saveOctCsv;
        private GroupBox grpChannels;
        private Label lblSlotHeader;
        private CheckBox chkIA;
        private CheckBox chkIB;
        private CheckBox chkIC;
        private NumericUpDown numChIA;
        private NumericUpDown numChIB;
        private NumericUpDown numChIC;
        private GroupBox grpXaxis;
        private RadioButton radioBtn_auto_X_axis;
        private RadioButton radioBtn_manual_X_axis;
        private Label lbl_manualMinXaxis;
        private Label lbl_manualMaxXaxis;
        private NumericUpDown numUpDown_Min_Xvalue;
        private NumericUpDown numUpDown_Max_Xvalue;
        private GroupBox grpYaxis;
        private RadioButton radioBtn_auto_Y_axis;
        private RadioButton radioBtn_manual_Y_axis;
        private Label lbl_manualMinYaxis;
        private Label lbl_manualMaxYaxis;
        private NumericUpDown numUpDown_Min_Yvalue;
        private NumericUpDown numUpDown_Max_Yvalue;
        private Label lbl_SampleRate;
        private Label lbl_countState;
        private ScottPlot.WinForms.FormsPlot OctPlot;
    }
}
