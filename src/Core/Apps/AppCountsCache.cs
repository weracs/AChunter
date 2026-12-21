using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Achunter.Core.Apps
{
    /// <summary>appid -> (toplam basarim, acilmis basarim) onbellegi (TSV).</summary>
    public sealed class AppCountsCache
    {
        private readonly string _path;
        private readonly Dictionary<uint, KeyValuePair<uint, uint>> _counts = new Dictionary<uint, KeyValuePair<uint, uint>>();
        private bool _dirty;

        public AppCountsCache(string path)
        {
            _path = path;
            Load();
        }

        public int Count { get { return _counts.Count; } }

        public bool TryGet(uint appId, out uint total, out uint unlocked)
        {
            KeyValuePair<uint, uint> pair;
            if (_counts.TryGetValue(appId, out pair))
            {
                total = pair.Key;
                unlocked = pair.Value;
                return true;
            }
            total = 0;
            unlocked = 0;
            return false;
        }

        public void Set(uint appId, uint total, uint unlocked)
        {
            if (appId == 0)
                return;
            KeyValuePair<uint, uint> existing;
            if (_counts.TryGetValue(appId, out existing) && existing.Key == total && existing.Value == unlocked)
                return;
            _counts[appId] = new KeyValuePair<uint, uint>(total, unlocked);
            _dirty = true;
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_path))
                    return;
                foreach (string line in File.ReadLines(_path, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length < 3)
                        continue;
                    uint id, total, unlocked;
                    if (!uint.TryParse(parts[0], out id) || !uint.TryParse(parts[1], out total) || !uint.TryParse(parts[2], out unlocked))
                        continue;
                    _counts[id] = new KeyValuePair<uint, uint>(total, unlocked);
                }
            }
            catch { }
        }

        public void Save(bool force = false)
        {
            if (!_dirty && !force)
                return;
            try
            {
                string dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<uint, KeyValuePair<uint, uint>> pair in _counts)
                    sb.Append(pair.Key).Append('\t').Append(pair.Value.Key).Append('\t').Append(pair.Value.Value).Append('\n');
                File.WriteAllText(_path, sb.ToString(), Encoding.UTF8);
                _dirty = false;
            }
            catch { }
        }
    }
}
