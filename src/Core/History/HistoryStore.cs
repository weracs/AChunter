using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using Achunter.Core.Backup;

namespace Achunter.Core.History
{
    /// <summary>Geri alinabilecek bir islemin onceki durumu.</summary>
    public sealed class HistoryEntry
    {
        public string Time { get; set; }
        public uint AppId { get; set; }
        public string GameName { get; set; }
        public string Action { get; set; }
        public List<AchievementSnapshot> Achievements { get; set; }
        public List<StatSnapshot> Stats { get; set; }

        public HistoryEntry()
        {
            Achievements = new List<AchievementSnapshot>();
            Stats = new List<StatSnapshot>();
        }

        public override string ToString()
        {
            return Time + "  -  " + GameName + "  -  " + Action;
        }
    }

    /// <summary>Son islemlerin kalici gecmisi (JSON). Geri alma icin kullanilir.</summary>
    public sealed class HistoryStore
    {
        private const int MaxEntries = 200;
        private readonly string _path;
        private readonly List<HistoryEntry> _entries = new List<HistoryEntry>();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        public HistoryStore(string path)
        {
            _path = path;
            Load();
        }

        public IList<HistoryEntry> Entries { get { return _entries; } }

        public void Add(HistoryEntry entry)
        {
            _entries.Add(entry);
            while (_entries.Count > MaxEntries)
                _entries.RemoveAt(0);
            Save();
        }

        public HistoryEntry FindLastFor(uint appId)
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i].AppId == appId)
                    return _entries[i];
            }
            return null;
        }

        public bool Remove(HistoryEntry entry)
        {
            bool removed = _entries.Remove(entry);
            if (removed)
                Save();
            return removed;
        }

        public void Clear()
        {
            _entries.Clear();
            Save();
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_path))
                    return;
                string json = File.ReadAllText(_path);
                List<HistoryEntry> list = _json.Deserialize<List<HistoryEntry>>(json);
                if (list != null)
                {
                    foreach (HistoryEntry entry in list)
                    {
                        if (entry.Achievements == null)
                            entry.Achievements = new List<AchievementSnapshot>();
                        if (entry.Stats == null)
                            entry.Stats = new List<StatSnapshot>();
                        _entries.Add(entry);
                    }
                }
            }
            catch { }
        }

        private void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(_path, _json.Serialize(new List<HistoryEntry>(_entries)));
            }
            catch { }
        }
    }
}
