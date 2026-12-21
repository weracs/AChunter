using System;
using System.Collections.Generic;
using System.IO;

namespace Achunter.Core.Apps
{
    /// <summary>
    /// Yeni Steam appinfo shard formati (surum 42, appcache\appinfo\appinfo_XX.vdf).
    /// Baslik 44 bayt; ardindan sabit boyutlu indeks kayitlari, anahtar tablosu ve veri gelir.
    /// Burada yalnizca indeksten app id'leri okunur (veri bolumune dokunulmaz).
    /// </summary>
    public static class AppInfoShards
    {
        public const uint MagicV42 = 0x0756442A;
        private const int HeaderLen = 44;
        private const uint MaxApps = 1u << 20;
        private const uint MaxIndexSize = 64u << 20;

        public static List<uint> ReadAppIds(string appinfoDir)
        {
            List<uint> ids = new List<uint>();
            HashSet<uint> seen = new HashSet<uint>();
            string[] files;
            try { files = Directory.GetFiles(appinfoDir, "appinfo_*.vdf"); }
            catch { return ids; }

            foreach (string file in files)
            {
                try
                {
                    using (FileStream fs = File.OpenRead(file))
                    {
                        byte[] header = new byte[HeaderLen];
                        if (ReadExact(fs, header, HeaderLen) != HeaderLen)
                            continue;
                        if (BitConverter.ToUInt32(header, 0) != MagicV42)
                            continue;
                        uint appCount = BitConverter.ToUInt32(header, 16);
                        uint indexSize = BitConverter.ToUInt32(header, 20);
                        if (appCount > MaxApps || indexSize > MaxIndexSize)
                            continue;

                        byte[] index = new byte[indexSize];
                        if (ReadExact(fs, index, (int)indexSize) != indexSize)
                            continue;

                        int pos = 0;
                        for (uint i = 0; i < appCount; i++)
                        {
                            if (pos + 16 > index.Length)
                                break;
                            uint appId = BitConverter.ToUInt32(index, pos);
                            uint summarySize = BitConverter.ToUInt32(index, pos + 12);
                            if (summarySize > indexSize || pos + 16 + (int)summarySize > index.Length)
                                break;
                            pos += 16 + (int)summarySize;
                            if (appId != 0 && seen.Add(appId))
                                ids.Add(appId);
                        }
                    }
                }
                catch { }
            }
            return ids;
        }

        private static int ReadExact(Stream stream, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    break;
                offset += read;
            }
            return offset;
        }
    }
}
