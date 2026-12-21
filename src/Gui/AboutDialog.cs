using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Achunter.Gui
{
    /// <summary>Öneri/hata bildirimi için iletişim penceresi (tıklanabilir Discord bağlantısı).</summary>
    internal sealed class AboutDialog : Form
    {
        public const string DiscordUrl = "http://discord.com/users/1187478888335544475";

        public AboutDialog()
        {
            Text = "Feedback / Bug Report";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 140);
            Font = new Font("Segoe UI", 9F);

            Label message = new Label();
            message.Text = "For suggestions and bug reports:";
            message.AutoSize = true;
            message.Location = new Point(16, 24);

            LinkLabel link = new LinkLabel();
            link.Text = "scarew";
            link.AutoSize = true;
            link.LinkColor = Color.FromArgb(102, 192, 244);
            link.ActiveLinkColor = Color.White;
            link.VisitedLinkColor = Color.FromArgb(102, 192, 244);
            link.Location = new Point(160, 24);
            link.LinkClicked += delegate
            {
                try { Process.Start(DiscordUrl); }
                catch { }
            };

            Button close = new Button();
            close.Text = "Close";
            close.DialogResult = DialogResult.OK;
            close.Location = new Point(380, 96);
            close.Width = 84;

            AcceptButton = close;
            CancelButton = close;
            Controls.Add(message);
            Controls.Add(link);
            Controls.Add(close);
        }
    }
}
