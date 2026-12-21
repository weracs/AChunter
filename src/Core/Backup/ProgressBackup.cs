using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Achunter.Core.Backup
{
    public sealed class AchievementSnapshot
    {
        public string Name { get; set; }
        public bool Achieved { get; set; }
        public uint UnlockTime { get; set; }
    }

    public sealed class StatSnapshot
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public string Value { get; set; }
    }

    /// <summary>Bir oyunun basarim/istatistik durumunun tasinabilir kopyasi.</summary>
    public sealed class AppProgress
    {
        public uint AppId { get; set; }
        public string GameName { get; set; }
        public string ExportedAt { get; set; }
        public List<AchievementSnapshot> Achievements { get; set; }
        public List<StatSnapshot> Stats { get; set; }

        public AppProgress()
        {
            Achievements = new List<AchievementSnapshot>();
            Stats = new List<StatSnapshot>();
        }
    }

    public sealed class BackupEntry
    {
        public string Path { get; set; }
        public string Title { get; set; }
        public uint AppId { get; set; }
        public DateTime Modified { get; set; }

        public override string ToString()
        {
            return Title + "   (" + Modified.ToString("yyyy-MM-dd HH:mm") + ")";
        }
    }

    /// <summary>JSON yedek dosyalarini yonetir (varsayilan: %APPDATA%\ACHunter\backups).</summary>
    public sealed class BackupManager
    {
        public const string FileExtension = ".achunter.json";
        private readonly string _dir;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        public BackupManager(string directory)
        {
            _dir = directory;
            Directory.CreateDirectory(_dir);
        }

        public string BackupDirectory { get { return _dir; } }

        public string Save(AppProgress progress)
        {
            progress.ExportedAt = DateTime.Now.ToString("o");
            string fileName = progress.AppId + "-" + Sanitize(progress.GameName) + "-" +
                              DateTime.Now.ToString("yyyyMMdd-HHmmss") + FileExtension;
            string path = System.IO.Path.Combine(_dir, fileName);
            File.WriteAllText(path, _json.Serialize(progress), Encoding.UTF8);
            return path;
        }

        public string SaveTo(AppProgress progress, string path)
        {
            progress.ExportedAt = DateTime.Now.ToString("o");
            File.WriteAllText(path, _json.Serialize(progress), Encoding.UTF8);
            return path;
        }

        public List<BackupEntry> List()
        {
            List<BackupEntry> result = new List<BackupEntry>();
            string[] files;
            try { files = Directory.GetFiles(_dir, "*" + FileExtension); }
            catch { return result; }

            foreach (string file in files)
            {
                try
                {
                    AppProgress p = Load(file);
                    BackupEntry e = new BackupEntry();
                    e.Path = file;
                    e.AppId = p.AppId;
                    e.Title = p.GameName + " (" + p.AppId + ")";
                    e.Modified = File.GetLastWriteTime(file);
                    result.Add(e);
                }
                catch { }
            }
            result.Sort(delegate(BackupEntry a, BackupEntry b) { return b.Modified.CompareTo(a.Modified); });
            return result;
        }

        public AppProgress Load(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            AppProgress p = _json.Deserialize<AppProgress>(json);
            if (p == null)
                throw new InvalidDataException("Could not read backup file: " + path);
            if (p.Achievements == null)
                p.Achievements = new List<AchievementSnapshot>();
            if (p.Stats == null)
                p.Stats = new List<StatSnapshot>();
            return p;
        }

        public void Delete(string path)
        {
            File.Delete(path);
        }

        public static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "app";
            StringBuilder sb = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == ' ')
                    sb.Append(c == ' ' ? '_' : c);
            }
            string s = sb.ToString().Trim('_');
            return s.Length == 0 ? "app" : s;
        }
    }
}
