namespace ROMVault
{
    partial class FrmProgressWindowFix
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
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
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FrmProgressWindowFix));
            splitContainer1 = new System.Windows.Forms.SplitContainer();
            cancelButton = new System.Windows.Forms.Button();
            progressBar = new System.Windows.Forms.ProgressBar();
            label = new System.Windows.Forms.Label();
            dataGridView1 = new System.Windows.Forms.DataGridView();
            DatTo = new System.Windows.Forms.DataGridViewTextBoxColumn();
            GameTo = new System.Windows.Forms.DataGridViewTextBoxColumn();
            RomTo = new System.Windows.Forms.DataGridViewTextBoxColumn();
            FileSize = new System.Windows.Forms.DataGridViewTextBoxColumn();
            Status = new System.Windows.Forms.DataGridViewTextBoxColumn();
            DatFrom = new System.Windows.Forms.DataGridViewTextBoxColumn();
            GameFrom = new System.Windows.Forms.DataGridViewTextBoxColumn();
            ROMFrom = new System.Windows.Forms.DataGridViewTextBoxColumn();
            dataGridViewTextBoxColumn1 = new System.Windows.Forms.DataGridViewTextBoxColumn();
            dataGridViewTextBoxColumn2 = new System.Windows.Forms.DataGridViewTextBoxColumn();
            dataGridViewTextBoxColumn3 = new System.Windows.Forms.DataGridViewTextBoxColumn();
            dataGridViewTextBoxColumn4 = new System.Windows.Forms.DataGridViewTextBoxColumn();
            dataGridViewTextBoxColumn5 = new System.Windows.Forms.DataGridViewTextBoxColumn();
            dataGridViewTextBoxColumn6 = new System.Windows.Forms.DataGridViewTextBoxColumn();
            dataGridViewTextBoxColumn7 = new System.Windows.Forms.DataGridViewTextBoxColumn();
            timer1 = new System.Windows.Forms.Timer(components);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            SuspendLayout();
            // 
            // splitContainer1
            // 
            splitContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
            splitContainer1.FixedPanel = System.Windows.Forms.FixedPanel.Panel1;
            splitContainer1.Location = new System.Drawing.Point(0, 0);
            splitContainer1.Name = "splitContainer1";
            splitContainer1.Orientation = System.Windows.Forms.Orientation.Horizontal;
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(cancelButton);
            splitContainer1.Panel1.Controls.Add(progressBar);
            splitContainer1.Panel1.Controls.Add(label);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(dataGridView1);
            splitContainer1.Panel2.Resize += splitContainer1_Panel2_Resize;
            splitContainer1.Size = new System.Drawing.Size(1027, 500);
            splitContainer1.SplitterDistance = 64;
            splitContainer1.TabIndex = 7;
            // 
            // cancelButton
            // 
            cancelButton.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            cancelButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            cancelButton.Location = new System.Drawing.Point(940, 32);
            cancelButton.Name = "cancelButton";
            cancelButton.Size = new System.Drawing.Size(75, 23);
            cancelButton.TabIndex = 9;
            cancelButton.Text = "Cancel";
            cancelButton.Click += CancelButtonClick;
            // 
            // progressBar
            // 
            progressBar.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            progressBar.Location = new System.Drawing.Point(12, 32);
            progressBar.Name = "progressBar";
            progressBar.Size = new System.Drawing.Size(907, 23);
            progressBar.TabIndex = 8;
            // 
            // label
            // 
            label.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            label.Location = new System.Drawing.Point(13, 9);
            label.Name = "label";
            label.Size = new System.Drawing.Size(1002, 20);
            label.TabIndex = 4;
            label.Text = "Starting operation...";
            label.UseMnemonic = false;
            // 
            // dataGridView1
            // 
            dataGridView1.AllowUserToAddRows = false;
            dataGridView1.AllowUserToDeleteRows = false;
            dataGridView1.AllowUserToResizeRows = false;
            dataGridView1.BackgroundColor = System.Drawing.Color.White;
            dataGridView1.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { DatTo, GameTo, RomTo, FileSize, Status, DatFrom, GameFrom, ROMFrom });
            dataGridView1.GridColor = System.Drawing.Color.FromArgb(224, 224, 224);
            dataGridView1.Location = new System.Drawing.Point(0, 0);
            dataGridView1.MultiSelect = false;
            dataGridView1.Name = "dataGridView1";
            dataGridView1.ReadOnly = true;
            dataGridView1.RowHeadersVisible = false;
            dataGridView1.RowTemplate.Height = 17;
            dataGridView1.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            dataGridView1.ShowCellErrors = false;
            dataGridView1.ShowCellToolTips = false;
            dataGridView1.ShowEditingIcon = false;
            dataGridView1.ShowRowErrors = false;
            dataGridView1.Size = new System.Drawing.Size(1027, 432);
            dataGridView1.TabIndex = 7;
            dataGridView1.VirtualMode = true;
            dataGridView1.CellFormatting += dataGridView1_CellFormatting;
            dataGridView1.CellValueNeeded += dataGridView1_CellValueNeeded;
            dataGridView1.SelectionChanged += DataGridView1SelectionChanged;
            // 
            // DatTo
            // 
            DatTo.HeaderText = "Directory (Fixing)";
            DatTo.Name = "DatTo";
            DatTo.ReadOnly = true;
            DatTo.Width = 250;
            // 
            // GameTo
            // 
            GameTo.HeaderText = "Archive (Fixing)";
            GameTo.Name = "GameTo";
            GameTo.ReadOnly = true;
            GameTo.Width = 200;
            // 
            // RomTo
            // 
            RomTo.HeaderText = "File (Fixing)";
            RomTo.Name = "RomTo";
            RomTo.ReadOnly = true;
            RomTo.Width = 200;
            // 
            // FileSize
            // 
            FileSize.HeaderText = "Size (Fixing)";
            FileSize.Name = "FileSize";
            FileSize.ReadOnly = true;
            // 
            // Status
            // 
            Status.HeaderText = "Status";
            Status.Name = "Status";
            Status.ReadOnly = true;
            // 
            // DatFrom
            // 
            DatFrom.HeaderText = "Directory (From)";
            DatFrom.Name = "DatFrom";
            DatFrom.ReadOnly = true;
            DatFrom.Width = 150;
            // 
            // GameFrom
            // 
            GameFrom.HeaderText = "Archive (From)";
            GameFrom.Name = "GameFrom";
            GameFrom.ReadOnly = true;
            // 
            // ROMFrom
            // 
            ROMFrom.HeaderText = "File (From)";
            ROMFrom.Name = "ROMFrom";
            ROMFrom.ReadOnly = true;
            // 
            // dataGridViewTextBoxColumn1
            // 
            dataGridViewTextBoxColumn1.HeaderText = "Dat (Fixing)";
            dataGridViewTextBoxColumn1.Name = "dataGridViewTextBoxColumn1";
            dataGridViewTextBoxColumn1.ReadOnly = true;
            dataGridViewTextBoxColumn1.Width = 150;
            // 
            // dataGridViewTextBoxColumn2
            // 
            dataGridViewTextBoxColumn2.HeaderText = "Game (Fixing)";
            dataGridViewTextBoxColumn2.Name = "dataGridViewTextBoxColumn2";
            dataGridViewTextBoxColumn2.ReadOnly = true;
            // 
            // dataGridViewTextBoxColumn3
            // 
            dataGridViewTextBoxColumn3.HeaderText = "ROM (Fixing)";
            dataGridViewTextBoxColumn3.Name = "dataGridViewTextBoxColumn3";
            dataGridViewTextBoxColumn3.ReadOnly = true;
            // 
            // dataGridViewTextBoxColumn4
            // 
            dataGridViewTextBoxColumn4.HeaderText = "Status";
            dataGridViewTextBoxColumn4.Name = "dataGridViewTextBoxColumn4";
            dataGridViewTextBoxColumn4.ReadOnly = true;
            // 
            // dataGridViewTextBoxColumn5
            // 
            dataGridViewTextBoxColumn5.HeaderText = "Dat (From)";
            dataGridViewTextBoxColumn5.Name = "dataGridViewTextBoxColumn5";
            dataGridViewTextBoxColumn5.ReadOnly = true;
            dataGridViewTextBoxColumn5.Width = 150;
            // 
            // dataGridViewTextBoxColumn6
            // 
            dataGridViewTextBoxColumn6.HeaderText = "Game (From)";
            dataGridViewTextBoxColumn6.Name = "dataGridViewTextBoxColumn6";
            dataGridViewTextBoxColumn6.ReadOnly = true;
            // 
            // dataGridViewTextBoxColumn7
            // 
            dataGridViewTextBoxColumn7.HeaderText = "Rom (From)";
            dataGridViewTextBoxColumn7.Name = "dataGridViewTextBoxColumn7";
            dataGridViewTextBoxColumn7.ReadOnly = true;
            // 
            // timer1
            // 
            timer1.Tick += Timer1Tick;
            // 
            // FrmProgressWindowFix
            // 
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            BackColor = System.Drawing.Color.White;
            CancelButton = cancelButton;
            ClientSize = new System.Drawing.Size(1027, 500);
            Controls.Add(splitContainer1);
            Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
            Name = "FrmProgressWindowFix";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Fixing Files";
            Shown += FrmProgressWindowFixShown;
            Resize += FrmProgressWindowFixResize;
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
            ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.DataGridViewTextBoxColumn dataGridViewTextBoxColumn1;
        private System.Windows.Forms.DataGridViewTextBoxColumn dataGridViewTextBoxColumn2;
        private System.Windows.Forms.DataGridViewTextBoxColumn dataGridViewTextBoxColumn3;
        private System.Windows.Forms.DataGridViewTextBoxColumn dataGridViewTextBoxColumn4;
        private System.Windows.Forms.DataGridViewTextBoxColumn dataGridViewTextBoxColumn5;
        private System.Windows.Forms.DataGridViewTextBoxColumn dataGridViewTextBoxColumn6;
        private System.Windows.Forms.DataGridViewTextBoxColumn dataGridViewTextBoxColumn7;
        private System.Windows.Forms.SplitContainer splitContainer1;
        private System.Windows.Forms.Label label;
        private System.Windows.Forms.Button cancelButton;
        private System.Windows.Forms.ProgressBar progressBar;
        private System.Windows.Forms.DataGridViewTextBoxColumn DatTo;
        private System.Windows.Forms.DataGridViewTextBoxColumn GameTo;
        private System.Windows.Forms.DataGridViewTextBoxColumn RomTo;
        private System.Windows.Forms.DataGridViewTextBoxColumn Status;
        private System.Windows.Forms.DataGridViewTextBoxColumn DatFrom;
        private System.Windows.Forms.DataGridViewTextBoxColumn GameFrom;
        private System.Windows.Forms.DataGridViewTextBoxColumn ROMFrom;
        private System.Windows.Forms.DataGridViewTextBoxColumn FileSize;
        private System.Windows.Forms.DataGridView dataGridView1;
        private System.Windows.Forms.Timer timer1;
    }
}