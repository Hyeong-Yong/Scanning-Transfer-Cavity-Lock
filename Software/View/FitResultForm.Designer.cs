namespace OCTOVT_ETHERNET_IEC61850
{
    partial class FitResultForm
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
            tlpValues = new TableLayoutPanel();
            lblAcCaption = new Label();
            lblAcValue = new Label();
            lblDcCaption = new Label();
            lblDcValue = new Label();
            lblFreqCaption = new Label();
            lblFreqValue = new Label();
            lblRmseCaption = new Label();
            lblRmseValue = new Label();
            lblSegmentsCaption = new Label();
            lblSegmentsValue = new Label();
            lblState = new Label();
            tlpValues.SuspendLayout();
            SuspendLayout();
            // 
            // tlpValues
            // 
            tlpValues.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            tlpValues.ColumnCount = 2;
            tlpValues.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
            tlpValues.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpValues.Controls.Add(lblAcCaption, 0, 0);
            tlpValues.Controls.Add(lblAcValue, 1, 0);
            tlpValues.Controls.Add(lblDcCaption, 0, 1);
            tlpValues.Controls.Add(lblDcValue, 1, 1);
            tlpValues.Controls.Add(lblFreqCaption, 0, 2);
            tlpValues.Controls.Add(lblFreqValue, 1, 2);
            tlpValues.Controls.Add(lblRmseCaption, 0, 3);
            tlpValues.Controls.Add(lblRmseValue, 1, 3);
            tlpValues.Controls.Add(lblSegmentsCaption, 0, 4);
            tlpValues.Controls.Add(lblSegmentsValue, 1, 4);
            tlpValues.Dock = DockStyle.Fill;
            tlpValues.Location = new Point(10, 10);
            tlpValues.Name = "tlpValues";
            tlpValues.RowCount = 5;
            tlpValues.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
            tlpValues.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
            tlpValues.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
            tlpValues.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
            tlpValues.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
            tlpValues.Size = new Size(320, 154);
            tlpValues.TabIndex = 0;
            // 
            // lblAcCaption
            // 
            lblAcCaption.Dock = DockStyle.Fill;
            lblAcCaption.Name = "lblAcCaption";
            lblAcCaption.TabIndex = 1;
            lblAcCaption.Text = "AC Voltage";
            lblAcCaption.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblAcValue
            // 
            lblAcValue.Dock = DockStyle.Fill;
            lblAcValue.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblAcValue.Name = "lblAcValue";
            lblAcValue.TabIndex = 2;
            lblAcValue.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblDcCaption
            // 
            lblDcCaption.Dock = DockStyle.Fill;
            lblDcCaption.Name = "lblDcCaption";
            lblDcCaption.TabIndex = 3;
            lblDcCaption.Text = "DC Voltage";
            lblDcCaption.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblDcValue
            // 
            lblDcValue.Dock = DockStyle.Fill;
            lblDcValue.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblDcValue.Name = "lblDcValue";
            lblDcValue.TabIndex = 4;
            lblDcValue.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblFreqCaption
            // 
            lblFreqCaption.Dock = DockStyle.Fill;
            lblFreqCaption.Name = "lblFreqCaption";
            lblFreqCaption.TabIndex = 5;
            lblFreqCaption.Text = "Frequency";
            lblFreqCaption.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblFreqValue
            // 
            lblFreqValue.Dock = DockStyle.Fill;
            lblFreqValue.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblFreqValue.Name = "lblFreqValue";
            lblFreqValue.TabIndex = 6;
            lblFreqValue.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblRmseCaption
            // 
            lblRmseCaption.Dock = DockStyle.Fill;
            lblRmseCaption.Name = "lblRmseCaption";
            lblRmseCaption.TabIndex = 7;
            lblRmseCaption.Text = "RMSE";
            lblRmseCaption.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblRmseValue
            // 
            lblRmseValue.Dock = DockStyle.Fill;
            lblRmseValue.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblRmseValue.Name = "lblRmseValue";
            lblRmseValue.TabIndex = 8;
            lblRmseValue.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblSegmentsCaption
            // 
            lblSegmentsCaption.Dock = DockStyle.Fill;
            lblSegmentsCaption.Name = "lblSegmentsCaption";
            lblSegmentsCaption.TabIndex = 9;
            lblSegmentsCaption.Text = "Segments agreed";
            lblSegmentsCaption.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSegmentsValue
            // 
            lblSegmentsValue.Dock = DockStyle.Fill;
            lblSegmentsValue.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblSegmentsValue.Name = "lblSegmentsValue";
            lblSegmentsValue.TabIndex = 10;
            lblSegmentsValue.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblState
            // 
            lblState.Dock = DockStyle.Bottom;
            lblState.Name = "lblState";
            lblState.Size = new Size(320, 26);
            lblState.TabIndex = 11;
            lblState.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // FitResultForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(340, 200);
            Controls.Add(tlpValues);
            Controls.Add(lblState);
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            MaximizeBox = false;
            MinimizeBox = false;
            MinimumSize = new Size(300, 180);
            Name = "FitResultForm";
            Padding = new Padding(10);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "Fit Result";
            tlpValues.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel tlpValues;
        private Label lblAcCaption;
        private Label lblAcValue;
        private Label lblDcCaption;
        private Label lblDcValue;
        private Label lblFreqCaption;
        private Label lblFreqValue;
        private Label lblRmseCaption;
        private Label lblRmseValue;
        private Label lblSegmentsCaption;
        private Label lblSegmentsValue;
        private Label lblState;
    }
}
