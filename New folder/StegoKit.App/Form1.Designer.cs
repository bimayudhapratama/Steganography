namespace StegoKit.App
{
    partial class Form1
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
            pilih_file = new Button();
            lblPayload = new TextBox();
            button2 = new Button();
            picPreview = new PictureBox();
            pesan_rahasia = new RichTextBox();
            button1 = new Button();
            password = new TextBox();
            ((System.ComponentModel.ISupportInitialize)picPreview).BeginInit();
            SuspendLayout();
            // 
            // pilih_file
            // 
            pilih_file.Location = new Point(12, 40);
            pilih_file.Name = "pilih_file";
            pilih_file.Size = new Size(94, 29);
            pilih_file.TabIndex = 0;
            pilih_file.Text = "Pilih Cover";
            pilih_file.UseVisualStyleBackColor = true;
            pilih_file.Click += pilih_file_Click;
            // 
            // lblPayload
            // 
            lblPayload.Location = new Point(112, 42);
            lblPayload.Name = "lblPayload";
            lblPayload.ReadOnly = true;
            lblPayload.Size = new Size(282, 27);
            lblPayload.TabIndex = 2;
            // 
            // button2
            // 
            button2.Location = new Point(12, 411);
            button2.Name = "button2";
            button2.Size = new Size(176, 29);
            button2.TabIndex = 1;
            button2.Text = "Buat";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // picPreview
            // 
            picPreview.Location = new Point(12, 145);
            picPreview.Name = "picPreview";
            picPreview.Size = new Size(382, 195);
            picPreview.TabIndex = 3;
            picPreview.TabStop = false;
            // 
            // pesan_rahasia
            // 
            pesan_rahasia.Location = new Point(12, 346);
            pesan_rahasia.Name = "pesan_rahasia";
            pesan_rahasia.Size = new Size(382, 59);
            pesan_rahasia.TabIndex = 4;
            pesan_rahasia.Text = "";
            // 
            // button1
            // 
            button1.Location = new Point(213, 411);
            button1.Name = "button1";
            button1.Size = new Size(181, 29);
            button1.TabIndex = 5;
            button1.Text = "Scan";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // password
            // 
            password.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            password.Location = new Point(12, 110);
            password.Name = "password";
            password.Size = new Size(382, 27);
            password.TabIndex = 6;
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(406, 455);
            Controls.Add(password);
            Controls.Add(button1);
            Controls.Add(pesan_rahasia);
            Controls.Add(picPreview);
            Controls.Add(lblPayload);
            Controls.Add(button2);
            Controls.Add(pilih_file);
            Name = "Form1";
            Text = "Form1";
            ((System.ComponentModel.ISupportInitialize)picPreview).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Button pilih_file;
        private Button button2;
        private PictureBox picPreview;
        private RichTextBox pesan_rahasia;
        private Button button1;
        private TextBox password;
        private TextBox lblPayload;
    }
}
