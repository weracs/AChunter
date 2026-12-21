using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Achunter.Core.Apps;
using Achunter.Core.Backup;
using Achunter.Core.History;
using Achunter.Core.Schedule;
using Achunter.Core.Schema;
using Achunter.Core.Settings;
using Achunter.Core.Steam;

namespace Achunter.Gui
{
    public sealed partial class MainForm : Form
    {
        // --- altyapi ---
        private readonly string _steamPath;
        private readonly string _language;
        private readonly AppNameCache _names;
        private Theme _theme;
        private SteamConnection _steam;
        private CallbackPump _pump;
        private BackupManager _backups;

        // --- kutuphane ---
        private List<GameEntry> _games = new List<GameEntry>();
        private Dictionary<uint, GameEntry> _byId = new Dictionary<uint, GameEntry>();
        private GameEntry _current;
        private GameSchema _schema;
        private bool _loading;
        private bool _closing;
        private bool _namesFetching;
        private string _filter = "all";
        private string _activePage = "ach";
        private AppCountsCache _counts;
        private AppSettings _settings;
        private readonly string _settingsPath;
        private readonly string _dataDir;
        private List<AchievementDef> _achList = new List<AchievementDef>();
        private Dictionary<string, AchState> _achStates = new Dictionary<string, AchState>();
        private Dictionary<string, Image> _iconCache = new Dictionary<string, Image>();
        private int _iconGeneration;
        private NotifyIcon _tray;
        private System.Diagnostics.Process _idleProcess;
        private HistoryStore _history;
        private ScheduleStore _schedule;
        private System.Windows.Forms.Timer _scheduleTimer;
        private bool _scheduleBusy;

        private sealed class AchState
        {
            public bool Achieved;
            public uint UnlockTime;
            public float Percent;
            public bool HasPercent;
        }

        // --- yazi tipleri ---
        private readonly Font _fontBase = new Font("Segoe UI Variable Text", 9F);
        private readonly Font _fontSmall = new Font("Segoe UI", 8F);
        private readonly Font _fontBold = new Font("Segoe UI", 9F, FontStyle.Bold);
        private readonly Font _fontList = new Font("Segoe UI", 10F);
        private readonly Font _fontTitle = new Font("Segoe UI", 18F, FontStyle.Bold);
        private readonly Font _fontHeader = new Font("Segoe UI", 9F, FontStyle.Bold);

        // --- kenar cubugu ---
        private TextBox _txtSearch;
        private Button _btnFilterAll;
        private Button _btnFilterInstalled;
        private Button _btnFilterSchema;
        private ListBox _lstGames;
        private Label _lblLibraryCount;
        private System.Windows.Forms.Timer _searchTimer;

        // --- ust baslik ---
        private Label _lblGameTitle;
        private Label _lblGameSub;
        private Label _lblDashGames;
        private Label _lblDashInstalled;
        private Label _lblDashSchema;
        private Label _lblDashAch;

        // --- gezinme ---
        private Button _btnNavDash;
        private Button _btnNavAch;
        private Button _btnNavStats;
        private Button _btnNavBatch;
        private Button _btnNavBackup;
        private Panel _pageHost;
        private Panel _pageDash;
        private Panel _pageAch;
        private Panel _pageStats;
        private Panel _pageBatch;
        private Panel _pageBackup;

        // --- basarimlar ---
        private DataGridView _dgvAch;
        private Button _btnUnlockAll;
        private Button _btnLockAll;
        private Button _btnUnlockSel;
        private Button _btnLockSel;
        private Button _btnRefreshAch;
        private CheckBox _chkSelectAll;
        private CheckBox _chkIdle;
        private TextBox _txtAchSearch;
        private ComboBox _cboAchSort;
        private Button _btnUndo;
        private Button _btnSchedule;
        private Button _btnCopyFriend;

        // --- istatistikler ---
        private DataGridView _dgvStats;
        private Button _btnRefreshStats;
        private Button _btnApplyStats;

        // --- toplu islem ---
        private ComboBox _cboBatchOp;
        private ComboBox _cboBatchSource;
        private NumericUpDown _numBatchLimit;
        private NumericUpDown _numBatchDelay;
        private Button _btnBatchStart;
        private Button _btnBatchStop;
        private ProgressBar _prgBatch;
        private Label _lblBatchStatus;
        private TextBox _txtBatchLog;
        private ListBox _lstScheduled;
        private Button _btnCancelScheduled;
        private Button _btnRefreshScheduled;
        private bool _batchRunning;
        private volatile bool _batchStop;

        // --- yedekler ---
        private ListBox _lstBackups;
        private Button _btnBackupNow;
        private Button _btnRestoreBackup;
        private Button _btnExport;
        private Button _btnImport;
        private Button _btnDeleteBackup;
        private Button _btnOpenBackupDir;
        private TextBox _txtLog;

        // --- durum ---
        private StatusStrip _status;
        private ToolStripStatusLabel _lblSteamStatus;
        private ToolStripStatusLabel _lblInfo;

