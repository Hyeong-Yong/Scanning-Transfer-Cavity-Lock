namespace OCTOVT_ETHERNET_IEC61850
{
    partial class CalibForm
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
            ovtCalibView = new ucOvtCalibView();
            SuspendLayout();
            // 
            // ovtCalibView
            // 
            ovtCalibView.Dock = DockStyle.Fill;
            ovtCalibView.Location = new Point(0, 0);
            ovtCalibView.Name = "ovtCalibView";
            ovtCalibView.Size = new Size(1188, 590);
            ovtCalibView.TabIndex = 0;
            // 
            // CalibForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1188, 590);
            Controls.Add(ovtCalibView);
            MinimumSize = new Size(900, 520);
            Name = "CalibForm";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "OVT Calibration";
            ResumeLayout(false);
        }

        #endregion

        private ucOvtCalibView ovtCalibView;
    }
}
