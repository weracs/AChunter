using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Achunter.Core.Apps
{
    /// <summary>appid -> uygulama adi eslemelerini diske onbellekler (TSV).</summary>
    public sealed class AppNameCache
    {
        private readonly string _path;
        private readonly Dictionary<uint, string> _names = new Dictionary<uint, string>();
        private bool _dirty;

        public AppNameCache(string path)
        {
            _path = path;
            Load();
        }

        public int Count { get { return _names.Count; } }

        public bool TryGet(uint appId, out string name)
        {
            return _names.TryGetValue(appId, out name);
        }

        public void Set(uint appId, string name)
        {
            if (string.IsNullOrEmpty(name) || appId == 0)
                return;
            name = name.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (name.Length == 0)
                return;
            string existing;
            if (_names.TryGetValue(appId, out existing) && existing == name)
                return;
            _names[appId] = name;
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
                    int tab = line.IndexOf('\t');
                    if (tab <= 0)
                        continue;
                    uint id;
                    if (!uint.TryParse(line.Substring(0, tab), out id))
                        continue;
                    string name = line.Substring(tab + 1).Trim();
                    if (name.Length > 0)
                        _names[id] = name;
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
                foreach (KeyValuePair<uint, string> pair in _names)
                    sb.Append(pair.Key).Append('\t').Append(pair.Value).Append('\n');
                File.WriteAllText(_path, sb.ToString(), Encoding.UTF8);
                _dirty = false;
            }
            catch { }
        }
    }
}
