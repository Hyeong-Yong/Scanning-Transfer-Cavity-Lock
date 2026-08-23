namespace OCTOVT_ETHERNET_IEC61850
{
    partial class ControllerForm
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

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            grpNotch = new GroupBox();
            btnNotch = new Button();
            lblNotchQ = new Label();
            lblNotchQValue = new Label();
            trkNotchQ = new TrackBar();
            grpKalman = new GroupBox();
            btnToggleDrift = new Button();
            lblQx = new Label();
            lblQv = new Label();
            lblR = new Label();
            numQx = new NumericUpDown();
            numQv = new NumericUpDown();
            numR = new NumericUpDown();
            grpStabilizer = new GroupBox();
            btnStabilizer = new Button();
            btnStabRelock = new Button();
            lblStabTrack = new Label();
            lblStabBand = new Label();
            lblStabRelease = new Label();
            numStabTrack = new NumericUpDown();
            numStabBand = new NumericUpDown();
            numStabRelease = new NumericUpDown();
            lblStabRawWeight = new Label();
            numStabRawWeight = new NumericUpDown();
            lblStabStatus = new Label();
            grpNotch.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)trkNotchQ).BeginInit();
            grpKalman.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numQx).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numQv).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numR).BeginInit();
            grpStabilizer.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numStabTrack).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numStabBand).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numStabRelease).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numStabRawWeight).BeginInit();
            SuspendLayout();
            // 
            // grpNotch
            // 
            grpNotch.Controls.Add(btnNotch);
            grpNotch.Controls.Add(lblNotchQ);
            grpNotch.Controls.Add(lblNotchQValue);
            grpNotch.Controls.Add(trkNotchQ);
            grpNotch.Location = new Point(12, 12);
            grpNotch.Name = "grpNotch";
            grpNotch.Size = new Size(300, 116);
            grpNotch.TabIndex = 0;
            grpNotch.TabStop = false;
            grpNotch.Text = "Notch Filter (120 Hz)";
            // 
            // btnNotch
            // 
            btnNotch.Location = new Point(14, 24);
            btnNotch.Name = "btnNotch";
            btnNotch.Size = new Size(130, 27);
            btnNotch.TabIndex = 1;
            btnNotch.Text = "Notch OFF";
            btnNotch.UseVisualStyleBackColor = true;
            btnNotch.Click += btnNotch_Click;
            // 
            // lblNotchQ
            // 
            lblNotchQ.AutoSize = true;
            lblNotchQ.Location = new Point(14, 64);
            lblNotchQ.Name = "lblNotchQ";
            lblNotchQ.Size = new Size(86, 15);
            lblNotchQ.TabIndex = 2;
            lblNotchQ.Text = "Notch Q-value";
            // 
            // lblNotchQValue
            // 
            lblNotchQValue.AutoSize = true;
            lblNotchQValue.Location = new Point(106, 64);
            lblNotchQValue.Name = "lblNotchQValue";
            lblNotchQValue.Size = new Size(20, 15);
            lblNotchQValue.TabIndex = 3;
            lblNotchQValue.Text = "10";
            // 
            // trkNotchQ
            // 
            trkNotchQ.Location = new Point(140, 56);
            trkNotchQ.Maximum = 100;
            trkNotchQ.Minimum = 1;
            trkNotchQ.Name = "trkNotchQ";
            trkNotchQ.Size = new Size(146, 45);
            trkNotchQ.TabIndex = 4;
            trkNotchQ.Value = 10;
            trkNotchQ.Scroll += trkNotchQ_Scroll;
            // 
            // grpKalman
            // 
            grpKalman.Controls.Add(btnToggleDrift);
            grpKalman.Controls.Add(lblQx);
            grpKalman.Controls.Add(numQx);
            grpKalman.Controls.Add(lblQv);
            grpKalman.Controls.Add(numQv);
            grpKalman.Controls.Add(lblR);
            grpKalman.Controls.Add(numR);
            grpKalman.Location = new Point(12, 138);
            grpKalman.Name = "grpKalman";
            grpKalman.Size = new Size(300, 158);
            grpKalman.TabIndex = 5;
            grpKalman.TabStop = false;
            grpKalman.Text = "Kalman Filter";
            // 
            // btnToggleDrift
            // 
            btnToggleDrift.Location = new Point(14, 24);
            btnToggleDrift.Name = "btnToggleDrift";
            btnToggleDrift.Size = new Size(272, 27);
            btnToggleDrift.TabIndex = 6;
            btnToggleDrift.Text = "Drift Tracking (Raw)";
            btnToggleDrift.UseVisualStyleBackColor = true;
            btnToggleDrift.Click += btnToggleDrift_Click;
            // 
            // lblQx
            // 
            lblQx.AutoSize = true;
            lblQx.Location = new Point(14, 64);
            lblQx.Name = "lblQx";
            lblQx.Size = new Size(66, 15);
            lblQx.TabIndex = 7;
            lblQx.Text = "Kalman Qx";
            // 
            // numQx
            // 
            numQx.Location = new Point(146, 61);
            numQx.Name = "numQx";
            numQx.Size = new Size(140, 23);
            numQx.TabIndex = 8;
            numQx.ValueChanged += numKalmanParams_ValueChanged;
            // 
            // lblQv
            // 
            lblQv.AutoSize = true;
            lblQv.Location = new Point(14, 94);
            lblQv.Name = "lblQv";
            lblQv.Size = new Size(66, 15);
            lblQv.TabIndex = 9;
            lblQv.Text = "Kalman Qv";
            // 
            // numQv
            // 
            numQv.Location = new Point(146, 91);
            numQv.Name = "numQv";
            numQv.Size = new Size(140, 23);
            numQv.TabIndex = 10;
            numQv.ValueChanged += numKalmanParams_ValueChanged;
            // 
            // lblR
            // 
            lblR.AutoSize = true;
            lblR.Location = new Point(14, 124);
            lblR.Name = "lblR";
            lblR.Size = new Size(58, 15);
            lblR.TabIndex = 11;
            lblR.Text = "Kalman R";
            // 
            // numR
            // 
            numR.Location = new Point(146, 121);
            numR.Name = "numR";
            numR.Size = new Size(140, 23);
            numR.TabIndex = 12;
            numR.ValueChanged += numKalmanParams_ValueChanged;
            // 
            // grpStabilizer
            // 
            grpStabilizer.Controls.Add(btnStabilizer);
            grpStabilizer.Controls.Add(btnStabRelock);
            grpStabilizer.Controls.Add(lblStabTrack);
            grpStabilizer.Controls.Add(numStabTrack);
            grpStabilizer.Controls.Add(lblStabBand);
            grpStabilizer.Controls.Add(numStabBand);
            grpStabilizer.Controls.Add(lblStabRelease);
            grpStabilizer.Controls.Add(numStabRelease);
            grpStabilizer.Controls.Add(lblStabRawWeight);
            grpStabilizer.Controls.Add(numStabRawWeight);
            grpStabilizer.Controls.Add(lblStabStatus);
            grpStabilizer.Location = new Point(12, 306);
            grpStabilizer.Name = "grpStabilizer";
            grpStabilizer.Size = new Size(300, 258);
            grpStabilizer.TabIndex = 13;
            grpStabilizer.TabStop = false;
            grpStabilizer.Text = "Output Stabilizer";
            // 
            // btnStabilizer
            // 
            btnStabilizer.Location = new Point(14, 24);
            btnStabilizer.Name = "btnStabilizer";
            btnStabilizer.Size = new Size(132, 27);
            btnStabilizer.TabIndex = 14;
            btnStabilizer.Text = "Stabilizer OFF";
            btnStabilizer.UseVisualStyleBackColor = true;
            btnStabilizer.Click += btnStabilizer_Click;
            // 
            // btnStabRelock
            // 
            btnStabRelock.Location = new Point(152, 24);
            btnStabRelock.Name = "btnStabRelock";
            btnStabRelock.Size = new Size(134, 27);
            btnStabRelock.TabIndex = 15;
            btnStabRelock.Text = "Re-lock Now";
            btnStabRelock.UseVisualStyleBackColor = true;
            btnStabRelock.Click += btnStabRelock_Click;
            // 
            // lblStabTrack
            // 
            lblStabTrack.AutoSize = true;
            lblStabTrack.Location = new Point(14, 64);
            lblStabTrack.Name = "lblStabTrack";
            lblStabTrack.Size = new Size(100, 15);
            lblStabTrack.TabIndex = 16;
            lblStabTrack.Text = "Tracking [%]";
            // 
            // numStabTrack
            // 
            numStabTrack.Location = new Point(160, 61);
            numStabTrack.Name = "numStabTrack";
            numStabTrack.Size = new Size(126, 23);
            numStabTrack.TabIndex = 17;
            numStabTrack.ValueChanged += numStabilizerParams_ValueChanged;
            // 
            // lblStabBand
            // 
            lblStabBand.AutoSize = true;
            lblStabBand.Location = new Point(14, 94);
            lblStabBand.Name = "lblStabBand";
            lblStabBand.Size = new Size(100, 15);
            lblStabBand.TabIndex = 18;
            lblStabBand.Text = "Hold band [±%]";
            // 
            // numStabBand
            // 
            numStabBand.Location = new Point(160, 91);
            numStabBand.Name = "numStabBand";
            numStabBand.Size = new Size(126, 23);
            numStabBand.TabIndex = 19;
            numStabBand.ValueChanged += numStabilizerParams_ValueChanged;
            // 
            // lblStabRelease
            // 
            lblStabRelease.AutoSize = true;
            lblStabRelease.Location = new Point(14, 124);
            lblStabRelease.Name = "lblStabRelease";
            lblStabRelease.Size = new Size(100, 15);
            lblStabRelease.TabIndex = 20;
            lblStabRelease.Text = "Re-lock at [%]";
            // 
            // numStabRelease
            // 
            numStabRelease.Location = new Point(160, 121);
            numStabRelease.Name = "numStabRelease";
            numStabRelease.Size = new Size(126, 23);
            numStabRelease.TabIndex = 21;
            numStabRelease.ValueChanged += numStabilizerParams_ValueChanged;
            // 
            // lblStabRawWeight
            // 
            lblStabRawWeight.AutoSize = true;
            lblStabRawWeight.Location = new Point(14, 154);
            lblStabRawWeight.Name = "lblStabRawWeight";
            lblStabRawWeight.Size = new Size(100, 15);
            lblStabRawWeight.TabIndex = 22;
            lblStabRawWeight.Text = "Raw weight [%]";
            // 
            // numStabRawWeight
            // 
            numStabRawWeight.Location = new Point(160, 151);
            numStabRawWeight.Name = "numStabRawWeight";
            numStabRawWeight.Size = new Size(126, 23);
            numStabRawWeight.TabIndex = 23;
            numStabRawWeight.ValueChanged += numStabilizerParams_ValueChanged;
            // 
            // lblStabStatus
            // 
            lblStabStatus.BorderStyle = BorderStyle.FixedSingle;
            lblStabStatus.Location = new Point(14, 184);
            lblStabStatus.Name = "lblStabStatus";
            lblStabStatus.Size = new Size(272, 64);
            lblStabStatus.TabIndex = 24;
            lblStabStatus.Text = "OFF";
            // 
            // ControllerForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScroll = true;
            ClientSize = new Size(324, 578);
            Controls.Add(grpNotch);
            Controls.Add(grpKalman);
            Controls.Add(grpStabilizer);
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            MaximizeBox = false;
            MinimizeBox = false;
            MinimumSize = new Size(348, 300);
            Name = "ControllerForm";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "Controller";
            grpNotch.ResumeLayout(false);
            grpNotch.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)trkNotchQ).EndInit();
            grpKalman.ResumeLayout(false);
            grpKalman.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numQx).EndInit();
            ((System.ComponentModel.ISupportInitialize)numQv).EndInit();
            ((System.ComponentModel.ISupportInitialize)numR).EndInit();
            grpStabilizer.ResumeLayout(false);
            grpStabilizer.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numStabTrack).EndInit();
            ((System.ComponentModel.ISupportInitialize)numStabBand).EndInit();
            ((System.ComponentModel.ISupportInitialize)numStabRelease).EndInit();
            ((System.ComponentModel.ISupportInitialize)numStabRawWeight).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private GroupBox grpNotch;
        private Button btnNotch;
        private Label lblNotchQ;
        private Label lblNotchQValue;
        private TrackBar trkNotchQ;
        private GroupBox grpKalman;
        private Button btnToggleDrift;
        private Label lblQx;
        private Label lblQv;
        private Label lblR;
        private NumericUpDown numQx;
        private NumericUpDown numQv;
        private NumericUpDown numR;
        private GroupBox grpStabilizer;
        private Button btnStabilizer;
        private Button btnStabRelock;
        private Label lblStabTrack;
        private Label lblStabBand;
        private Label lblStabRelease;
        private NumericUpDown numStabTrack;
        private NumericUpDown numStabBand;
        private NumericUpDown numStabRelease;
        private Label lblStabRawWeight;
        private NumericUpDown numStabRawWeight;
        private Label lblStabStatus;
    }
}
