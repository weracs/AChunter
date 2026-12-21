using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Achunter.Core.Apps;
using Achunter.Core.Backup;
using Achunter.Core.History;
using Achunter.Core.Schedule;
using Achunter.Core.Schema;
using Achunter.Core.Steam;
using Achunter.Core.Update;

namespace Achunter.Gui
{
    public sealed partial class MainForm : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        // =====================================================================
        //  Yasam dongusu
        // =====================================================================

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);

            try { SendMessage(_txtSearch.Handle, 0x1501, (IntPtr)1, "Oyun ara..."); }
            catch { }

            string backupDir = Path.Combine(_dataDir, "backups");
            try { _backups = new BackupManager(backupDir); }
            catch (Exception ex) { Log("Backup folder could not be created: " + ex.Message); }

            try { _history = new HistoryStore(Path.Combine(_dataDir, "history.json")); }
            catch (Exception ex) { Log("History could not be loaded: " + ex.Message); }

            try { _schedule = new ScheduleStore(Path.Combine(_dataDir, "schedule.json")); }
            catch (Exception ex) { Log("Schedule could not be loaded: " + ex.Message); }

            _scheduleTimer = new System.Windows.Forms.Timer();
            _scheduleTimer.Interval = 20000;
            _scheduleTimer.Tick += delegate { ProcessSchedule(); };
            _scheduleTimer.Start();
            RefreshScheduledList();

            SetupTray();

            if (string.IsNullOrEmpty(_steamPath))
                Log("Steam installation not found.");

            TryConnect();

            UseWaitCursor = true;
            try
            {
                await LoadLibraryAsync();
            }
            catch (Exception ex)
            {
                Log("Library yüklenemedi: " + ex.Message);
            }
            finally
            {
                UseWaitCursor = false;
            }

            if (_settings.LastAppId != 0)
            {
                GameEntry last;
                if (_byId.TryGetValue(_settings.LastAppId, out last))
                {
                    _loading = true;
                    try { _lstGames.SelectedItem = last; }
                    finally { _loading = false; }
                    OpenGame(last);
                }
            }

            if (_settings.Maximized)
                WindowState = FormWindowState.Maximized;

            UpdateUndoButton();
            RefreshBackups();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _closing = true;
            if (_scheduleTimer != null)
                _scheduleTimer.Stop();
            try
            {
                _settings.LastAppId = _current != null ? _current.AppId : 0;
                _settings.Filter = _filter;
                _settings.DarkTheme = _theme.IsDark;
                _settings.Maximized = WindowState == FormWindowState.Maximized;
                if (WindowState == FormWindowState.Normal)
                {
                    _settings.WindowWidth = ClientSize.Width;
                    _settings.WindowHeight = ClientSize.Height;
                }
                _settings.Save(_settingsPath);
                _names.Save();
                _counts.Save();
            }
            catch { }

            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
            StopIdle();
            ClearIconCache();

            if (_steam != null)
            {
                try { _steam.Dispose(); } catch { }
                _steam = null;
            }
            base.OnFormClosing(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && _settings != null && _settings.MinimizeToTray && _tray != null)
                Hide();
        }

        private void SetupTray()
        {
            if (_tray != null)
                return;
            _tray = new NotifyIcon();
            try { _tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { _tray.Icon = null; }
            if (_tray.Icon == null)
                _tray.Icon = SystemIcons.Application;
            _tray.Text = "ACHunter";
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Goster", null, delegate { RestoreFromTray(); });
            menu.Items.Add("Exit", null, delegate { Close(); });
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += delegate { RestoreFromTray(); };
            _tray.Visible = true;
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                _txtSearch.Focus();
                _txtSearch.SelectAll();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F5)
            {
                if (_current != null)
                    RefreshAchievementStates();
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.A && _dgvAch.ContainsFocus)
            {
                SetAllChecked(true);
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Space && _dgvAch.ContainsFocus)
            {
                foreach (DataGridViewRow row in _dgvAch.SelectedRows)
                {
                    bool v = row.Cells[0].Value != null && (bool)row.Cells[0].Value;
                    row.Cells[0].Value = !v;
                }
                e.SuppressKeyPress = true;
            }
        }

        // =====================================================================
        //  Steam baglantisi
        // =====================================================================

        private bool TryConnect()
        {
            if (_steam != null)
                return true;
            try
            {
                _steam = SteamConnection.Connect(_steamPath);
                _pump = _steam.CreateCallbackPump();
                SetSteamStatus(true, "Steam: connected");
                return true;
            }
            catch (Exception ex)
            {
                if (_steam != null)
                {
                    try { _steam.Dispose(); } catch { }
                    _steam = null;
                }
                _pump = null;
                SetSteamStatus(false, "Steam: not connected");
                Log("Steam connection failed: " + ex.Message);
                return false;
            }
        }

        private void Reconnect()
        {
            if (_steam != null)
            {
                try { _steam.Dispose(); } catch { }
                _steam = null;
                _pump = null;
            }
            if (TryConnect())
                Log("Steam'e yeniden baglandi.");
        }

        private void SetSteamStatus(bool connected, string text)
        {
            _lblSteamStatus.Text = text;
            _lblSteamStatus.ForeColor = connected ? _theme.Success : _theme.Danger;
        }

        // =====================================================================
        //  Kutuphane
        // =====================================================================

        private async void ReloadLibrary()
        {
            await LoadLibraryAsync();
        }

        private async Task LoadLibraryAsync()
        {
            if (string.IsNullOrEmpty(_steamPath))
                return;

            List<uint> owned = null;
            if (_steam != null)
            {
                UseWaitCursor = true;
                try
                {
                    owned = new List<uint>(_steam.ListOwnedApps());
                    Log(owned.Count + " sahip olunan uygulama bulundu.");
                }
                finally
                {
                    UseWaitCursor = false;
                }
            }

            List<uint> ownedIds = owned;
            List<GameEntry> loaded = await Task.Run(delegate { return AppCatalog.Load(_steamPath, ownedIds); });
            _games = loaded;
            _byId = new Dictionary<uint, GameEntry>();
            foreach (GameEntry g in _games)
                _byId[g.AppId] = g;

            foreach (GameEntry g in _games)
            {
                if (string.IsNullOrEmpty(g.Name))
                {
                    string name;
                    if (_names.TryGet(g.AppId, out name))
                        g.Name = name;
                }
                uint total, unlocked;
                if (_counts.TryGet(g.AppId, out total, out unlocked))
                {
                    g.AchTotal = total;
                    g.AchUnlocked = unlocked;
                    g.HasCounts = true;
                }
            }

            SortGames();
            RefreshGameList();
            _lblInfo.Text = _games.Count + " apps";
            UpdateDashboard();

            if (_steam != null && !_namesFetching)
            {
                _namesFetching = true;
                try { await FetchMissingNamesAsync(); }
                finally { _namesFetching = false; }
            }
        }

        private void SortGames()
        {
            _games.Sort(delegate(GameEntry a, GameEntry b)
            {
                if (a.Installed != b.Installed)
                    return a.Installed ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
            });
        }

        /// <summary>Adi bilinmeyen uygulamalarin adlarini Steam'den parca parca alir (UI'yi kilitlemeden).</summary>
        private async Task FetchMissingNamesAsync()
        {
            List<uint> missing = new List<uint>();
            HashSet<uint> seen = new HashSet<uint>();
            foreach (GameEntry g in _games)
            {
                if (string.IsNullOrEmpty(g.Name) && seen.Add(g.AppId))
                    missing.Add(g.AppId);
            }
            if (missing.Count == 0)
                return;

            const int chunk = 48;
            int fetched = 0;
            for (int i = 0; i < missing.Count && !_closing; i += chunk)
            {
                int end = Math.Min(i + chunk, missing.Count);
                for (int j = i; j < end; j++)
                {
                    string name = _steam.GetAppName(missing[j]);
                    if (!string.IsNullOrEmpty(name))
                    {
                        _names.Set(missing[j], name);
                        GameEntry g;
                        if (_byId.TryGetValue(missing[j], out g))
                            g.Name = name;
                        fetched++;
                    }
                }
                if (i % (chunk * 16) == 0)
                {
                    _names.Save();
                    _lstGames.Refresh();
                }
                await Task.Delay(1);
            }
            _names.Save();
            _lstGames.Refresh();
            Log(fetched + " app names fetched from Steam.");
        }

        private void RefreshGameList()
        {
            if (_games == null || _lstGames == null)
                return;
            string filter = _txtSearch.Text.Trim();
            List<object> items = new List<object>(_games.Count);
            foreach (GameEntry g in _games)
            {
                if (_filter == "installed" && !g.Installed)
                    continue;
                if (_filter == "schema" && !g.HasSchema)
                    continue;
                if (filter.Length > 0)
                {
                    bool match = (g.DisplayName ?? "").IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                                 g.AppId.ToString(CultureInfo.InvariantCulture).IndexOf(filter, StringComparison.Ordinal) >= 0;
                    if (!match)
                        continue;
                }
                items.Add(g);
            }

            _loading = true;
            try
            {
                _lstGames.BeginUpdate();
                _lstGames.Items.Clear();
                _lstGames.Items.AddRange(items.ToArray());
                _lstGames.EndUpdate();
            }
            finally
            {
                _loading = false;
            }
            if (_lblLibraryCount != null)
                _lblLibraryCount.Text = _lstGames.Items.Count + " / " + _games.Count;
        }

        private void UpdateFilterButtons()
        {
            Button[] buttons = { _btnFilterAll, _btnFilterInstalled, _btnFilterSchema };
            foreach (Button b in buttons)
            {
                if (b == null)
                    continue;
                bool active = (string)b.Tag == _filter;
                b.BackColor = active ? _theme.Accent : _theme.Surface;
                b.ForeColor = active ? _theme.AccentText : _theme.Text;
                b.Font = active ? _fontBold : _fontBase;
            }
        }

        private void DrawGameItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstGames.Items.Count)
                return;
            GameEntry g = (GameEntry)_lstGames.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color background = selected ? _theme.Selection : _theme.Surface;

            using (SolidBrush brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, e.Bounds);

            Color stripe = g.Installed ? _theme.Success : (g.HasSchema ? _theme.Accent : (g.Owned ? _theme.TextMuted : Color.Transparent));
            if (stripe != Color.Transparent)
            {
                using (SolidBrush sb = new SolidBrush(stripe))
                    e.Graphics.FillRectangle(sb, e.Bounds.X, e.Bounds.Y + 10, 3, e.Bounds.Height - 20);
            }

            int right = e.Bounds.Right;
            if (g.HasCounts && g.AchTotal > 0)
            {
                string counts = g.AchUnlocked + "/" + g.AchTotal;
                Rectangle countRect = new Rectangle(right - 150, e.Bounds.Y, 60, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, counts, _fontSmall, countRect,
                    selected ? Color.White : _theme.TextMuted,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            string name = g.DisplayName;
            Rectangle nameRect = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 160, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, name, _fontList, nameRect,
                selected ? Color.White : _theme.Text,
                TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string id = g.AppId.ToString(CultureInfo.InvariantCulture);
            Rectangle idRect = new Rectangle(right - 86, e.Bounds.Y, 74, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, id, _fontSmall, idRect,
                selected ? Color.White : _theme.TextMuted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            using (Pen pen = new Pen(_theme.Border))
                e.Graphics.DrawLine(pen, e.Bounds.X + 8, e.Bounds.Bottom - 1, e.Bounds.Right - 8, e.Bounds.Bottom - 1);
        }

        private string GameName(uint appId)
        {
            GameEntry g;
            if (_byId.TryGetValue(appId, out g))
                return g.DisplayName;
            return "App " + appId;
        }

        private void OnGameSelected()
        {
            if (_loading || _batchRunning)
                return;
            int count = _lstGames.SelectedItems.Count;
            if (count == 1)
            {
                GameEntry g = _lstGames.SelectedItem as GameEntry;
                if (g != null)
                    OpenGame(g);
            }
            else if (count > 1)
            {
                _lblGameTitle.Text = count + " oyun secili";
                _lblGameSub.Text = "Toplu İşlem sekmesinde \"Seçilen oyunlar\" kaynagini kullanabilirsin.";
            }
        }

        // =====================================================================
        //  Oyun acma / basarimlar
        // =====================================================================

        private void OpenGame(GameEntry game)
        {
            if (game == null)
                return;
            if (!TryConnect())
            {
                MessageBox.Show(this, "Steam istemcisine bağlanılamadı.\nSteam'in açık ve oturumun açılmış olması gerekir.",
                    "ACHunter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _current = game;
            _iconGeneration++;
            _lblGameTitle.Text = game.DisplayName;
            _lblGameSub.Text = "Loading...";
            Application.DoEvents();

            _schema = null;
            try { _schema = GameSchema.Load(_steamPath, game.AppId, _language); }
            catch (Exception ex) { Log("Schema could not be read: " + ex.Message); }

            UseWaitCursor = true;
            _dgvAch.Enabled = false;
            try
            {
                bool loaded = _steam.LoadApp(game.AppId, 800);
                LoadGameAchievements(loaded);
                LoadStatsForCurrent();
            }
            catch (Exception ex)
            {
                Log("Game could not be opened: " + ex.Message);
            }
            finally
            {
                UseWaitCursor = false;
                _dgvAch.Enabled = true;
            }
            UpdateUndoButton();
            if (_chkIdle.Checked)
                ToggleIdle();
        }

        private void LoadGameAchievements(bool loaded)
        {
            _achList = new List<AchievementDef>();
            _achStates = new Dictionary<string, AchState>();
            ClearIconCache();
            if (_current == null || _steam == null)
            {
                RebuildAchievementGrid();
                return;
            }

            uint appId = _current.AppId;
            if (_schema != null && _schema.Achievements.Count > 0)
            {
                foreach (AchievementDef a in _schema.Achievements)
                {
                    _achList.Add(a);
                    bool achieved;
                    uint time;
                    AchState state = new AchState();
                    if (_steam.Stats.GetAchievement(appId, a.ApiName, out achieved, out time))
                    {
                        state.Achieved = achieved;
                        state.UnlockTime = time;
                    }
                    _achStates[a.ApiName] = state;
                }
            }
            else
            {
                uint count = _steam.Stats.GetNumAchievements(appId);
                for (uint k = 0; k < count; k++)
                {
                    string name = _steam.Stats.GetAchievementName(appId, k);
                    if (string.IsNullOrEmpty(name))
                        continue;
                    AchievementDef a = new AchievementDef();
                    a.ApiName = name;
                    a.DisplayName = name;
                    a.Description = "";
                    a.Order = (int)k;
                    _achList.Add(a);
                    bool achieved;
                    uint time;
                    AchState state = new AchState();
                    if (_steam.Stats.GetAchievement(appId, name, out achieved, out time))
                    {
                        state.Achieved = achieved;
                        state.UnlockTime = time;
                    }
                    _achStates[name] = state;
                }
                if (count == 0 && !loaded)
                    _lblGameSub.Text += "  -  Steam verisi yuklenemedi";
            }

            LoadRarity(appId);
            RebuildAchievementGrid();
            UpdateGameCounts(appId, (uint)_achList.Count, CountAchieved());
            _lblGameSub.Text = "AppID " + appId + "  -  " + CountAchieved() + "/" + _achList.Count + " achievements unlocked";
        }

        private void LoadRarity(uint appId)
        {
            try
            {
                _steam.Stats.RequestGlobalAchievementPercentages(appId);
            }
            catch { }

            // Callback gelmese bile yuzdeler yerel onbellekten okunabilir.
            try
            {
                foreach (AchievementDef a in _achList)
                {
                    AchState state;
                    if (!_achStates.TryGetValue(a.ApiName, out state))
                        continue;
                    float percent;
                    if (_steam.Stats.GetAchievementAchievedPercent(appId, a.ApiName, out percent))
                    {
                        state.Percent = percent;
                        state.HasPercent = true;
                    }
                }
            }
            catch { }
        }

        private uint CountAchieved()
        {
            uint count = 0;
            foreach (AchState state in _achStates.Values)
            {
                if (state.Achieved)
                    count++;
            }
            return count;
        }

        private void RebuildAchievementGrid()
        {
            if (_dgvAch == null)
                return;
            string search = _txtAchSearch == null ? "" : _txtAchSearch.Text.Trim();
            List<AchievementDef> list = new List<AchievementDef>();
            foreach (AchievementDef a in _achList)
            {
                if (search.Length > 0 &&
                    (a.ApiName ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (a.DisplayName ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                list.Add(a);
            }

            int sort = _cboAchSort == null ? 0 : _cboAchSort.SelectedIndex;
            if (sort == 1)
                list.Sort(delegate(AchievementDef x, AchievementDef y) { return IsAchieved(x.ApiName).CompareTo(IsAchieved(y.ApiName)); });
            else if (sort == 2)
                list.Sort(delegate(AchievementDef x, AchievementDef y) { return string.Compare(x.DisplayName, y.DisplayName, StringComparison.CurrentCultureIgnoreCase); });
            else if (sort == 3)
                list.Sort(delegate(AchievementDef x, AchievementDef y) { return PercentOf(y.ApiName).CompareTo(PercentOf(x.ApiName)); });

            _dgvAch.Rows.Clear();
            uint appId = _current == null ? 0 : _current.AppId;
            bool iconsMissing = false;
            foreach (AchievementDef a in list)
            {
                AchState state;
                if (!_achStates.TryGetValue(a.ApiName, out state))
                    state = new AchState();
                Image icon;
                _iconCache.TryGetValue(appId + "/" + a.ApiName, out icon);
                if (icon == null && !string.IsNullOrEmpty(a.IconHash))
                    iconsMissing = true;
                string percent = state.HasPercent
                    ? state.Percent.ToString("0.0", CultureInfo.InvariantCulture) + "%"
                    : "";
                int i = _dgvAch.Rows.Add(state.Achieved, icon, a.ApiName, a.DisplayName, a.Description,
                    FormatTime(state.Achieved, state.UnlockTime), percent);
                _dgvAch.Rows[i].Tag = a;
            }
            _chkSelectAll.Checked = false;
            if (iconsMissing)
                LoadIconsAsync(appId, _iconGeneration);
        }

        /// <summary>Ikonlar disktan/Steam CDN'inden arka planda tek tek yuklenir.</summary>
        private async void LoadIconsAsync(uint appId, int generation)
        {
            List<AchievementDef> snapshot = new List<AchievementDef>(_achList);
            foreach (AchievementDef a in snapshot)
            {
                if (generation != _iconGeneration || _current == null || _current.AppId != appId)
                    return;
                string cacheKey = appId + "/" + a.ApiName;
                if (_iconCache.ContainsKey(cacheKey) || string.IsNullOrEmpty(a.IconHash))
                    continue;
                Image icon = LoadIconImage(appId, a.IconHash);
                if (icon != null)
                {
                    _iconCache[cacheKey] = icon;
                    foreach (DataGridViewRow row in _dgvAch.Rows)
                    {
                        AchievementDef rowDef = row.Tag as AchievementDef;
                        if (rowDef != null && rowDef.ApiName == a.ApiName)
                        {
                            row.Cells[1].Value = icon;
                            break;
                        }
                    }
                }
                await Task.Delay(1);
            }
        }

        private bool IsAchieved(string api)
        {
            AchState state;
            return _achStates.TryGetValue(api, out state) && state.Achieved;
        }

        private float PercentOf(string api)
        {
            AchState state;
            return _achStates.TryGetValue(api, out state) && state.HasPercent ? state.Percent : -1f;
        }

        /// <summary>Ikonu once yerel onbellekten, yoksa Steam CDN'inden alir (24x24).</summary>
        private Image LoadIconImage(uint appId, string hash)
        {
            if (appId == 0 || string.IsNullOrEmpty(hash))
                return null;
            try
            {
                string dir = Path.Combine(_dataDir, "icons", appId.ToString());
                string file = Path.Combine(dir, hash);
                if (!File.Exists(file))
                {
                    Directory.CreateDirectory(dir);
                    string url = "https://cdn.akamai.steamstatic.com/steamcommunity/public/images/apps/" +
                                 appId + "/" + hash;
                    System.Net.HttpWebRequest request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                    request.Timeout = 5000;
                    request.ReadWriteTimeout = 5000;
                    request.UserAgent = "ACHunter/1.0";
                    using (System.Net.HttpWebResponse response = (System.Net.HttpWebResponse)request.GetResponse())
                    using (Stream stream = response.GetResponseStream())
                    using (FileStream output = File.Create(file))
                        stream.CopyTo(output);
                }
                using (FileStream fs = File.OpenRead(file))
                using (Image source = Image.FromStream(fs))
                    return new Bitmap(source, new Size(24, 24));
            }
            catch
            {
                return null;
            }
        }

        private void ClearIconCache()
        {
            foreach (Image image in _iconCache.Values)
            {
                try { image.Dispose(); } catch { }
            }
            _iconCache.Clear();
        }

        private void UpdateGameCounts(uint appId, uint total, uint unlocked)
        {
            _counts.Set(appId, total, unlocked);
            GameEntry g;
            if (_byId.TryGetValue(appId, out g))
            {
                g.AchTotal = total;
                g.AchUnlocked = unlocked;
                g.HasCounts = true;
            }
            _lstGames.Refresh();
        }

        private static string FormatTime(bool achieved, uint unlockTime)
        {
            if (!achieved || unlockTime == 0)
                return "";
            return DateTimeOffset.FromUnixTimeSeconds(unlockTime).LocalDateTime.ToString("yyyy-MM-dd HH:mm");
        }

        private void RefreshAchievementStates()
        {
            if (_current == null || _steam == null)
                return;
            UseWaitCursor = true;
            try
            {
                foreach (AchievementDef a in _achList)
                {
                    bool achieved;
                    uint time;
                    if (!_steam.Stats.GetAchievement(_current.AppId, a.ApiName, out achieved, out time))
                        continue;
                    AchState state;
                    if (!_achStates.TryGetValue(a.ApiName, out state))
                    {
                        state = new AchState();
                        _achStates[a.ApiName] = state;
                    }
                    state.Achieved = achieved;
                    state.UnlockTime = time;
                }
            }
            finally
            {
                UseWaitCursor = false;
            }
            RebuildAchievementGrid();
            UpdateGameCounts(_current.AppId, (uint)_achList.Count, CountAchieved());
            _lblGameSub.Text = "AppID " + _current.AppId + "  -  " + CountAchieved() + "/" + _achList.Count + " achievements unlocked";
        }

        private void SetAllChecked(bool value)
        {
            foreach (DataGridViewRow row in _dgvAch.Rows)
                row.Cells[0].Value = value;
        }

        private void ToggleRow(int index)
        {
            if (index < 0 || index >= _dgvAch.Rows.Count)
                return;
            DataGridViewRow row = _dgvAch.Rows[index];
            bool current = row.Cells[0].Value != null && (bool)row.Cells[0].Value;
            row.Cells[0].Value = !current;
        }

        private void ApplyAchievements(bool achieved, bool all)
        {
            if (_current == null || _steam == null)
                return;
            List<string> names = new List<string>();
            foreach (DataGridViewRow row in _dgvAch.Rows)
            {
                bool selected = row.Cells[0].Value != null && (bool)row.Cells[0].Value;
                if (!all && !selected)
                    continue;
                string api = Convert.ToString(row.Cells[2].Value);
                if (!string.IsNullOrEmpty(api))
                    names.Add(api);
            }
            if (names.Count == 0)
                return;

            if (MessageBox.Show(this, names.Count + " basarim " + (achieved ? "acilacak" : "kapatilacak") + ". Emin misiniz?",
                "ACHunter", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            RecordHistory((achieved ? "Achievements unlocked" : "Achievements locked") + " (" + names.Count + ")", names, false);

            UseWaitCursor = true;
            int changed = 0;
            try
            {
                foreach (string name in names)
                {
                    bool ok = achieved
                        ? _steam.Stats.SetAchievement(_current.AppId, name)
                        : _steam.Stats.ClearAchievement(_current.AppId, name);
                    if (ok)
                        changed++;
                }
                bool stored = _steam.Stats.StoreStats(_current.AppId);
                if (_pump != null)
                    _pump.PumpFor(300);
                Log(changed + " basarim " + (achieved ? "acildi" : "kapatildi") + ", kayit: " + stored);
            }
            finally
            {
                UseWaitCursor = false;
            }
            RefreshAchievementStates();
        }

        // =====================================================================
        //  Istatistikler
        // =====================================================================

        private void LoadStatsForCurrent()
        {
            _dgvStats.Rows.Clear();
            if (_current == null || _steam == null || _schema == null)
                return;
            UseWaitCursor = true;
            try
            {
                foreach (StatDef s in _schema.Stats)
                {
                    string value = "?";
                    if (s.IsFloat)
                    {
                        float v;
                        if (_steam.Stats.GetStatFloat(_current.AppId, s.ApiName, out v))
                            value = v.ToString(CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        int v;
                        if (_steam.Stats.GetStatInt(_current.AppId, s.ApiName, out v))
                            value = v.ToString(CultureInfo.InvariantCulture);
                    }
                    int i = _dgvStats.Rows.Add(s.DisplayName, s.ApiName, s.IsFloat ? "float" : "int", value);
                    _dgvStats.Rows[i].Tag = s;
                }
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void ApplyStats()
        {
            if (_current == null || _steam == null)
                return;
            RecordHistory("Statistics updated", null, true);
            UseWaitCursor = true;
            int applied = 0;
            try
            {
                foreach (DataGridViewRow row in _dgvStats.Rows)
                {
                    StatDef s = row.Tag as StatDef;
                    if (s == null)
                        continue;
                    string text = Convert.ToString(row.Cells[3].Value, CultureInfo.InvariantCulture);
                    if (string.IsNullOrEmpty(text) || text == "?")
                        continue;
                    if (s.IsFloat)
                    {
                        float v;
                        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                            continue;
                        if (_steam.Stats.SetStatFloat(_current.AppId, s.ApiName, v))
                            applied++;
                    }
                    else
                    {
                        int v;
                        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                            continue;
                        if (_steam.Stats.SetStatInt(_current.AppId, s.ApiName, v))
                            applied++;
                    }
                }
                bool stored = _steam.Stats.StoreStats(_current.AppId);
                if (_pump != null)
                    _pump.PumpFor(300);
                Log(applied + " stats applied, stored: " + stored);
            }
            finally
            {
                UseWaitCursor = false;
            }
            LoadStatsForCurrent();
        }

        // =====================================================================
        //  Toplu islem
        // =====================================================================

        private void StartBatch()
        {
            if (_batchRunning)
                return;
            if (!TryConnect())
            {
                MessageBox.Show(this, "Steam istemcisine baglanilamadi.", "ACHunter",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            List<uint> ids = GetBatchSourceIds();
            if (ids.Count == 0)
            {
                MessageBox.Show(this, "Kaynak listede uygulama yok.", "ACHunter",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int limit = (int)_numBatchLimit.Value;
            if (limit > 0 && ids.Count > limit)
                ids = ids.GetRange(0, limit);
            int opIndex = _cboBatchOp.SelectedIndex;
            int delay = (int)_numBatchDelay.Value;

            if (MessageBox.Show(this,
                ids.Count + " uygulama uzerinde \"" + _cboBatchOp.SelectedItem + "\" calistirilacak.\nDevam edilsin mi?",
                "ACHunter", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            _batchRunning = true;
            _batchStop = false;
            SetBatchMode(true);
            _btnBatchStart.Enabled = false;
            _btnBatchStop.Enabled = true;
            _prgBatch.Minimum = 0;
            _prgBatch.Maximum = ids.Count;
            _prgBatch.Value = 0;
            _txtBatchLog.Clear();
            BatchLog("Started: " + ids.Count + " uygulama - " + _cboBatchOp.SelectedItem);

            try
            {
                RunBatch(ids, opIndex, delay);
            }
            catch (Exception ex)
            {
                BatchLog("Hata: " + ex.Message);
            }
            finally
            {
                _batchRunning = false;
                SetBatchMode(false);
                _btnBatchStart.Enabled = true;
                _btnBatchStop.Enabled = false;
                try
                {
                    if (_tray != null)
                        _tray.ShowBalloonTip(3000, "ACHunter",
                            _batchStop ? "Batch stopped." : "Batch completed.",
                            ToolTipIcon.Info);
                    System.Media.SystemSounds.Asterisk.Play();
                }
                catch { }
                _counts.Save();
                BatchLog(_batchStop ? "Durduruldu." : "Tamamlandi.");
                _lblBatchStatus.Text = _batchStop ? "Durduruldu." : "Tamamlandi.";
                if (_current != null)
                    RefreshAchievementStates();
            }
        }

        private void StopBatch()
        {
            _batchStop = true;
            BatchLog("Durdurma istegi...");
        }

        /// <summary>Toplu islem sirasinda cakisan arayuz eylemlerini kapatir.</summary>
        private void SetBatchMode(bool on)
        {
            foreach (Control c in new Control[]
            {
                _btnUnlockAll, _btnLockAll, _btnUnlockSel, _btnLockSel, _btnRefreshAch,
                _dgvAch, _lstGames, _cboBatchOp, _cboBatchSource, _numBatchDelay, _numBatchLimit,
                _btnRefreshStats, _btnApplyStats, _btnBackupNow, _btnRestoreBackup, _btnImport
            })
            {
                if (c != null)
                    c.Enabled = !on;
            }
        }

        private List<uint> GetBatchSourceIds()
        {
            List<uint> ids = new List<uint>();
            switch (_cboBatchSource.SelectedIndex)
            {
                case 1:
                    foreach (GameEntry g in _games) ids.Add(g.AppId);
                    break;
                case 2:
                    foreach (GameEntry g in _games) if (g.Installed) ids.Add(g.AppId);
                    break;
                case 3:
                    foreach (GameEntry g in _games) if (g.HasSchema) ids.Add(g.AppId);
                    break;
                case 4:
                    foreach (object item in _lstGames.SelectedItems)
                    {
                        GameEntry g = item as GameEntry;
                        if (g != null) ids.Add(g.AppId);
                    }
                    break;
                default:
                    foreach (object item in _lstGames.Items)
                    {
                        GameEntry g = item as GameEntry;
                        if (g != null) ids.Add(g.AppId);
                    }
                    break;
            }
            HashSet<uint> seen = new HashSet<uint>();
            List<uint> unique = new List<uint>(ids.Count);
            foreach (uint id in ids)
            {
                if (id != 0 && seen.Add(id))
                    unique.Add(id);
            }
            return unique;
        }

        private void RunBatch(List<uint> ids, int opIndex, int delayMs)
        {
            const int chunkSize = 16;
            int processed = 0;
            int changedTotal = 0;
            int gamesTouched = 0;

            for (int i = 0; i < ids.Count && !_batchStop; i += chunkSize)
            {
                int end = Math.Min(i + chunkSize, ids.Count);
                HashSet<uint> pending = new HashSet<uint>();
                List<uint> chunk = new List<uint>();
                for (int j = i; j < end; j++)
                {
                    uint id = ids[j];
                    chunk.Add(id);
                    if (_steam.Stats.RequestCurrentStats(id))
                        pending.Add(id);
                }

                HashSet<uint> answered = WaitForStats(pending, 1000);
                if (answered.Count < pending.Count)
                {
                    // Yanit vermeyenlere kisa bir ek sans: hizli ama kayipsiz
                    HashSet<uint> retry = new HashSet<uint>(pending);
                    retry.ExceptWith(answered);
                    foreach (uint id in retry)
                        _steam.Stats.RequestCurrentStats(id);
                    answered.UnionWith(WaitForStats(retry, 700));
                }

                foreach (uint id in chunk)
                {
                    processed++;
                    if (processed <= _prgBatch.Maximum)
                        _prgBatch.Value = processed;
                    if (!answered.Contains(id))
                        continue;

                    if (opIndex == 3)
                    {
                        uint total = _steam.Stats.GetNumAchievements(id);
                        uint unlocked = 0;
                        if (total > 0)
                        {
                            if (_steam.Stats.Has("GetNumAchievedAchievements"))
                                unlocked = _steam.Stats.GetNumAchievedAchievements(id);
                            else
                                unlocked = CountAchievedByApi(id, total);
                        }
                        UpdateGameCounts(id, total, unlocked);
                    }
                    else
                    {
                        int changed = ProcessBatchGame(id, opIndex);
                        if (changed > 0)
                        {
                            changedTotal += changed;
                            gamesTouched++;
                            BatchLog("  " + GameName(id) + ": " + changed + " basarim");
                        }
                    }

                    if (processed % 10 == 0)
                    {
                        _lblBatchStatus.Text = processed + " / " + ids.Count + "  -  " + changedTotal + " basarim";
                        Application.DoEvents();
                    }
                    if (processed % 200 == 0)
                        _counts.Save();
                }

                Application.DoEvents();
                if (delayMs > 0)
                {
                    DateTime until = DateTime.UtcNow.AddMilliseconds(delayMs);
                    while (DateTime.UtcNow < until && !_batchStop)
                    {
                        Application.DoEvents();
                        Thread.Sleep(5);
                    }
                }
            }
            BatchLog("Ozet: " + gamesTouched + " oyun, " + changedTotal + " basarim degistirildi.");
        }

        private uint CountAchievedByApi(uint appId, uint total)
        {
            uint count = 0;
            for (uint i = 0; i < total; i++)
            {
                string name = _steam.Stats.GetAchievementName(appId, i);
                if (string.IsNullOrEmpty(name))
                    continue;
                bool achieved;
                uint time;
                if (_steam.Stats.GetAchievement(appId, name, out achieved, out time) && achieved)
                    count++;
            }
            return count;
        }

        private HashSet<uint> WaitForStats(HashSet<uint> pending, int noProgressMs)
        {
            HashSet<uint> answered = new HashSet<uint>();
            HashSet<uint> waiting = new HashSet<uint>(pending);
            DateTime last = DateTime.UtcNow;
            while (waiting.Count > 0 && (DateTime.UtcNow - last).TotalMilliseconds < noProgressMs && !_batchStop)
            {
                _steam.RunFrame();
                uint id;
                int result;
                while (_pump.TryGetUserStatsReceived(out id, out result))
                {
                    if (waiting.Remove(id))
                    {
                        answered.Add(id);
                        last = DateTime.UtcNow;
                    }
                }
                Application.DoEvents();
                Thread.Sleep(5);
            }
            return answered;
        }

        private int ProcessBatchGame(uint appId, int opIndex)
        {
            uint count = _steam.Stats.GetNumAchievements(appId);
            if (count == 0)
                return 0;
            int changed = 0;
            for (uint i = 0; i < count; i++)
            {
                string name = _steam.Stats.GetAchievementName(appId, i);
                if (string.IsNullOrEmpty(name))
                    continue;

                if (opIndex == 0)
                {
                    if (_steam.Stats.SetAchievement(appId, name))
                        changed++;
                }
                else if (opIndex == 1)
                {
                    if (_steam.Stats.ClearAchievement(appId, name))
                        changed++;
                }
                else
                {
                    bool achieved;
                    uint unlockTime;
                    if (!_steam.Stats.GetAchievement(appId, name, out achieved, out unlockTime))
                        continue;
                    if (!achieved && _steam.Stats.SetAchievement(appId, name))
                        changed++;
                }
            }
            if (changed > 0)
                _steam.Stats.StoreStats(appId);
            return changed;
        }

        // =====================================================================
        //  Yedekleme
        // =====================================================================

        private AppProgress CaptureProgress()
        {
            AppProgress p = new AppProgress();
            if (_current != null)
            {
                p.AppId = _current.AppId;
                p.GameName = _current.DisplayName;
            }
            foreach (DataGridViewRow row in _dgvAch.Rows)
            {
                string api = Convert.ToString(row.Cells[2].Value);
                if (string.IsNullOrEmpty(api))
                    continue;
                AchievementSnapshot snap = new AchievementSnapshot();
                snap.Name = api;
                snap.Achieved = row.Cells[0].Value != null && (bool)row.Cells[0].Value;
                string timeText = Convert.ToString(row.Cells[5].Value);
                DateTime parsed;
                if (!string.IsNullOrEmpty(timeText) && DateTime.TryParse(timeText, out parsed))
                    snap.UnlockTime = unchecked((uint)new DateTimeOffset(parsed).ToUnixTimeSeconds());
                p.Achievements.Add(snap);
            }
            foreach (DataGridViewRow row in _dgvStats.Rows)
            {
                StatDef s = row.Tag as StatDef;
                if (s == null)
                    continue;
                StatSnapshot snap = new StatSnapshot();
                snap.Name = s.ApiName;
                snap.Type = s.IsFloat ? "float" : "int";
                snap.Value = Convert.ToString(row.Cells[3].Value, CultureInfo.InvariantCulture);
                p.Stats.Add(snap);
            }
            return p;
        }

        private void BackupNow()
        {
            if (_current == null || _backups == null)
            {
                Log("Yedek almak icin once bir oyun acin.");
                return;
            }
            try
            {
                string path = _backups.Save(CaptureProgress());
                Log("Backup created: " + path);
                RefreshBackups();
            }
            catch (Exception ex)
            {
                Log("Yedek alinamadi: " + ex.Message);
            }
        }

        private void RestoreSelectedBackup()
        {
            BackupEntry entry = _lstBackups.SelectedItem as BackupEntry;
            if (entry == null)
            {
                Log("Select a backup first.");
                return;
            }
            try { ApplyProgress(_backups.Load(entry.Path)); }
            catch (Exception ex) { Log("Yedek yuklenemedi: " + ex.Message); }
        }

        private void ExportBackup()
        {
            if (_current == null || _backups == null)
            {
                Log("Disari aktarmak icin once bir oyun acin.");
                return;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "ACHunter yedek|*" + BackupManager.FileExtension + "|Tum dosyalar|*.*";
                dlg.FileName = _current.AppId + "-" + BackupManager.Sanitize(_current.DisplayName) + BackupManager.FileExtension;
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    _backups.SaveTo(CaptureProgress(), dlg.FileName);
                    Log("Disari aktarildi: " + dlg.FileName);
                }
                catch (Exception ex) { Log("Export error: " + ex.Message); }
            }
        }

        private void ImportBackup()
        {
            if (_backups == null)
                return;
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Filter = "ACHunter yedek|*" + BackupManager.FileExtension + "|JSON|*.json|Tum dosyalar|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;
                try { ApplyProgress(_backups.Load(dlg.FileName)); }
                catch (Exception ex) { Log("Import error: " + ex.Message); }
            }
        }

        private void DeleteSelectedBackup()
        {
            BackupEntry entry = _lstBackups.SelectedItem as BackupEntry;
            if (entry == null || _backups == null)
                return;
            if (MessageBox.Show(this, "Bu yedek silinsin mi?\n" + entry.Title, "ACHunter",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                _backups.Delete(entry.Path);
                Log("Yedek silindi: " + entry.Title);
                RefreshBackups();
            }
            catch (Exception ex) { Log("Yedek silinemedi: " + ex.Message); }
        }

        private void OpenBackupFolder()
        {
            if (_backups == null)
                return;
            try { Process.Start("explorer.exe", "\"" + _backups.BackupDirectory + "\""); }
            catch (Exception ex) { Log("Folder could not be opened: " + ex.Message); }
        }

        private void RefreshBackups()
        {
            if (_backups == null || _lstBackups == null)
                return;
            _lstBackups.BeginUpdate();
            _lstBackups.Items.Clear();
            foreach (BackupEntry e in _backups.List())
                _lstBackups.Items.Add(e);
            _lstBackups.EndUpdate();
        }

        private void ToggleIdle()
        {
            StopIdle();
            if (!_chkIdle.Checked || _current == null)
            {
                Log("Idle modu kapatildi.");
                return;
            }
            try
            {
                string cli = Path.Combine(Application.StartupPath, "achunter-cli.exe");
                if (!File.Exists(cli))
                    throw new FileNotFoundException("achunter-cli.exe bulunamadi");
                System.Diagnostics.ProcessStartInfo info = new System.Diagnostics.ProcessStartInfo();
                info.FileName = cli;
                info.Arguments = "idle " + _current.AppId;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.EnvironmentVariables["SteamAppId"] = _current.AppId.ToString(CultureInfo.InvariantCulture);
                _idleProcess = System.Diagnostics.Process.Start(info);
                Log("Idle baslatildi: " + _current.DisplayName);
            }
            catch (Exception ex)
            {
                _chkIdle.Checked = false;
                Log("Idle baslatilamadi: " + ex.Message);
            }
        }

        private void StopIdle()
        {
            if (_idleProcess == null)
                return;
            try { if (!_idleProcess.HasExited) _idleProcess.Kill(); } catch { }
            _idleProcess = null;
        }

        private void ApplyProgress(AppProgress p)
        {
            if (_current == null || _steam == null)
            {
                Log("Open a game first.");
                return;
            }
            if (p.AppId != _current.AppId &&
                MessageBox.Show(this, "Bu yedek farkli bir oyuna ait (" + p.AppId + "). Yine de mevcut oyuna uygulansin mi?",
                    "ACHunter", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            RecordHistory("Yedek geri yuklendi", new List<string>(_achStates.Keys), true);
            UseWaitCursor = true;
            try
            {
                int achCount = 0;
                foreach (AchievementSnapshot a in p.Achievements)
                {
                    bool ok = a.Achieved
                        ? _steam.Stats.SetAchievement(_current.AppId, a.Name)
                        : _steam.Stats.ClearAchievement(_current.AppId, a.Name);
                    if (ok)
                        achCount++;
                }
                int statCount = 0;
                foreach (StatSnapshot s in p.Stats)
                {
                    string type = s.Type ?? "";
                    string value = s.Value ?? "";
                    if (value.Length == 0 || value == "?")
                        continue;
                    if (string.Equals(type, "float", StringComparison.OrdinalIgnoreCase))
                    {
                        float v;
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) &&
                            _steam.Stats.SetStatFloat(_current.AppId, s.Name, v))
                            statCount++;
                    }
                    else
                    {
                        int v;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) &&
                            _steam.Stats.SetStatInt(_current.AppId, s.Name, v))
                            statCount++;
                    }
                }
                bool stored = _steam.Stats.StoreStats(_current.AppId);
                if (_pump != null)
                    _pump.PumpFor(300);
                Log("Backup applied: " + achCount + " basarim, " + statCount + " istatistik, kayit: " + stored);
            }
            finally
            {
                UseWaitCursor = false;
            }
            RefreshAchievementStates();
            LoadStatsForCurrent();
        }

        // =====================================================================
        //  Gecmis / geri alma
        // =====================================================================

        private void RecordHistory(string action, List<string> achievementNames, bool includeStats)
        {
            if (_history == null || _current == null)
                return;
            HistoryEntry entry = new HistoryEntry();
            entry.Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            entry.AppId = _current.AppId;
            entry.GameName = _current.DisplayName;
            entry.Action = action;

            if (achievementNames != null)
            {
                foreach (string name in achievementNames)
                {
                    AchState state;
                    if (_achStates.TryGetValue(name, out state))
                        entry.Achievements.Add(new AchievementSnapshot { Name = name, Achieved = state.Achieved, UnlockTime = state.UnlockTime });
                }
            }
            if (includeStats)
            {
                foreach (DataGridViewRow row in _dgvStats.Rows)
                {
                    StatDef s = row.Tag as StatDef;
                    if (s == null)
                        continue;
                    entry.Stats.Add(new StatSnapshot
                    {
                        Name = s.ApiName,
                        Type = s.IsFloat ? "float" : "int",
                        Value = Convert.ToString(row.Cells[3].Value, CultureInfo.InvariantCulture)
                    });
                }
            }
            if (entry.Achievements.Count == 0 && entry.Stats.Count == 0)
                return;
            _history.Add(entry);
            UpdateUndoButton();
        }

        private void UndoLast()
        {
            if (_current == null || _steam == null || _history == null)
                return;
            HistoryEntry entry = _history.FindLastFor(_current.AppId);
            if (entry == null)
            {
                Log("Bu oyun icin geri alinacak islem yok.");
                return;
            }
            if (MessageBox.Show(this, "Son islem geri alinsin mi?\n\n" + entry,
                "ACHunter", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            UseWaitCursor = true;
            try
            {
                foreach (AchievementSnapshot a in entry.Achievements)
                {
                    if (a.Achieved)
                        _steam.Stats.SetAchievement(_current.AppId, a.Name);
                    else
                        _steam.Stats.ClearAchievement(_current.AppId, a.Name);
                }
                foreach (StatSnapshot s in entry.Stats)
                {
                    string value = s.Value ?? "";
                    if (value.Length == 0 || value == "?")
                        continue;
                    if (string.Equals(s.Type, "float", StringComparison.OrdinalIgnoreCase))
                    {
                        float v;
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                            _steam.Stats.SetStatFloat(_current.AppId, s.Name, v);
                    }
                    else
                    {
                        int v;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                            _steam.Stats.SetStatInt(_current.AppId, s.Name, v);
                    }
                }
                _steam.Stats.StoreStats(_current.AppId);
                if (_pump != null)
                    _pump.PumpFor(300);
                _history.Remove(entry);
                Log("Undone: " + entry.Action);
            }
            finally
            {
                UseWaitCursor = false;
            }
            RefreshAchievementStates();
            LoadStatsForCurrent();
            UpdateUndoButton();
        }

        private void UpdateUndoButton()
        {
            if (_btnUndo == null)
                return;
            _btnUndo.Enabled = _current != null && _history != null && _history.FindLastFor(_current.AppId) != null;
        }

        // =====================================================================
        //  Zamanlanmis islemler
        // =====================================================================

        private void ScheduleAchievements()
        {
            if (_current == null || _steam == null || _schedule == null)
            {
                Log("Open a game first.");
                return;
            }

            List<string> selected = new List<string>();
            foreach (DataGridViewRow row in _dgvAch.Rows)
            {
                if (row.Cells[0].Value != null && (bool)row.Cells[0].Value)
                    selected.Add(Convert.ToString(row.Cells[2].Value));
            }
            int locked = 0;
            foreach (AchState state in _achStates.Values)
            {
                if (!state.Achieved)
                    locked++;
            }
            if (selected.Count == 0 && locked == 0)
            {
                Log("No achievements to schedule.");
                return;
            }

            using (ScheduleDialog dialog = new ScheduleDialog(selected.Count, locked))
            {
                _theme.Apply(dialog);
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                List<string> names;
                if (dialog.SelectedOnly)
                {
                    names = selected;
                }
                else
                {
                    names = new List<string>();
                    foreach (AchievementDef a in _achList)
                    {
                        AchState state;
                        if (_achStates.TryGetValue(a.ApiName, out state) && !state.Achieved)
                            names.Add(a.ApiName);
                    }
                }
                if (names.Count == 0)
                    return;

                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                long totalSeconds = dialog.TotalMinutes * 60L;
                List<ScheduledItem> items = new List<ScheduledItem>();
                for (int i = 0; i < names.Count; i++)
                {
                    ScheduledItem item = new ScheduledItem();
                    item.AppId = _current.AppId;
                    item.GameName = _current.DisplayName;
                    item.Achievement = names[i];
                    item.CreatedUnix = now;
                    item.DueUnix = now + Math.Max(1, totalSeconds * (i + 1) / names.Count);
                    items.Add(item);
                }
                _schedule.AddRange(items);
                RefreshScheduledList();
                Log(items.Count + " achievements scheduled (" + dialog.TotalMinutes + " dakika icinde). Uygulama acik oldugu surece calisir.");
            }
        }

        private void ProcessSchedule()
        {
            if (_scheduleBusy || _batchRunning || _schedule == null)
                return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            List<ScheduledItem> due = _schedule.Due(now);
            if (due.Count == 0)
                return;
            if (!TryConnect())
                return;

            _scheduleBusy = true;
            try
            {
                int applied = 0;
                HashSet<uint> dirtyApps = new HashSet<uint>();
                foreach (ScheduledItem item in due)
                {
                    if (_steam.Stats.SetAchievement(item.AppId, item.Achievement))
                    {
                        _schedule.Remove(item);
                        dirtyApps.Add(item.AppId);
                        applied++;
                    }
                }
                foreach (uint appId in dirtyApps)
                    _steam.Stats.StoreStats(appId);
                if (applied > 0)
                {
                    if (_pump != null)
                        _pump.PumpFor(200);
                    Log(applied + " scheduled achievement(s) unlocked.");
                    RefreshScheduledList();
                    if (_current != null)
                        RefreshAchievementStates();
                }
            }
            finally
            {
                _scheduleBusy = false;
            }
        }

        private void RefreshScheduledList()
        {
            if (_lstScheduled == null || _schedule == null)
                return;
            _lstScheduled.BeginUpdate();
            _lstScheduled.Items.Clear();
            foreach (ScheduledItem item in _schedule.Items)
                _lstScheduled.Items.Add(item);
            _lstScheduled.EndUpdate();
        }

        private void CancelScheduled()
        {
            ScheduledItem item = _lstScheduled.SelectedItem as ScheduledItem;
            if (item == null || _schedule == null)
            {
                Log("Select a scheduled item first.");
                return;
            }
            _schedule.Remove(item);
            RefreshScheduledList();
            Log("Scheduled item cancelled: " + item);
        }

        // =====================================================================
        //  Arkadastan kopyalama
        // =====================================================================

        private void CopyFromFriendDialog()
        {
            if (_current == null || _steam == null)
            {
                Log("Open a game first.");
                return;
            }
            using (FriendCopyDialog dialog = new FriendCopyDialog())
            {
                _theme.Apply(dialog);
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                CopyFromFriend(dialog.SteamIdOrUrl);
            }
        }

        private void CopyFromFriend(string input)
        {
            string steamIdText = ResolveSteamId(input);
            if (steamIdText == null)
            {
                Log("SteamID cozulemedi: " + input);
                return;
            }
            ulong steamId;
            if (!ulong.TryParse(steamIdText, out steamId))
            {
                Log("Gecersiz SteamID: " + steamIdText);
                return;
            }

            UseWaitCursor = true;
            try
            {
                if (_pump != null)
                    _pump.Drain();
                ulong call = _steam.Stats.RequestUserStats(steamId, _current.AppId);
                if (call == 0)
                {
                    Log("Could not request friend statistics.");
                    return;
                }

                bool ready = false;
                DateTime until = DateTime.UtcNow.AddSeconds(4);
                while (DateTime.UtcNow < until)
                {
                    _steam.RunFrame();
                    uint id;
                    int result;
                    while (_pump != null && _pump.TryGetUserStatsReceived(out id, out result))
                    {
                        if (id == _current.AppId && result == 1)
                            ready = true;
                    }
                    if (ready)
                        break;
                    Thread.Sleep(15);
                }
                if (!ready)
                {
                    Log("Arkadaşın istatistikleri alınamadı (arkadas degilse veya profil gizliyse olmaz).");
                    return;
                }

                int marked = 0;
                foreach (AchievementDef a in _achList)
                {
                    bool achieved;
                    uint unlockTime;
                    if (!_steam.Stats.GetUserAchievement(steamId, _current.AppId, a.ApiName, out achieved, out unlockTime) || !achieved)
                        continue;
                    foreach (DataGridViewRow row in _dgvAch.Rows)
                    {
                        AchievementDef rowDef = row.Tag as AchievementDef;
                        if (rowDef != null && rowDef.ApiName == a.ApiName)
                        {
                            row.Cells[0].Value = true;
                            marked++;
                            break;
                        }
                    }
                }
                Log(marked + " basarim arkadaştan işaretlendi. Uygulamak icin \"Secilenleri Ac\".");
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private static string ResolveSteamId(string input)
        {
            if (string.IsNullOrEmpty(input))
                return null;
            input = input.Trim();
            if (Regex.IsMatch(input, @"^\d{17}$"))
                return input;

            int profileIndex = input.IndexOf("/profiles/", StringComparison.OrdinalIgnoreCase);
            if (profileIndex >= 0)
            {
                string tail = input.Substring(profileIndex + 10).TrimEnd('/');
                int slash = tail.IndexOf('/');
                if (slash >= 0)
                    tail = tail.Substring(0, slash);
                if (Regex.IsMatch(tail, @"^\d{17}$"))
                    return tail;
            }

            string vanity = null;
            int idIndex = input.IndexOf("/id/", StringComparison.OrdinalIgnoreCase);
            if (idIndex >= 0)
            {
                vanity = input.Substring(idIndex + 4).TrimEnd('/');
            }
            else if (!input.Contains("/") && !input.Contains(".") && !input.Contains(" "))
            {
                vanity = input;
            }
            if (string.IsNullOrEmpty(vanity))
                return null;

            string xml = HttpGetString("https://steamcommunity.com/id/" + Uri.EscapeDataString(vanity) + "/?xml=1");
            if (xml == null)
                return null;
            Match match = Regex.Match(xml, @"<steamID64>(\d+)</steamID64>");
            return match.Success ? match.Groups[1].Value : null;
        }

        private static string HttpGetString(string url)
        {
            try
            {
                System.Net.HttpWebRequest request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                request.Timeout = 8000;
                request.ReadWriteTimeout = 8000;
                request.UserAgent = "ACHunter/1.0";
                using (System.Net.HttpWebResponse response = (System.Net.HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, System.Text.Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            catch
            {
                return null;
            }
        }

        // =====================================================================
        //  Tema / genel
        // =====================================================================

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBarTheme();
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>Koyu temada pencere basligini da koyu yapar (kucult/buyut/kapat alani).</summary>
        private void ApplyTitleBarTheme()
        {
            try
            {
                int dark = _theme != null && _theme.IsDark ? 1 : 0;
                DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            }
            catch { }
        }

        private void SetTheme(Theme theme)
        {
            _theme = theme;
            ApplyTheme(theme);
            ApplyTitleBarTheme();
            if (_steam != null)
                SetSteamStatus(true, "Steam: connected");
        }

        private void ApplyTheme(Theme theme)
        {
            theme.Apply(this);
            _lblGameTitle.ForeColor = theme.Text;
            _lblGameSub.ForeColor = theme.TextMuted;
            _lblLibraryCount.ForeColor = theme.TextMuted;
            _lblBatchStatus.ForeColor = theme.TextMuted;
            _status.ForeColor = theme.Text;
            _txtSearch.BackColor = theme.Surface;
            _txtSearch.ForeColor = theme.Text;
            if (_txtAchSearch != null)
            {
                _txtAchSearch.BackColor = theme.Surface;
                _txtAchSearch.ForeColor = theme.Text;
            }
            _txtBatchLog.BackColor = theme.Surface;
            _txtBatchLog.ForeColor = theme.Text;
            _txtLog.BackColor = theme.Surface;
            _txtLog.ForeColor = theme.Text;
            _lstGames.BackColor = theme.Surface;
            _lstGames.ForeColor = theme.Text;
            _lstBackups.BackColor = theme.Surface;
            _lstBackups.ForeColor = theme.Text;
            _dgvAch.BackgroundColor = theme.Surface;
            _dgvStats.BackgroundColor = theme.Surface;
            UpdateFilterButtons();
            ShowPage(_activePage);
            RefreshGameList();
        }

        private Panel BuildDashboardPage()
        {
            Panel page = new Panel();
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 2;
            layout.RowCount = 2;
            layout.Padding = new Padding(0, 8, 0, 0);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            page.Controls.Add(layout);

            _lblDashGames = AddDashCard(layout, "Library", 0, 0);
            _lblDashInstalled = AddDashCard(layout, "Kurulu oyunlar", 1, 0);
            _lblDashSchema = AddDashCard(layout, "With schema", 0, 1);
            _lblDashAch = AddDashCard(layout, "Achievements unlocked", 1, 1);
            return page;
        }

        private Label AddDashCard(TableLayoutPanel layout, string title, int column, int row)
        {
            Panel card = new Panel();
            card.Tag = "card";
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(column == 0 ? 0 : 8, 0, column == 0 ? 8 : 0, 8);
            Label header = new Label();
            header.Text = title;
            header.AutoSize = true;
            header.Location = new Point(16, 14);
            header.ForeColor = _theme.TextMuted;
            Label value = new Label();
            value.Text = "-";
            value.AutoSize = true;
            value.Font = new Font("Segoe UI", 20F, FontStyle.Bold);
            value.Location = new Point(14, 40);
            card.Controls.Add(header);
            card.Controls.Add(value);
            layout.Controls.Add(card, column, row);
            return value;
        }

        private void UpdateDashboard()
        {
            if (_lblDashGames == null)
                return;
            int installed = 0;
            int schema = 0;
            int counted = 0;
            uint total = 0;
            uint unlocked = 0;
            foreach (GameEntry g in _games)
            {
                if (g.Installed)
                    installed++;
                if (g.HasSchema)
                    schema++;
                if (g.HasCounts)
                {
                    counted++;
                    total += g.AchTotal;
                    unlocked += g.AchUnlocked;
                }
            }
            _lblDashGames.Text = _games.Count.ToString();
            _lblDashInstalled.Text = installed.ToString();
            _lblDashSchema.Text = schema.ToString();
            _lblDashAch.Text = unlocked + " / " + total;
        }

        private void Log(string message)
        {
            if (_txtLog == null)
                return;
            _txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine);
        }

        private void BatchLog(string message)
        {
            if (_txtBatchLog == null)
                return;
            _txtBatchLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine);
        }

        private void CheckForUpdates()
        {
            UseWaitCursor = true;
            try
            {
                UpdateInfo info = UpdateChecker.Check();
                if (info == null)
                {
                    MessageBox.Show(this, "Could not get update information.", "ACHunter",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (UpdateChecker.IsNewer(info.LatestVersion))
                {
                    if (MessageBox.Show(this,
                        "New version available: " + info.LatestVersion + "\nOpen the download page?",
                        "ACHunter", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes &&
                        !string.IsNullOrEmpty(info.DownloadUrl))
                        Process.Start(info.DownloadUrl);
                }
                else
                {
                    MessageBox.Show(this, "The app is up to date (version " + UpdateChecker.CurrentVersion + ").",
                        "ACHunter", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Update check failed:\n" + ex.Message +
                    "\n\nNote: this error is expected if the repository is not published yet.",
                    "ACHunter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        /// <summary>Yeni surumu indirip kurulumu baslatir (GitHub Releases varliklari).</summary>
        private void CheckForUpdatesAuto()
        {
            UpdateInfo info;
            UseWaitCursor = true;
            try
            {
                info = UpdateChecker.Check();
            }
            catch (Exception ex)
            {
                UseWaitCursor = false;
                MessageBox.Show(this, "Update check failed:\n" + ex.Message, "ACHunter",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            UseWaitCursor = false;

            if (info == null)
            {
                MessageBox.Show(this, "Could not get update information.", "ACHunter",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!UpdateChecker.IsNewer(info.LatestVersion))
            {
                MessageBox.Show(this, "The app is up to date (version " + UpdateChecker.CurrentVersion + ").", "ACHunter",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (string.IsNullOrEmpty(info.AssetUrl))
            {
                if (MessageBox.Show(this, "New version available: " + info.LatestVersion + "\nOpen the download page?",
                    "ACHunter", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes &&
                    !string.IsNullOrEmpty(info.DownloadUrl))
                    Process.Start(info.DownloadUrl);
                return;
            }

            // Onay sormadan indir ve kur
            UseWaitCursor = true;
            try
            {
                string path = Path.Combine(Path.GetTempPath(),
                    string.IsNullOrEmpty(info.AssetName) ? "ACHunter-Update.exe" : info.AssetName);
                System.Net.HttpWebRequest request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(info.AssetUrl);
                request.UserAgent = "ACHunter/" + UpdateChecker.CurrentVersion;
                request.Timeout = 60000;
                request.ReadWriteTimeout = 60000;
                using (System.Net.HttpWebResponse response = (System.Net.HttpWebResponse)request.GetResponse())
                using (Stream input = response.GetResponseStream())
                using (FileStream output = File.Create(path))
                    input.CopyTo(output);
                UseWaitCursor = false;
                Process.Start(path);
                Close();
            }
            catch (Exception ex)
            {
                UseWaitCursor = false;
                MessageBox.Show(this, "Update could not be downloaded:\n" + ex.Message, "ACHunter",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowFeedbackDialog()
        {
            using (AboutDialog dialog = new AboutDialog())
            {
                _theme.Apply(dialog);
                dialog.ShowDialog(this);
            }
        }

        private void ShowAbout()
        {            MessageBox.Show(this,
                "ACHunter - hafif Steam basarim yoneticisi\n\n" +
                "SamRewritten'den (GPL-3.0, PaulCombal ve katkida bulunanlar) ilham almistir.\n" +
                "steamclient64.dll uzerinden calisan Steam istemcisine baglanir; oyun baslatmaz.",
                "About", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
