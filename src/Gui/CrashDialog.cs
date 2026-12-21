using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Achunter.Gui
{
    /// <summary>Beklenmeyen hatalarda detay gosterir; panoya kopyalama ve GitHub bildirimi sunar.</summary>
    internal sealed class CrashDialog : Form
    {
        public const string IssuesUrl = "https://github.com/weracs/ACHunter/issues/new";

        public CrashDialog(Exception ex, string logPath)
        {
            Text = "ACHunter - Beklenmeyen Hata";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(580, 300);
            Font = new Font("Segoe UI", 9F);

            string details = (ex == null ? "(bilinmeyen hata)" : ex.ToString()) +
                             "\n\nAyrinti dosyasi: " + logPath;

            Label title = new Label();
            title.Text = "Beklenmeyen bir hata olustu.";
            title.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(16, 16);

            Label message = new Label();
            message.Text = ex == null ? "" : ex.Message;
            message.AutoSize = false;
            message.Size = new Size(540, 40);
            message.Location = new Point(16, 48);

            TextBox box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.Size = new Size(548, 170);
            box.Location = new Point(16, 92);
            box.Text = details;

            Button copy = new Button();
            copy.Text = "Panoya Kopyala";
            copy.Location = new Point(16, 272);
            copy.Width = 130;
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(details);
                    copy.Text = "Kopyalandi";
                }
                catch { }
            };

            Button issue = new Button();
            issue.Text = "GitHub'da Bildir";
            issue.Location = new Point(154, 272);
            issue.Width = 140;
            issue.Click += delegate
            {
                try
                {
                    Clipboard.SetText(details);
                    Process.Start(IssuesUrl);
                }
                catch { }
            };

            Button close = new Button();
            close.Text = "Kapat";
            close.DialogResult = DialogResult.OK;
            close.Location = new Point(484, 272);
            close.Width = 80;

            AcceptButton = close;
            CancelButton = close;
            Controls.Add(title);
            Controls.Add(message);
            Controls.Add(box);
            Controls.Add(copy);
            Controls.Add(issue);
            Controls.Add(close);
        }
    }
}
