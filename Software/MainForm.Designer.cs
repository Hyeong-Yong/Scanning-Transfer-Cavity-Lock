namespace OCTOVT_ETHERNET_IEC61850
{
    partial class MainForm
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
            panelMainView = new Panel();
            btnMinimize = new FontAwesome.Sharp.IconButton();
            btnMaximize = new FontAwesome.Sharp.IconButton();
            btnClose = new FontAwesome.Sharp.IconButton();
            iconButton8 = new FontAwesome.Sharp.IconButton();
            btnOvtView = new FontAwesome.Sharp.IconButton();
            label1 = new Label();
            panel1 = new Panel();
            btnMenu = new FontAwesome.Sharp.IconButton();
            pictureBox1 = new PictureBox();
            panelDeskTop = new Panel();
            panelTitleBar = new Panel();
            panelMenu = new Panel();
            btnOctView = new FontAwesome.Sharp.IconButton();
            panel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
            panelDeskTop.SuspendLayout();
            panelTitleBar.SuspendLayout();
            panelMenu.SuspendLayout();
            SuspendLayout();
            // 
            // panelMainView
            // 
            panelMainView.Dock = DockStyle.Fill;
            panelMainView.Location = new Point(0, 0);
            panelMainView.Margin = new Padding(2, 1, 2, 1);
            panelMainView.Name = "panelMainView";
            panelMainView.Size = new Size(1188, 590);
            panelMainView.TabIndex = 0;
            panelMainView.Paint += panelMainView_Paint;
            // 
            // btnMinimize
            // 
            btnMinimize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnMinimize.BackColor = Color.DarkTurquoise;
            btnMinimize.FlatAppearance.BorderSize = 0;
            btnMinimize.FlatStyle = FlatStyle.Flat;
            btnMinimize.IconChar = FontAwesome.Sharp.IconChar.Tasks;
            btnMinimize.IconColor = Color.White;
            btnMinimize.IconFont = FontAwesome.Sharp.IconFont.Auto;
            btnMinimize.IconSize = 25;
            btnMinimize.Location = new Point(1094, 2);
            btnMinimize.Margin = new Padding(2, 1, 2, 1);
            btnMinimize.Name = "btnMinimize";
            btnMinimize.Size = new Size(30, 20);
            btnMinimize.TabIndex = 6;
            btnMinimize.UseVisualStyleBackColor = false;
            btnMinimize.Click += btnMinimize_Click;
            // 
            // btnMaximize
            // 
            btnMaximize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnMaximize.BackColor = Color.RoyalBlue;
            btnMaximize.FlatAppearance.BorderSize = 0;
            btnMaximize.FlatStyle = FlatStyle.Flat;
            btnMaximize.IconChar = FontAwesome.Sharp.IconChar.Square;
            btnMaximize.IconColor = Color.White;
            btnMaximize.IconFont = FontAwesome.Sharp.IconFont.Auto;
            btnMaximize.IconSize = 25;
            btnMaximize.Location = new Point(1125, 2);
            btnMaximize.Margin = new Padding(2, 1, 2, 1);
            btnMaximize.Name = "btnMaximize";
            btnMaximize.Size = new Size(30, 20);
            btnMaximize.TabIndex = 7;
            btnMaximize.UseVisualStyleBackColor = false;
            btnMaximize.Click += btnMaximize_Click;
            // 
            // btnClose
            // 
            btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClose.BackColor = Color.FromArgb(255, 74, 130);
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.IconChar = FontAwesome.Sharp.IconChar.Close;
            btnClose.IconColor = Color.White;
            btnClose.IconFont = FontAwesome.Sharp.IconFont.Auto;
            btnClose.IconSize = 25;
            btnClose.Location = new Point(1156, 2);
            btnClose.Margin = new Padding(2, 1, 2, 1);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(30, 20);
            btnClose.TabIndex = 7;
            btnClose.UseVisualStyleBackColor = false;
            btnClose.Click += btnClose_Click;
            // 
            // iconButton8
            // 
            iconButton8.AutoSize = true;
            iconButton8.Dock = DockStyle.Bottom;
            iconButton8.FlatAppearance.BorderSize = 0;
            iconButton8.FlatStyle = FlatStyle.Flat;
            iconButton8.Font = new Font("Microsoft Sans Serif", 10.125F, FontStyle.Bold, GraphicsUnit.Point, 0);
            iconButton8.ForeColor = Color.White;
            iconButton8.IconChar = FontAwesome.Sharp.IconChar.SignOutAlt;
            iconButton8.IconColor = Color.White;
            iconButton8.IconFont = FontAwesome.Sharp.IconFont.Auto;
            iconButton8.IconSize = 30;
            iconButton8.ImageAlign = ContentAlignment.MiddleLeft;
            iconButton8.Location = new Point(0, 573);
            iconButton8.Margin = new Padding(2, 1, 2, 1);
            iconButton8.Name = "iconButton8";
            iconButton8.Padding = new Padding(5, 0, 0, 5);
            iconButton8.Size = new Size(148, 41);
            iconButton8.TabIndex = 7;
            iconButton8.Tag = "Exit";
            iconButton8.Click += btnExit_Click;
            iconButton8.Text = "  Exit";
            iconButton8.TextAlign = ContentAlignment.MiddleLeft;
            iconButton8.TextImageRelation = TextImageRelation.ImageBeforeText;
            iconButton8.UseVisualStyleBackColor = true;
            // 
            // btnOvtView
            // 
            btnOvtView.AutoSize = true;
            btnOvtView.Dock = DockStyle.Top;
            btnOvtView.FlatAppearance.BorderSize = 0;
            btnOvtView.FlatStyle = FlatStyle.Flat;
            btnOvtView.Font = new Font("Microsoft Sans Serif", 10.125F, FontStyle.Bold, GraphicsUnit.Point, 0);
            btnOvtView.ForeColor = Color.White;
            btnOvtView.IconChar = FontAwesome.Sharp.IconChar.Wind;
            btnOvtView.IconColor = Color.White;
            btnOvtView.IconFont = FontAwesome.Sharp.IconFont.Auto;
            btnOvtView.IconSize = 30;
            btnOvtView.ImageAlign = ContentAlignment.MiddleLeft;
            btnOvtView.Location = new Point(0, 42);
            btnOvtView.Margin = new Padding(2, 1, 2, 1);
            btnOvtView.Name = "btnOvtView";
            btnOvtView.Padding = new Padding(5, 7, 8, 0);
            btnOvtView.Size = new Size(148, 43);
            btnOvtView.TabIndex = 1;
            btnOvtView.Tag = "OVT";
            btnOvtView.Text = "  OVT";
            btnOvtView.TextAlign = ContentAlignment.MiddleLeft;
            btnOvtView.TextImageRelation = TextImageRelation.ImageBeforeText;
            btnOvtView.UseVisualStyleBackColor = true;
            btnOvtView.Click += btnOvtView_Click;
            // 
            // label1
            // 
            label1.Dock = DockStyle.Left;
            label1.Font = new Font("Microsoft Sans Serif", 10.125F, FontStyle.Bold, GraphicsUnit.Point, 129);
            label1.Location = new Point(0, 0);
            label1.Margin = new Padding(2, 0, 2, 0);
            label1.Name = "label1";
            label1.Size = new Size(330, 24);
            label1.TabIndex = 3;
            label1.Text = "IEC 61850-9-2 Sampled Values Monitor";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // panel1
            // 
            panel1.Controls.Add(btnMenu);
            panel1.Controls.Add(pictureBox1);
            panel1.Dock = DockStyle.Top;
            panel1.Location = new Point(0, 0);
            panel1.Margin = new Padding(2, 1, 2, 1);
            panel1.Name = "panel1";
            panel1.Size = new Size(148, 42);
            panel1.TabIndex = 0;
            // 
            // btnMenu
            // 
            btnMenu.FlatAppearance.BorderSize = 0;
            btnMenu.FlatStyle = FlatStyle.Flat;
            btnMenu.IconChar = FontAwesome.Sharp.IconChar.Bars;
            btnMenu.IconColor = Color.White;
            btnMenu.IconFont = FontAwesome.Sharp.IconFont.Auto;
            btnMenu.IconSize = 40;
            btnMenu.Location = new Point(118, 2);
            btnMenu.Margin = new Padding(2, 1, 2, 1);
            btnMenu.Name = "btnMenu";
            btnMenu.Size = new Size(30, 38);
            btnMenu.TabIndex = 1;
            btnMenu.UseVisualStyleBackColor = true;
            btnMenu.Click += btnMenu_Click;
            // 
            // pictureBox1
            // 
            pictureBox1.Image = (Image)resources.GetObject("pictureBox1.Image");
            pictureBox1.Location = new Point(0, 3);
            pictureBox1.Margin = new Padding(2, 1, 2, 1);
            pictureBox1.Name = "pictureBox1";
            pictureBox1.Size = new Size(120, 28);
            pictureBox1.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox1.TabIndex = 0;
            pictureBox1.TabStop = false;
            // 
            // panelDeskTop
            // 
            panelDeskTop.BackColor = Color.FromArgb(245, 245, 255);
            panelDeskTop.Controls.Add(panelMainView);
            panelDeskTop.Dock = DockStyle.Fill;
            panelDeskTop.Location = new Point(148, 24);
            panelDeskTop.Margin = new Padding(2, 1, 2, 1);
            panelDeskTop.Name = "panelDeskTop";
            panelDeskTop.Size = new Size(1188, 590);
            panelDeskTop.TabIndex = 5;
            panelDeskTop.Tag = "Horse";
            // 
            // panelTitleBar
            // 
            panelTitleBar.BackColor = Color.White;
            panelTitleBar.Controls.Add(btnMinimize);
            panelTitleBar.Controls.Add(btnMaximize);
            panelTitleBar.Controls.Add(btnClose);
            panelTitleBar.Controls.Add(label1);
            panelTitleBar.Dock = DockStyle.Top;
            panelTitleBar.Location = new Point(148, 0);
            panelTitleBar.Margin = new Padding(2, 1, 2, 1);
            panelTitleBar.Name = "panelTitleBar";
            panelTitleBar.Size = new Size(1188, 24);
            panelTitleBar.TabIndex = 4;
            panelTitleBar.MouseDoubleClick += panelTitleBar_MouseDoubleClick;
            panelTitleBar.MouseDown += panelTitleBar_MouseDown;
            // 
            // panelMenu
            // 
            panelMenu.BackColor = Color.FromArgb(98, 102, 242);
            // Dock=Top 은 나중에 Add 한 컨트롤이 위에 온다.
            // 위에서부터 panel1 / OVT / OCT 순서가 되도록 배치한다.
            // (교정 화면은 OVT 화면의 [Calibration] 버튼으로 독립 창에서 띄운다)
            panelMenu.Controls.Add(btnOctView);
            panelMenu.Controls.Add(iconButton8);
            panelMenu.Controls.Add(btnOvtView);
            panelMenu.Controls.Add(panel1);
            panelMenu.Dock = DockStyle.Left;
            panelMenu.Location = new Point(0, 0);
            panelMenu.Margin = new Padding(2, 1, 2, 1);
            panelMenu.Name = "panelMenu";
            panelMenu.Size = new Size(148, 614);
            panelMenu.TabIndex = 3;
            //
            // btnOctView
            //
            btnOctView.Dock = DockStyle.Top;
            btnOctView.FlatAppearance.BorderSize = 0;
            btnOctView.FlatStyle = FlatStyle.Flat;
            btnOctView.Font = new Font("Microsoft Sans Serif", 10.125F, FontStyle.Bold, GraphicsUnit.Point, 0);
            btnOctView.ForeColor = Color.White;
            btnOctView.IconChar = FontAwesome.Sharp.IconChar.BoltLightning;
            btnOctView.IconColor = Color.White;
            btnOctView.IconFont = FontAwesome.Sharp.IconFont.Auto;
            btnOctView.IconSize = 30;
            btnOctView.ImageAlign = ContentAlignment.MiddleLeft;
            btnOctView.Location = new Point(0, 85);
            btnOctView.Margin = new Padding(2, 1, 2, 1);
            btnOctView.Name = "btnOctView";
            btnOctView.Padding = new Padding(5, 7, 8, 0);
            btnOctView.Size = new Size(148, 43);
            btnOctView.TabIndex = 9;
            btnOctView.Tag = "OCT";
            btnOctView.Text = "  OCT";
            btnOctView.TextAlign = ContentAlignment.MiddleLeft;
            btnOctView.TextImageRelation = TextImageRelation.ImageBeforeText;
            btnOctView.UseVisualStyleBackColor = true;
            btnOctView.Click += btnOctView_Click;
            //
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1336, 614);
            Controls.Add(panelDeskTop);
            Controls.Add(panelTitleBar);
            Controls.Add(panelMenu);
            Name = "MainForm";
            Text = "Form1";
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            SizeChanged += MainForm_SizeChanged;
            panel1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
            panelDeskTop.ResumeLayout(false);
            panelTitleBar.ResumeLayout(false);
            panelMenu.ResumeLayout(false);
            panelMenu.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel panelMainView;
        private FontAwesome.Sharp.IconButton iconButton8;
        private FontAwesome.Sharp.IconButton btnOvtView;
        private Label label1;

        private Panel panel1;
        private FontAwesome.Sharp.IconButton btnMenu;
        private PictureBox pictureBox1;
        private Panel panelDeskTop;
        private Panel panelTitleBar;
        private Panel panelMenu;
        private FontAwesome.Sharp.IconButton btnMinimize;
        private FontAwesome.Sharp.IconButton btnClose;
        private FontAwesome.Sharp.IconButton btnMaximize;
        private FontAwesome.Sharp.IconButton btnOctView;
    }
}