        public MainForm()
        {
            _steamPath = SteamLocator.FindSteamPath();
            _language = SteamLocator.GetSteamLanguage();
            _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ACHunter");
            _settingsPath = Path.Combine(_dataDir, "settings.json");
            _settings = AppSettings.Load(_settingsPath);
            _names = new AppNameCache(Path.Combine(_dataDir, "appnames.tsv"));
            _counts = new AppCountsCache(Path.Combine(_dataDir, "counts.tsv"));
            _filter = string.IsNullOrEmpty(_settings.Filter) ? "all" : _settings.Filter;
            _theme = _settings.DarkTheme ? Theme.Dark : Theme.Light;

            Text = "ACHunter 1.0.2 - Steam Başarım Yöneticisi";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int maxWidth = Math.Max(900, workArea.Width - 20);
            int maxHeight = Math.Max(560, workArea.Height - 20);
            int width = Math.Min(_settings.WindowWidth > 900 ? _settings.WindowWidth : 1280, maxWidth);
            int height = Math.Min(_settings.WindowHeight > 560 ? _settings.WindowHeight : 760, maxHeight);
            ClientSize = new Size(width, height);
            MinimumSize = new Size(Math.Min(1000, maxWidth), Math.Min(620, maxHeight));
            StartPosition = FormStartPosition.CenterScreen;
            Font = _fontBase;
            DoubleBuffered = true;
            KeyPreview = true;
            KeyDown += MainForm_KeyDown;

            BuildUi();
            ApplyTheme(_theme);
        }

        // =====================================================================
        //  Arayuz kurulumu
        // =====================================================================

        private void BuildUi()
        {
            BuildMenu();

            _status = new StatusStrip();
            _lblSteamStatus = new ToolStripStatusLabel("Steam: bağlı değil");
            _lblInfo = new ToolStripStatusLabel("");
            _lblInfo.Spring = true;
            _lblInfo.TextAlign = ContentAlignment.MiddleRight;
            _status.Items.Add(_lblSteamStatus);
            _status.Items.Add(_lblInfo);
            Controls.Add(_status);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 370));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(body);
            body.BringToFront();

            body.Controls.Add(BuildSidebar(), 0, 0);
            body.Controls.Add(BuildContent(), 1, 0);
            SetupTooltips();
#if CUSTOM_CHROME
            FormBorderStyle = FormBorderStyle.None;
            Panel caption = BuildCaption();
            Controls.Add(caption);
            Resize += delegate
            {
                if (WindowState == FormWindowState.Maximized)
                    MaximizedBounds = Screen.FromControl(this).WorkingArea;
            };
#endif
        }

#if CUSTOM_CHROME
        private const int WmNcHitTest = 0x84;
        private const int WmNcLButtonDown = 0xA1;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessagePtr(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private Panel BuildCaption()
        {
            Panel caption = new Panel();
            caption.Dock = DockStyle.Top;
            caption.Height = 32;
            caption.BackColor = _theme.Surface;

            PictureBox icon = new PictureBox();
            icon.Size = new Size(16, 16);
            icon.Location = new Point(10, 8);
            icon.SizeMode = PictureBoxSizeMode.StretchImage;
            try { icon.Image = Icon.ToBitmap(); } catch { }
            caption.Controls.Add(icon);

            Label title = new Label();
            title.Text = "ACHunter";
            title.AutoSize = true;
            title.Location = new Point(34, 8);
            caption.Controls.Add(title);

            Button close = CaptionButton("\u2715");
            close.Click += delegate { Close(); };
            Button maximize = CaptionButton("\u25A1");
            maximize.Click += delegate
            {
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            };
            Button minimize = CaptionButton("\u2014");
            minimize.Click += delegate { WindowState = FormWindowState.Minimized; };
            caption.Controls.Add(close);
            caption.Controls.Add(maximize);
            caption.Controls.Add(minimize);
            caption.Resize += delegate
            {
                close.Left = caption.Width - close.Width;
                maximize.Left = close.Left - maximize.Width;
                minimize.Left = maximize.Left - minimize.Width;
            };

            caption.MouseDown += DragCaption;
            icon.MouseDown += DragCaption;
            title.MouseDown += DragCaption;
            caption.DoubleClick += delegate { maximize.PerformClick(); };
            return caption;
        }

        private Button CaptionButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Size = new Size(46, 32);
            b.Top = 0;
            b.BackColor = _theme.Surface;
            b.ForeColor = _theme.Text;
            b.TabStop = false;
            b.Tag = "caption";
            return b;
        }

        private void DragCaption(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;
            ReleaseCapture();
            SendMessagePtr(Handle, WmNcLButtonDown, (IntPtr)2, IntPtr.Zero);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmNcHitTest)
            {
                base.WndProc(ref m);
                int lp = m.LParam.ToInt32();
                Point pos = PointToClient(new Point(lp & 0xFFFF, (lp >> 16) & 0xFFFF));
                const int edge = 6;
                bool left = pos.X <= edge;
                bool right = pos.X >= ClientSize.Width - edge;
                bool top = pos.Y <= edge;
                bool bottom = pos.Y >= ClientSize.Height - edge;
                if (left || right || top || bottom)
                {
                    if (top && left) m.Result = (IntPtr)13;
                    else if (top && right) m.Result = (IntPtr)14;
                    else if (bottom && left) m.Result = (IntPtr)16;
                    else if (bottom && right) m.Result = (IntPtr)17;
                    else if (left) m.Result = (IntPtr)10;
                    else if (right) m.Result = (IntPtr)11;
                    else if (top) m.Result = (IntPtr)12;
                    else if (bottom) m.Result = (IntPtr)15;
                }
                return;
            }
            base.WndProc(ref m);
        }
