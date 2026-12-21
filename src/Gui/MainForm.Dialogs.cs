using System;
using System.Drawing;
using System.Windows.Forms;

namespace Achunter.Gui
{
    /// <summary>Basarimlari bir sureye yayarak acmak icin kucuk secim penceresi.</summary>
    internal sealed class ScheduleDialog : Form
    {
        public int TotalMinutes { get; private set; }
        public bool SelectedOnly { get; private set; }

        private readonly NumericUpDown _numMinutes;
        private readonly RadioButton _rbSelected;

        public ScheduleDialog(int selectedCount, int lockedCount)
        {
            Text = "Başarımları Zamanla";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(440, 190);
            Font = new Font("Segoe UI", 9F);

            Label label = new Label();
            label.Text = "Toplam süre (dakika):";
            label.AutoSize = true;
            label.Location = new Point(16, 22);

            _numMinutes = new NumericUpDown();
            _numMinutes.Minimum = 1;
            _numMinutes.Maximum = 525600;
            _numMinutes.Value = 60;
            _numMinutes.Location = new Point(190, 20);
            _numMinutes.Width = 120;

            _rbSelected = new RadioButton();
            _rbSelected.Text = "Seçili başarımlar (" + selectedCount + ")";
            _rbSelected.AutoSize = true;
            _rbSelected.Location = new Point(16, 60);
            _rbSelected.Checked = selectedCount > 0;
            _rbSelected.Enabled = selectedCount > 0;

            RadioButton rbAll = new RadioButton();
            rbAll.Text = "Tüm kilitli başarımlar (" + lockedCount + ")";
            rbAll.AutoSize = true;
            rbAll.Location = new Point(16, 86);
            rbAll.Checked = selectedCount == 0;

            Button ok = new Button();
            ok.Text = "Zamanla";
            ok.DialogResult = DialogResult.OK;
            ok.Location = new Point(240, 140);
            ok.Width = 90;

            Button cancel = new Button();
            cancel.Text = "İptal";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Location = new Point(336, 140);
            cancel.Width = 90;

            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(label);
            Controls.Add(_numMinutes);
            Controls.Add(_rbSelected);
            Controls.Add(rbAll);
            Controls.Add(ok);
            Controls.Add(cancel);

            ok.Click += delegate
            {
                TotalMinutes = (int)_numMinutes.Value;
                SelectedOnly = _rbSelected.Checked;
            };
        }
    }

    /// <summary>Arkadasin SteamID'sini sormak icin pencere.</summary>
    internal sealed class FriendCopyDialog : Form
    {
        public string SteamIdOrUrl { get; private set; }

        public FriendCopyDialog()
        {
            Text = "Arkadaştan Kopyala";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 150);
            Font = new Font("Segoe UI", 9F);

            Label label = new Label();
            label.Text = "Arkadaşın SteamID64'ü, profil linki veya takma adı:";
            label.AutoSize = true;
            label.Location = new Point(16, 16);

            TextBox input = new TextBox();
            input.Location = new Point(16, 44);
            input.Width = 440;

            Label hint = new Label();
            hint.Text = "Örnek: 76561198000000000 veya steamcommunity.com/id/kullaniciadi";
            hint.AutoSize = true;
            hint.Location = new Point(16, 74);

            Button ok = new Button();
            ok.Text = "Kopyala";
            ok.DialogResult = DialogResult.OK;
            ok.Location = new Point(280, 105);
            ok.Width = 90;

            Button cancel = new Button();
            cancel.Text = "İptal";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Location = new Point(376, 105);
            cancel.Width = 90;

            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(label);
            Controls.Add(input);
            Controls.Add(hint);
            Controls.Add(ok);
            Controls.Add(cancel);

            ok.Click += delegate { SteamIdOrUrl = input.Text.Trim(); };
        }
    }
}
