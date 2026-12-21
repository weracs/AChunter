using System;
using System.IO;
using System.Web.Script.Serialization;

namespace Achunter.Core.Settings
{
    /// <summary>Kalici kullanici ayarlari (JSON).</summary>
    public sealed class AppSettings
    {
        public uint LastAppId { get; set; }
        public string Filter { get; set; }
        public bool DarkTheme { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }
        public bool Maximized { get; set; }
        public bool MinimizeToTray { get; set; }
        public string Language { get; set; }

        public AppSettings()
        {
            Filter = "all";
            DarkTheme = true;
            WindowWidth = 1280;
            WindowHeight = 760;
            Maximized = false;
            MinimizeToTray = true;
            Language = "tr";
        }

        public static AppSettings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    AppSettings s = new JavaScriptSerializer().Deserialize<AppSettings>(json);
                    if (s != null)
                    {
                        if (string.IsNullOrEmpty(s.Filter))
                            s.Filter = "all";
                        return s;
                    }
                }
            }
            catch { }
            return new AppSettings();
        }

        public void Save(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(path, new JavaScriptSerializer().Serialize(this));
            }
            catch { }
        }
    }
}
