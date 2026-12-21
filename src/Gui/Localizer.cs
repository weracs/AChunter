using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Achunter.Gui
{
    /// <summary>
    /// Arayuz metinlerini Turkce/Ingilizce arasinda degistirir.
    /// Kontrollerin ozgun metinleri bir kez yakalanir; dinamik metinlere dokunulmaz.
    /// </summary>
    internal static class Localizer
    {
        private static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // menuler
            { "Dosya", "File" },
            { "Dışarı Aktar...", "Export..." },
            { "İçe Aktar...", "Import..." },
            { "Çıkış", "Exit" },
            { "Steam", "Steam" },
            { "Yeniden Bağlan", "Reconnect" },
            { "Kütüphaneyi Yenile", "Reload Library" },
            { "Görünüm", "View" },
            { "Koyu Tema", "Dark Theme" },
            { "Açık Tema", "Light Theme" },
            { "Küçültünce tepsiye gizle", "Minimize to tray" },
            { "Yardım", "Help" },
            { "Hakkında", "About" },
            { "Güncelleme Kontrol Et", "Check for Updates" },
            { "Öneri / Hata Bildirimi", "Feedback / Bug Report" },
            { "Turkce", "Turkish" },
            { "English", "English" },
            { "Bir oyun seçin", "Select a game" },
            { "Hazır.", "Ready." },
            { "İstatistik değerlerini düzenleyebilirsiniz. Bazı istatistikler oyun tarafından sınırlandırılır.", "You can edit statistic values. Some statistics are limited by the game." },
            { "Uyarı: Bu işlem çok sayıda oyunda başarım/istatistik değiştirir ve Steam'e yazar. Önce bir deneme listesiyle test edin.", "Warning: This operation changes achievements/stats in many games and writes to Steam. Test with a trial list first." },

            // kenar cubugu
            { "KÜTÜPHANE", "LIBRARY" },
            { "Tümü", "All" },
            { "Kurulu", "Installed" },
            { "Başarımlı", "With achievements" },
            { "Çoklu seçim: Ctrl / Shift  -  Toplu işlemde kullanılır", "Multi-select: Ctrl / Shift  -  used in batch operations" },

            // gezinme
            { "Başarımlar", "Achievements" },
            { "İstatistikler", "Statistics" },
            { "Toplu İşlem", "Batch" },
            { "Yedekler", "Backups" },

            // basarim sayfasi
            { "Tümünü Aç", "Unlock All" },
            { "Tümünü Kapat", "Lock All" },
            { "Seçilenleri Aç", "Unlock Selected" },
            { "Seçilenleri Kapat", "Lock Selected" },
            { "Yenile", "Refresh" },
            { "Tümünü seç", "Select all" },
            { "Oynuyor gibi göster (idle)", "Show as playing (idle)" },
            { "Ara:", "Search:" },
            { "Sırala:", "Sort:" },
            { "Varsayılan", "Default" },
            { "Kilitli önce", "Locked first" },
            { "Ada göre", "By name" },
            { "Nadirlik (yüksek önce)", "Rarity (high first)" },
            { "Geri Al", "Undo" },
            { "Zamanla...", "Schedule..." },
            { "Arkadaştan...", "From friend..." },

            // istatistikler
            { "Uygula", "Apply" },

            // toplu islem
            { "İşlem", "Operation" },
            { "Kaynak", "Source" },
            { "Limit (0 = sınırsız)", "Limit (0 = unlimited)" },
            { "Gecikme (ms)", "Delay (ms)" },
            { "Başlat", "Start" },
            { "Durdur", "Stop" },
            { "Filtredeki liste", "Filtered list" },
            { "Tüm kütüphane", "Whole library" },
            { "Kurulu oyunlar", "Installed games" },
            { "Başarım şeması olanlar", "With schema" },
            { "Seçilen oyunlar", "Selected games" },
            { "Tüm başarımları aç", "Unlock all achievements" },
            { "Tüm başarımları kapat", "Lock all achievements" },
            { "Sadece eksik başarımları aç", "Unlock missing only" },
            { "Başarım sayılarını güncelle", "Update achievement counts" },
            { "Zamanlanmış işlemler (uygulama açıkken çalışır):", "Scheduled operations (runs while the app is open):" },
            { "İptal Et", "Cancel" },

            // yedekler
            { "Yedek Al", "Back up" },
            { "Geri Yükle", "Restore" },
            { "Sil", "Delete" },
            { "Klasoru A\u00e7", "Open folder" },
            { "Yedekler %APPDATA%\\ACHunter\\backups klasorunde saklanir.", "Backups are stored in %APPDATA%\\ACHunter\\backups." }
        };

        private static readonly Dictionary<string, string[]> Headers = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            // sutun adi -> { Turkce, Ingilizce }
            { "colApi", new[] { "API Adı", "API Name" } },
            { "colName", new[] { "Ad", "Name" } },
            { "colDesc", new[] { "Açıklama", "Description" } },
            { "colTime", new[] { "Açılış Zamanı", "Unlock Time" } },
            { "colPercent", new[] { "Nadirlik", "Rarity" } },
            { "colStatName", new[] { "İstatistik", "Statistic" } },
            { "colStatApi", new[] { "API Adı", "API Name" } },
            { "colStatType", new[] { "Tur", "Type" } },
            { "colStatValue", new[] { "Değer", "Value" } }
        };

        private static readonly Dictionary<Control, string> Originals = new Dictionary<Control, string>();
        private static readonly Dictionary<ComboBox, string[]> ComboOriginals = new Dictionary<ComboBox, string[]>();
        private static readonly Dictionary<ToolStripItem, string> MenuOriginals = new Dictionary<ToolStripItem, string>();
        private static bool _captured;

        public static void Capture(Control root)
        {
            if (_captured)
                return;
            _captured = true;
            WalkCapture(root);
        }

        private static void WalkCapture(Control c)
        {
            if (!string.IsNullOrEmpty(c.Text))
                Originals[c] = c.Text;
            ComboBox combo = c as ComboBox;
            if (combo != null && combo.Items.Count > 0)
            {
                string[] items = new string[combo.Items.Count];
                for (int i = 0; i < combo.Items.Count; i++)
                    items[i] = Convert.ToString(combo.Items[i]);
                ComboOriginals[combo] = items;
            }
            MenuStrip menu = c as MenuStrip;
            if (menu != null)
                CaptureMenu(menu.Items);
            foreach (Control child in c.Controls)
                WalkCapture(child);
        }

        private static void CaptureMenu(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                if (!string.IsNullOrEmpty(item.Text))
                    MenuOriginals[item] = item.Text;
                ToolStripMenuItem mi = item as ToolStripMenuItem;
                if (mi != null && mi.DropDownItems.Count > 0)
                    CaptureMenu(mi.DropDownItems);
            }
        }

        public static void Apply(Control root, bool english)
        {
            WalkApply(root, english);
        }

        private static void WalkApply(Control c, bool english)
        {
            string original;
            if (Originals.TryGetValue(c, out original))
            {
                string translated = Translate(original);
                string current = c.Text;
                // yalnizca hala statik metin tasiyan kontrolleri degistir
                if (current == original || current == translated)
                    c.Text = english ? translated : original;
            }

            ComboBox combo = c as ComboBox;
            if (combo != null)
            {
                string[] items;
                if (ComboOriginals.TryGetValue(combo, out items) && combo.Items.Count == items.Length)
                {
                    int selected = combo.SelectedIndex;
                    combo.BeginUpdate();
                    combo.Items.Clear();
                    foreach (string item in items)
                        combo.Items.Add(english ? Translate(item) : item);
                    combo.SelectedIndex = selected;
                    combo.EndUpdate();
                }
            }

            DataGridView grid = c as DataGridView;
            if (grid != null)
            {
                foreach (DataGridViewColumn col in grid.Columns)
                {
                    string[] pair;
                    if (Headers.TryGetValue(col.Name, out pair))
                        col.HeaderText = english ? pair[1] : pair[0];
                }
            }

            MenuStrip menu = c as MenuStrip;
            if (menu != null)
                ApplyMenu(menu.Items, english);
            foreach (Control child in c.Controls)
                WalkApply(child, english);
        }

        private static void ApplyMenu(ToolStripItemCollection items, bool english)
        {
            foreach (ToolStripItem item in items)
            {
                string original;
                if (MenuOriginals.TryGetValue(item, out original))
                {
                    string translated = Translate(original);
                    if (item.Text == original || item.Text == translated)
                        item.Text = english ? translated : original;
                }
                ToolStripMenuItem mi = item as ToolStripMenuItem;
                if (mi != null && mi.DropDownItems.Count > 0)
                    ApplyMenu(mi.DropDownItems, english);
            }
        }

        private static string Translate(string turkish)
        {
            string english;
            return En.TryGetValue(turkish, out english) ? english : turkish;
        }
    }
}