#endif

        /// <summary>Kontrollere aciklama balonlari ekler.</summary>
        private void SetupTooltips()
        {
            ToolTip tip = new ToolTip();
            tip.AutoPopDelay = 8000;
            tip.InitialDelay = 400;
            tip.ReshowDelay = 100;
            tip.SetToolTip(_txtSearch, "Oyun adı veya AppID ile ara (Ctrl+F)");
            tip.SetToolTip(_lstGames, "Çoklu seçim: Ctrl / Shift");
            tip.SetToolTip(_btnFilterAll, "Tüm uygulamalar");
            tip.SetToolTip(_btnFilterInstalled, "Sadece kurulu oyunlar");
            tip.SetToolTip(_btnFilterSchema, "Başarım şeması bulunan oyunlar");
            tip.SetToolTip(_txtAchSearch, "Başarım adı veya API adı ile ara");
            tip.SetToolTip(_cboAchSort, "Başarımları sırala");
            tip.SetToolTip(_dgvAch, "Satırı çift tıklayarak seçimi değiştir; butonlarla uygula");
            tip.SetToolTip(_btnUnlockAll, "Bu oyundaki tüm başarımları aç");
            tip.SetToolTip(_btnLockAll, "Bu oyundaki tüm başarımları kapat");
            tip.SetToolTip(_btnUnlockSel, "Seçili başarımları aç");
            tip.SetToolTip(_btnLockSel, "Seçili başarımları kapat");
            tip.SetToolTip(_btnRefreshAch, "Başarım durumlarını Steam'den yeniden oku (F5)");
            tip.SetToolTip(_chkIdle, "Steam'de oyunu oynuyormuş gibi görün (oyunu başlatmadan)");
            tip.SetToolTip(_btnUndo, "Son işlemi geri al");
            tip.SetToolTip(_btnSchedule, "Seçili başarımları bir süreye yayarak aç");
            tip.SetToolTip(_btnCopyFriend, "Bir arkadaşın başarım durumunu kopyala");
            tip.SetToolTip(_dgvStats, "Değeri düzenleyip Uygula'ya bas");
            tip.SetToolTip(_cboBatchOp, "Uygulanacak işlem");
            tip.SetToolTip(_cboBatchSource, "Hangi oyunlar üzerinde çalışacağı");
            tip.SetToolTip(_numBatchLimit, "İşlenecek en fazla oyun sayısı (0 = sınırsız)");
            tip.SetToolTip(_numBatchDelay, "Her oyundan sonra beklenecek süre");
            tip.SetToolTip(_btnBatchStart, "Toplu işlemi başlat");
            tip.SetToolTip(_btnBatchStop, "Toplu işlemi durdur");
            tip.SetToolTip(_lstScheduled, "Zamanlanmış başarımlar; uygulama açıkken çalışır");
        }

        private void BuildMenu()
        {
            MenuStrip menu = new MenuStrip();
            menu.Padding = new Padding(10, 6, 0, 6);
            menu.Font = new Font("Segoe UI", 9.5F);
            menu.ShowItemToolTips = false;
            ToolStripMenuItem fileMenu = new ToolStripMenuItem("File");
            fileMenu.DropDownItems.Add(new ToolStripMenuItem("Export...", null, delegate { ExportBackup(); }));
            fileMenu.DropDownItems.Add(new ToolStripMenuItem("Import...", null, delegate { ImportBackup(); }));
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add(new ToolStripMenuItem("Exit", null, delegate { Close(); }));
            menu.Items.Add(fileMenu);

            ToolStripMenuItem steamMenu = new ToolStripMenuItem("Steam");
            steamMenu.DropDownItems.Add(new ToolStripMenuItem("Reconnect", null, delegate { Reconnect(); }));
            steamMenu.DropDownItems.Add(new ToolStripMenuItem("Reload Library", null, delegate { ReloadLibrary(); }));
            menu.Items.Add(steamMenu);

            ToolStripMenuItem viewMenu = new ToolStripMenuItem("View");
            viewMenu.DropDownItems.Add(new ToolStripMenuItem("Dark Theme", null, delegate { SetTheme(Theme.Dark); }));
            viewMenu.DropDownItems.Add(new ToolStripMenuItem("Light Theme", null, delegate { SetTheme(Theme.Light); }));
            viewMenu.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem trayItem = new ToolStripMenuItem("Minimize to tray");
            trayItem.CheckOnClick = true;
            trayItem.Checked = _settings.MinimizeToTray;
            trayItem.CheckedChanged += delegate { _settings.MinimizeToTray = trayItem.Checked; };
            viewMenu.DropDownItems.Add(trayItem);
            menu.Items.Add(viewMenu);

            ToolStripMenuItem helpMenu = new ToolStripMenuItem("Help");
            helpMenu.DropDownItems.Add(new ToolStripMenuItem("Check for Updates", null, delegate { CheckForUpdatesAuto(); }));
            helpMenu.DropDownItems.Add(new ToolStripMenuItem("About", null, delegate { ShowAbout(); }));
            helpMenu.DropDownItems.Add(new ToolStripMenuItem("Feedback / Bug Report", null, delegate { ShowFeedbackDialog(); }));
            menu.Items.Add(helpMenu);

            MainMenuStrip = menu;
            Controls.Add(menu);
        }

        private Control BuildSidebar()
        {
            TableLayoutPanel side = new TableLayoutPanel();
            side.Dock = DockStyle.Fill;
            side.ColumnCount = 1;
            side.RowCount = 5;
            side.Padding = new Padding(14, 10, 14, 10);
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Panel header = new Panel();
            header.AutoSize = true;
            header.Dock = DockStyle.Fill;
            Label title = new Label();
            title.Text = "LIBRARY";
            title.Font = _fontHeader;
            title.AutoSize = true;
            title.Location = new Point(0, 4);
            _lblLibraryCount = new Label();
            _lblLibraryCount.Text = "";
            _lblLibraryCount.Font = _fontSmall;
            _lblLibraryCount.AutoSize = true;
            _lblLibraryCount.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _lblLibraryCount.Location = new Point(250, 7);
            header.Controls.Add(title);
            header.Controls.Add(_lblLibraryCount);
            side.Controls.Add(header, 0, 0);

            _txtSearch = new TextBox();
            _txtSearch.Dock = DockStyle.Top;
            _txtSearch.Font = new Font("Segoe UI", 10F);
            _txtSearch.Margin = new Padding(0, 8, 0, 8);
            // 30 bin oyunluk listede her tus vurusunda filtrelemek yerine 250 ms bekle
            _searchTimer = new System.Windows.Forms.Timer();
            _searchTimer.Interval = 250;
            _searchTimer.Tick += delegate { _searchTimer.Stop(); RefreshGameList(); };
            _txtSearch.TextChanged += delegate { _searchTimer.Stop(); _searchTimer.Start(); };
            side.Controls.Add(_txtSearch, 0, 1);

            FlowLayoutPanel filters = new FlowLayoutPanel();
            filters.Dock = DockStyle.Fill;
            filters.AutoSize = true;
            filters.WrapContents = false;
            filters.Margin = new Padding(0, 0, 0, 8);
            _btnFilterAll = FilterButton("All", "all");
            _btnFilterInstalled = FilterButton("Installed", "installed");
            _btnFilterSchema = FilterButton("With achievements", "schema");
            filters.Controls.Add(_btnFilterAll);
            filters.Controls.Add(_btnFilterInstalled);
            filters.Controls.Add(_btnFilterSchema);
            side.Controls.Add(filters, 0, 2);

            _lstGames = new ListBox();
            _lstGames.Dock = DockStyle.Fill;
            _lstGames.IntegralHeight = false;
            _lstGames.BorderStyle = BorderStyle.None;
            _lstGames.SelectionMode = SelectionMode.MultiExtended;
            _lstGames.DrawMode = DrawMode.OwnerDrawFixed;
            _lstGames.ItemHeight = 40;
            try
            {
                typeof(Control).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(_lstGames, true, null);
            }
            catch { }
            _lstGames.DrawItem += DrawGameItem;
            _lstGames.SelectedIndexChanged += delegate { OnGameSelected(); };
            side.Controls.Add(_lstGames, 0, 3);

            Label hint = new Label();
            hint.Text = "Multi-select: Ctrl / Shift  -  used in batch operations";
            hint.Font = _fontSmall;
            hint.AutoSize = true;
            hint.Margin = new Padding(0, 8, 0, 0);
            side.Controls.Add(hint, 0, 4);

            return side;
        }

        private Button FilterButton(string text, string key)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Margin = new Padding(0, 0, 6, 0);
            b.Padding = new Padding(8, 2, 8, 2);
            b.Tag = key;
            b.Click += delegate
            {
                _filter = key;
                UpdateFilterButtons();
                RefreshGameList();
            };
            return b;
        }

        private Control BuildContent()
        {
            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.ColumnCount = 1;
            content.RowCount = 3;
            content.Padding = new Padding(16, 10, 16, 10);
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            _lblGameTitle = new Label();
            _lblGameTitle.Text = "ACHunter'a hoş geldin";
            _lblGameTitle.Font = _fontTitle;
            _lblGameTitle.AutoSize = true;
            _lblGameTitle.Location = new Point(0, 6);
            _lblGameSub = new Label();
            _lblGameSub.Text = "Soldan bir oyun seç: başarımlar, istatistikler ve toplu işlemler burada görünecek.";
            _lblGameSub.Font = _fontSmall;
            _lblGameSub.AutoSize = true;
            _lblGameSub.Location = new Point(2, 44);
            header.Controls.Add(_lblGameTitle);
            header.Controls.Add(_lblGameSub);
            content.Controls.Add(header, 0, 0);

            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.WrapContents = false;
            _btnNavDash = NavButton("Dashboard", "dash");
            _btnNavAch = NavButton("Achievements", "ach");
            _btnNavStats = NavButton("Statistics", "stats");
            _btnNavBatch = NavButton("Batch", "batch");
            _btnNavBackup = NavButton("Backups", "backup");
            nav.Controls.Add(_btnNavDash);
            nav.Controls.Add(_btnNavAch);
            nav.Controls.Add(_btnNavStats);
            nav.Controls.Add(_btnNavBatch);
            nav.Controls.Add(_btnNavBackup);
            content.Controls.Add(nav, 0, 1);

            _pageHost = new Panel();
            _pageHost.Dock = DockStyle.Fill;
            content.Controls.Add(_pageHost, 0, 2);

            _pageDash = BuildDashboardPage();
            _pageAch = BuildAchievementsPage();
            _pageStats = BuildStatsPage();
            _pageBatch = BuildBatchPage();
            _pageBackup = BuildBackupPage();
            foreach (Panel page in new Panel[] { _pageDash, _pageAch, _pageStats, _pageBatch, _pageBackup })
            {
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                _pageHost.Controls.Add(page);
            }
            ShowPage("ach");

            return content;
        }

        private Button NavButton(string text, string page)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = false;
            b.Width = 118;
            b.Height = 32;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Margin = new Padding(0, 0, 8, 0);
            b.Tag = page;
            b.Click += delegate { ShowPage(page); };
            return b;
        }

        private void ShowPage(string key)
        {
            _activePage = key;
            _pageDash.Visible = key == "dash";
            _pageAch.Visible = key == "ach";
            _pageStats.Visible = key == "stats";
            _pageBatch.Visible = key == "batch";
            _pageBackup.Visible = key == "backup";
            StyleNav(_btnNavDash, key == "dash");
            StyleNav(_btnNavAch, key == "ach");
            StyleNav(_btnNavStats, key == "stats");
            StyleNav(_btnNavBatch, key == "batch");
            StyleNav(_btnNavBackup, key == "backup");
            UpdateDashboard();
        }

        private void StyleNav(Button b, bool active)
        {
            b.BackColor = active ? _theme.Accent : _theme.Surface;
            b.ForeColor = active ? _theme.AccentText : _theme.Text;
            b.Font = active ? _fontBold : _fontBase;
        }

        private Panel BuildAchievementsPage()
        {
            Panel page = new Panel();
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Fill;
            bar.WrapContents = false;
            _btnUnlockAll = ToolButton("Unlock All", delegate { ApplyAchievements(true, true); }, true);
            _btnLockAll = ToolButton("Lock All", delegate { ApplyAchievements(false, true); }, false);
            _btnUnlockSel = ToolButton("Unlock Selected", delegate { ApplyAchievements(true, false); }, false);
            _btnLockSel = ToolButton("Lock Selected", delegate { ApplyAchievements(false, false); }, false);
            _btnRefreshAch = ToolButton("Yenile", delegate { RefreshAchievementStates(); }, false);
            _chkSelectAll = new CheckBox();
            _chkSelectAll.Text = "Select all";
            _chkSelectAll.AutoSize = true;
            _chkSelectAll.Margin = new Padding(12, 8, 0, 0);
            _chkSelectAll.CheckedChanged += delegate { SetAllChecked(_chkSelectAll.Checked); };
            bar.Controls.Add(_btnUnlockAll);
            bar.Controls.Add(_btnLockAll);
            bar.Controls.Add(_btnUnlockSel);
            bar.Controls.Add(_btnLockSel);
            bar.Controls.Add(_btnRefreshAch);
            bar.Controls.Add(_chkSelectAll);
            bar.WrapContents = true;
            _chkIdle = new CheckBox();
            _chkIdle.Text = "Show as playing (idle)";
            _chkIdle.AutoSize = true;
            _chkIdle.Margin = new Padding(24, 8, 0, 0);
            _chkIdle.CheckedChanged += delegate { ToggleIdle(); };
            bar.Controls.Add(_chkIdle);
            foreach (Button b in new Button[] { _btnUnlockAll, _btnLockAll, _btnUnlockSel, _btnLockSel, _btnRefreshAch })
                b.Margin = new Padding(0, 7, 8, 0);
            _chkSelectAll.Margin = new Padding(16, 11, 0, 0);
            _chkIdle.Margin = new Padding(24, 11, 0, 0);
            layout.Controls.Add(bar, 0, 0);

            FlowLayoutPanel searchBar = new FlowLayoutPanel();
            searchBar.Dock = DockStyle.Fill;
            searchBar.WrapContents = false;
            searchBar.Padding = new Padding(0, 2, 0, 2);
            Label searchLabel = new Label();
            searchLabel.Text = "Search:";
            searchLabel.AutoSize = true;
            searchLabel.Margin = new Padding(0, 8, 6, 0);
            _txtAchSearch = new TextBox();
            _txtAchSearch.Width = 240;
            _txtAchSearch.Margin = new Padding(0, 6, 12, 0);
            _txtAchSearch.TextChanged += delegate { RebuildAchievementGrid(); };
            Label sortLabel = new Label();
            sortLabel.Text = "Sort:";
            sortLabel.AutoSize = true;
            sortLabel.Margin = new Padding(0, 8, 6, 0);
            _cboAchSort = new ComboBox();
            _cboAchSort.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboAchSort.Width = 190;
            _cboAchSort.Margin = new Padding(0, 6, 12, 0);
            _cboAchSort.Items.Add("Default");
            _cboAchSort.Items.Add("Locked first");
            _cboAchSort.Items.Add("By name");
            _cboAchSort.Items.Add("Rarity (high first)");
            _cboAchSort.SelectedIndex = 0;
            _cboAchSort.SelectedIndexChanged += delegate { RebuildAchievementGrid(); };
            searchBar.Controls.Add(searchLabel);
            searchBar.Controls.Add(_txtAchSearch);
            searchBar.Controls.Add(sortLabel);
            searchBar.Controls.Add(_cboAchSort);
            _btnUndo = ToolButton("Undo", delegate { UndoLast(); }, false);
            _btnSchedule = ToolButton("Schedule...", delegate { ScheduleAchievements(); }, false);
            _btnCopyFriend = ToolButton("From friend...", delegate { CopyFromFriendDialog(); }, false);
            _btnUndo.Margin = new Padding(0, 4, 8, 0);
            _btnSchedule.Margin = new Padding(0, 4, 8, 0);
            _btnCopyFriend.Margin = new Padding(0, 4, 8, 0);
            searchBar.Controls.Add(_btnUndo);
            searchBar.Controls.Add(_btnSchedule);
            searchBar.Controls.Add(_btnCopyFriend);
            layout.Controls.Add(searchBar, 0, 1);

            _dgvAch = new DataGridView();
            SetupGrid(_dgvAch);
            _dgvAch.RowTemplate.Height = 32;
            DataGridViewCheckBoxColumn check = new DataGridViewCheckBoxColumn();
            check.HeaderText = "";
            check.Name = "colCheck";
            check.Width = 34;
            check.SortMode = DataGridViewColumnSortMode.NotSortable;
            _dgvAch.Columns.Add(check);
            DataGridViewImageColumn icon = new DataGridViewImageColumn();
            icon.HeaderText = "";
            icon.Name = "colIcon";
            icon.Width = 34;
            icon.ImageLayout = DataGridViewImageCellLayout.Zoom;
            icon.SortMode = DataGridViewColumnSortMode.NotSortable;
            icon.DefaultCellStyle.NullValue = null;
            _dgvAch.Columns.Add(icon);
            _dgvAch.Columns.Add(GridColumn("API Name", "colApi", 170, true));
            _dgvAch.Columns.Add(GridColumn("Ad", "colName", 210, true));
            DataGridViewTextBoxColumn desc = GridColumn("Description", "colDesc", 300, true);
            desc.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _dgvAch.Columns.Add(desc);
            _dgvAch.Columns.Add(GridColumn("Unlock Time", "colTime", 130, true));
            _dgvAch.Columns.Add(GridColumn("Nadirlik", "colPercent", 80, true));
            _dgvAch.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0)
                    ToggleRow(e.RowIndex);
            };
            _dgvAch.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
            {
                if (e.ColumnIndex < 0 || _dgvAch.Columns[e.ColumnIndex].Name != "colPercent" || e.Value == null)
                    return;
                float value;
                if (float.TryParse(Convert.ToString(e.Value).TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    e.CellStyle.ForeColor = value < 5f ? _theme.Danger : (value < 20f ? _theme.Accent : _theme.TextMuted);
            };
            layout.Controls.Add(_dgvAch, 0, 2);

            return page;
        }

        private Panel BuildStatsPage()
        {
            Panel page = new Panel();
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            page.Controls.Add(layout);

            Label note = new Label();
            note.Text = "You can edit statistic values. Some statistics are limited by the game.";
            note.AutoSize = true;
            note.Margin = new Padding(0, 0, 0, 8);
            layout.Controls.Add(note, 0, 0);

            _dgvStats = new DataGridView();
            SetupGrid(_dgvStats);
            _dgvStats.SelectionMode = DataGridViewSelectionMode.CellSelect;
            _dgvStats.Columns.Add(GridColumn("Statistic", "colStatName", 230, true));
            _dgvStats.Columns.Add(GridColumn("API Name", "colStatApi", 240, true));
            _dgvStats.Columns.Add(GridColumn("Tur", "colStatType", 70, true));
            DataGridViewTextBoxColumn value = GridColumn("Value", "colStatValue", 160, false);
            value.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _dgvStats.Columns.Add(value);
            layout.Controls.Add(_dgvStats, 0, 1);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Fill;
            _btnRefreshStats = ToolButton("Yenile", delegate { LoadStatsForCurrent(); }, false);
            _btnApplyStats = ToolButton("Uygula", delegate { ApplyStats(); }, true);
            bar.Controls.Add(_btnRefreshStats);
            bar.Controls.Add(_btnApplyStats);
            layout.Controls.Add(bar, 0, 2);

            return page;
        }

        private Panel BuildBatchPage()
        {
            Panel page = new Panel();
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 5;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            TableLayoutPanel card = new TableLayoutPanel();
            card.Tag = "card";
            card.Dock = DockStyle.Fill;
            card.AutoSize = true;
            card.ColumnCount = 4;
            card.RowCount = 3;
            card.Padding = new Padding(14, 12, 14, 12);
            card.Margin = new Padding(0, 0, 0, 10);
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            card.Controls.Add(FieldLabel("Operation"), 0, 0);
            _cboBatchOp = new ComboBox();
            _cboBatchOp.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboBatchOp.Dock = DockStyle.Fill;
            _cboBatchOp.Items.Add("Unlock all achievements");
            _cboBatchOp.Items.Add("Lock all achievements");
            _cboBatchOp.Items.Add("Unlock missing only");
            _cboBatchOp.Items.Add("Update achievement counts");
            _cboBatchOp.SelectedIndex = 0;
            card.Controls.Add(_cboBatchOp, 1, 0);

            card.Controls.Add(FieldLabel("Source"), 2, 0);
            _cboBatchSource = new ComboBox();
            _cboBatchSource.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboBatchSource.Dock = DockStyle.Fill;
            _cboBatchSource.Items.Add("Filtered list");
            _cboBatchSource.Items.Add("Whole library");
            _cboBatchSource.Items.Add("Installed games");
            _cboBatchSource.Items.Add("With schema");
            _cboBatchSource.Items.Add("Selected games");
            _cboBatchSource.SelectedIndex = 0;
            card.Controls.Add(_cboBatchSource, 3, 0);

            card.Controls.Add(FieldLabel("Limit (0 = unlimited)"), 0, 1);
            _numBatchLimit = new NumericUpDown();
            _numBatchLimit.Maximum = 1000000;
            _numBatchLimit.Value = 0;
            _numBatchLimit.Dock = DockStyle.Fill;
            card.Controls.Add(_numBatchLimit, 1, 1);

            card.Controls.Add(FieldLabel("Delay (ms)"), 2, 1);
            _numBatchDelay = new NumericUpDown();
            _numBatchDelay.Maximum = 10000;
            _numBatchDelay.Increment = 25;
            _numBatchDelay.Value = 50;
            _numBatchDelay.Dock = DockStyle.Fill;
            card.Controls.Add(_numBatchDelay, 3, 1);

            Label warn = new Label();
            warn.Text = "Warning: this changes achievements/stats in many games and writes to Steam. Test with a small list first.";
            warn.AutoSize = true;
            warn.Font = _fontSmall;
            warn.Margin = new Padding(0, 10, 0, 0);
            card.Controls.Add(warn, 0, 2);
            card.SetColumnSpan(warn, 4);
            layout.Controls.Add(card, 0, 0);

            TableLayoutPanel progressRow = new TableLayoutPanel();
            progressRow.Dock = DockStyle.Fill;
            progressRow.AutoSize = true;
            progressRow.ColumnCount = 4;
            progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            progressRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _btnBatchStart = ToolButton("Başlat", delegate { StartBatch(); }, true);
            _btnBatchStop = ToolButton("Durdur", delegate { StopBatch(); }, false);
            _btnBatchStop.Enabled = false;
            _prgBatch = new ProgressBar();
            _prgBatch.Dock = DockStyle.Fill;
            _prgBatch.Height = 20;
            _lblBatchStatus = new Label();
            _lblBatchStatus.Text = "Ready.";
            _lblBatchStatus.AutoSize = true;
            _lblBatchStatus.Margin = new Padding(10, 5, 0, 0);
            progressRow.Controls.Add(_btnBatchStart, 0, 0);
            progressRow.Controls.Add(_btnBatchStop, 1, 0);
            progressRow.Controls.Add(_prgBatch, 2, 0);
            progressRow.Controls.Add(_lblBatchStatus, 3, 0);
            layout.Controls.Add(progressRow, 0, 1);

            _txtBatchLog = new TextBox();
            _txtBatchLog.Dock = DockStyle.Fill;
            _txtBatchLog.Multiline = true;
            _txtBatchLog.ReadOnly = true;
            _txtBatchLog.ScrollBars = ScrollBars.Vertical;
            _txtBatchLog.Font = new Font("Consolas", 8.5F);
            _txtBatchLog.Margin = new Padding(0, 10, 0, 0);
            layout.Controls.Add(_txtBatchLog, 0, 4);

            Label scheduledLabel = new Label();
            scheduledLabel.Text = "Scheduled operations (runs while the app is open):";
            scheduledLabel.AutoSize = true;
            scheduledLabel.Margin = new Padding(0, 8, 0, 4);
            layout.Controls.Add(scheduledLabel, 0, 2);

            TableLayoutPanel scheduledPanel = new TableLayoutPanel();
            scheduledPanel.Dock = DockStyle.Fill;
            scheduledPanel.ColumnCount = 2;
            scheduledPanel.RowCount = 1;
            scheduledPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scheduledPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            _lstScheduled = new ListBox();
            _lstScheduled.Dock = DockStyle.Fill;
            _lstScheduled.IntegralHeight = false;
            scheduledPanel.Controls.Add(_lstScheduled, 0, 0);
            FlowLayoutPanel scheduledButtons = new FlowLayoutPanel();
            scheduledButtons.Dock = DockStyle.Fill;
            scheduledButtons.FlowDirection = FlowDirection.TopDown;
            scheduledButtons.WrapContents = false;
            _btnRefreshScheduled = ToolButton("Yenile", delegate { RefreshScheduledList(); }, false);
            _btnCancelScheduled = ToolButton("Cancel", delegate { CancelScheduled(); }, false);
            scheduledButtons.Controls.Add(_btnRefreshScheduled);
            scheduledButtons.Controls.Add(_btnCancelScheduled);
            scheduledPanel.Controls.Add(scheduledButtons, 1, 0);
            layout.Controls.Add(scheduledPanel, 0, 3);

            return page;
        }

        private Panel BuildBackupPage()
        {
            Panel page = new Panel();
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 4;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
            page.Controls.Add(layout);

            Label note = new Label();
            note.Text = "Backups %APPDATA%\\ACHunter\\backups klasorunde saklanir.";
            note.AutoSize = true;
            note.Margin = new Padding(0, 0, 0, 8);
            layout.Controls.Add(note, 0, 0);

            _lstBackups = new ListBox();
            _lstBackups.Dock = DockStyle.Fill;
            _lstBackups.IntegralHeight = false;
            _lstBackups.BorderStyle = BorderStyle.FixedSingle;
            layout.Controls.Add(_lstBackups, 0, 1);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.WrapContents = true;
            buttons.Margin = new Padding(0, 10, 0, 10);
            _btnBackupNow = ToolButton("Back up", delegate { BackupNow(); }, true);
            _btnRestoreBackup = ToolButton("Restore", delegate { RestoreSelectedBackup(); }, false);
            _btnExport = ToolButton("Export...", delegate { ExportBackup(); }, false);
            _btnImport = ToolButton("Import...", delegate { ImportBackup(); }, false);
            _btnDeleteBackup = ToolButton("Delete", delegate { DeleteSelectedBackup(); }, false);
            _btnOpenBackupDir = ToolButton("Klasoru A\u00e7", delegate { OpenBackupFolder(); }, false);
            buttons.Controls.Add(_btnBackupNow);
            buttons.Controls.Add(_btnRestoreBackup);
            buttons.Controls.Add(_btnExport);
            buttons.Controls.Add(_btnImport);
            buttons.Controls.Add(_btnDeleteBackup);
            buttons.Controls.Add(_btnOpenBackupDir);
            layout.Controls.Add(buttons, 0, 2);

            _txtLog = new TextBox();
            _txtLog.Dock = DockStyle.Fill;
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.Font = new Font("Consolas", 8.5F);
            layout.Controls.Add(_txtLog, 0, 3);

            return page;
        }

        // =====================================================================
        //  Kucuk yardimcilar
        // =====================================================================
        private static Label FieldLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Margin = new Padding(0, 7, 8, 7);
            return l;
        }

        private Button ToolButton(string text, EventHandler handler, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.Padding = new Padding(6, 3, 6, 3);
            b.Margin = new Padding(0, 0, 8, 0);
            if (primary)
                b.Tag = "primary";
            b.Click += handler;
            return b;
        }

        private static void SetupGrid(DataGridView g)
        {
            g.Dock = DockStyle.Fill;
            g.Font = new Font("Segoe UI", 9F);
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.MultiSelect = true;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            g.Margin = new Padding(0);
            g.EditMode = DataGridViewEditMode.EditOnEnter;
            try
            {
                typeof(DataGridView).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(g, true, null);
            }
            catch { }
        }

        private static DataGridViewTextBoxColumn GridColumn(string header, string name, int width, bool readOnly)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = header;
            c.Name = name;
            c.Width = width;
            c.ReadOnly = readOnly;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            return c;
        }
    }
}
