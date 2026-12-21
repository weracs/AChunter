using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Achunter.Core.Apps
{
    public sealed class AppInfoEntry
    {
        public uint AppId;
        public string Name;
        public string Type;

        public override string ToString()
        {
            return AppId + ": " + Name + " (" + Type + ")";
        }
    }

    /// <summary>
    /// appinfo.vdf (surum 29) okuyucu: yalnizca istenen applerin adini/turunu cikarir.
    /// Valve'in ikili VDF'si: [tur][anahtar indeksi][deger...]
    /// </summary>
    public static class AppInfoReader
    {
        private const uint MagicV29 = 0x07564429;
        private const int AppHeaderLen = 4 + 4 + 8 + 20 + 4 + 20;
        private const int MaxDepth = 32;

        public static Dictionary<uint, AppInfoEntry> Read(string path, HashSet<uint> wanted)
        {
            Dictionary<uint, AppInfoEntry> result = new Dictionary<uint, AppInfoEntry>();
            if (!File.Exists(path))
                return result;

            byte[] buf = File.ReadAllBytes(path);
            if (buf.Length < 16)
                return result;

            uint magic = BitConverter.ToUInt32(buf, 0);
            if (magic != MagicV29)
                return result; // eski surumler desteklenmiyor

            long tableOffset = BitConverter.ToInt64(buf, 8);
            List<string> strings = ReadStringTable(buf, tableOffset);
            if (strings == null)
                return result;

            int pos = 16;
            while (pos + 8 <= buf.Length)
            {
                uint appId = BitConverter.ToUInt32(buf, pos);
                if (appId == 0)
                    break;
                uint size = BitConverter.ToUInt32(buf, pos + 4);
                long next = (long)pos + 8 + size;
                if (next > buf.Length || next <= pos)
                    break;

                if (wanted == null || wanted.Contains(appId))
                {
                    AppInfoEntry entry = new AppInfoEntry();
                    entry.AppId = appId;
                    BodyReader body = new BodyReader(buf, pos + 8 + AppHeaderLen, (int)next, strings);
                    if (body.ReadApp(entry, 0))
                        result[appId] = entry;
                }
                pos = (int)next;
            }
            return result;
        }

        private static List<string> ReadStringTable(byte[] buf, long offset)
        {
            if (offset < 0 || offset >= buf.Length)
                return null;
            int pos = (int)offset;
            if (pos + 4 > buf.Length)
                return null;
            uint count = BitConverter.ToUInt32(buf, pos);
            pos += 4;
            if (count > (uint)(buf.Length - pos))
                return null;
            List<string> list = new List<string>((int)Math.Min(count, 65536));
            for (uint i = 0; i < count; i++)
            {
                int start = pos;
                while (pos < buf.Length && buf[pos] != 0)
                    pos++;
                if (pos >= buf.Length)
                    return null;
                list.Add(Encoding.UTF8.GetString(buf, start, pos - start));
                pos++;
            }
            return list;
        }

        private sealed class BodyReader
        {
            private readonly byte[] _buf;
            private int _pos;
            private readonly int _end;
            private readonly List<string> _strings;
            private int _depth;

            public BodyReader(byte[] buf, int pos, int end, List<string> strings)
            {
                _buf = buf;
                _pos = pos;
                _end = Math.Min(end, buf.Length);
                _strings = strings;
            }

            private bool Take(int n)
            {
                if (_pos + n > _end)
                    return false;
                _pos += n;
                return true;
            }

            private bool U8(out byte v)
            {
                v = 0;
                if (_pos + 1 > _end)
                    return false;
                v = _buf[_pos++];
                return true;
            }

            private bool U32(out uint v)
            {
                v = 0;
                if (_pos + 4 > _end)
                    return false;
                v = BitConverter.ToUInt32(_buf, _pos);
                _pos += 4;
                return true;
            }

            private bool CStr(out string s)
            {
                s = null;
                int start = _pos;
                while (_pos < _end && _buf[_pos] != 0)
                    _pos++;
                if (_pos >= _end)
                    return false;
                s = Encoding.UTF8.GetString(_buf, start, _pos - start);
                _pos++;
                return true;
            }

            private bool Key(out string key)
            {
                key = null;
                uint index;
                if (!U32(out index))
                    return false;
                if (index >= _strings.Count)
                    return false;
                key = _strings[(int)index];
                return true;
            }

            private bool SkipValue(byte type)
            {
                switch (type)
                {
                    case 0: return SkipBlock();
                    case 1:
                    case 5:
                        {
                            string s;
                            return CStr(out s);
                        }
                    case 2:
                    case 3:
                    case 4:
                    case 6: return Take(4);
                    case 7: return Take(8);
                    default: return false;
                }
            }

            private bool SkipBlock()
            {
                _depth++;
                if (_depth > MaxDepth)
                    return false;
                while (true)
                {
                    byte type;
                    if (!U8(out type))
                        return false;
                    if (type == 8)
                    {
                        _depth--;
                        return true;
                    }
                    uint ignored;
                    if (!U32(out ignored))
                        return false;
                    if (!SkipValue(type))
                        return false;
                }
            }

            public bool ReadApp(AppInfoEntry entry, int depth)
            {
                while (true)
                {
                    byte type;
                    if (!U8(out type))
                        return false;
                    if (type == 8)
                        return true;
                    string key;
                    if (!Key(out key))
                        return false;
                    if (type != 0)
                    {
                        if (!SkipValue(type))
                            return false;
                        continue;
                    }
                    if (string.Equals(key, "common", StringComparison.Ordinal))
                    {
                        if (!ReadCommon(entry))
                            return false;
                    }
                    else if (string.Equals(key, "appinfo", StringComparison.Ordinal) && depth == 0)
                    {
                        if (!ReadApp(entry, depth + 1))
                            return false;
                    }
                    else
                    {
                        if (!SkipBlock())
                            return false;
                    }
                }
            }

            private bool ReadCommon(AppInfoEntry entry)
            {
                while (true)
                {
                    byte type;
                    if (!U8(out type))
                        return false;
                    if (type == 8)
                        return true;
                    string key;
                    if (!Key(out key))
                        return false;
                    if (type == 1 && string.Equals(key, "name", StringComparison.Ordinal))
                    {
                        string s;
                        if (!CStr(out s))
                            return false;
                        entry.Name = s;
                    }
                    else if (type == 1 && string.Equals(key, "type", StringComparison.Ordinal))
                    {
                        string s;
                        if (!CStr(out s))
                            return false;
                        entry.Type = s;
                    }
                    else
                    {
                        if (!SkipValue(type))
                            return false;
                    }
                }
            }
        }
    }
}
