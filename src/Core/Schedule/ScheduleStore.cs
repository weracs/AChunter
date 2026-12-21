using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Achunter.Core.Schedule
{
    /// <summary>Belirli bir anda acilacak tek bir basarim.</summary>
    public sealed class ScheduledItem
    {
        public uint AppId { get; set; }
        public string GameName { get; set; }
        public string Achievement { get; set; }
        public long DueUnix { get; set; }
        public long CreatedUnix { get; set; }

        public DateTime DueTime
        {
            get { return DateTimeOffset.FromUnixTimeSeconds(DueUnix).LocalDateTime; }
        }

        public override string ToString()
        {
            return DueTime.ToString("yyyy-MM-dd HH:mm") + "  -  " + GameName + "  -  " + Achievement;
        }
    }

    /// <summary>Zamanlanmis basarim acma islemlerinin kalici listesi.</summary>
    public sealed class ScheduleStore
    {
        private readonly string _path;
        private readonly List<ScheduledItem> _items = new List<ScheduledItem>();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        public ScheduleStore(string path)
        {
            _path = path;
            Load();
        }

        public IList<ScheduledItem> Items { get { return _items; } }

        public void AddRange(IEnumerable<ScheduledItem> items)
        {
            _items.AddRange(items);
            _items.Sort(delegate(ScheduledItem a, ScheduledItem b) { return a.DueUnix.CompareTo(b.DueUnix); });
            Save();
        }

        public void Remove(ScheduledItem item)
        {
            if (_items.Remove(item))
                Save();
        }

        public List<ScheduledItem> Due(long nowUnix)
        {
            List<ScheduledItem> due = new List<ScheduledItem>();
            foreach (ScheduledItem item in _items)
            {
                if (item.DueUnix <= nowUnix)
                    due.Add(item);
            }
            return due;
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(_path, _json.Serialize(new List<ScheduledItem>(_items)));
            }
            catch { }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_path))
                    return;
                List<ScheduledItem> list = _json.Deserialize<List<ScheduledItem>>(File.ReadAllText(_path));
                if (list != null)
                    _items.AddRange(list);
            }
            catch { }
        }
    }
}
