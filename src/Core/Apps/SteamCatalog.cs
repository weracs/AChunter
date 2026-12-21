using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace Achunter.Core.Apps
{
    /// <summary>Tum Steam katalogundaki app id'leri (oyunlar, DLC, araclar...).</summary>
    public static class SteamCatalog
    {
        private const string GamesXmlUrl = "https://raw.githubusercontent.com/PaulCombal/steam-app-list/list/games.xml";

        /// <summary>
        /// Once yerel appinfo shard'larindan okur; yoksa halka acik oyun listesini
        /// indirip onbellekler (yalnizca oyunlar).
        /// </summary>
        public static List<uint> GetAllAppIds(string steamPath, string cachePath, bool forceRefresh)
        {
            if (!string.IsNullOrEmpty(steamPath))
            {
                string dir = Path.Combine(steamPath, "appcache", "appinfo");
                if (Directory.Exists(dir))
                {
                    List<uint> local = AppInfoShards.ReadAppIds(dir);
                    if (local.Count > 0)
                        return local;
                }
            }

            string xml = null;
            try
            {
                if (!forceRefresh && File.Exists(cachePath) &&
                    (DateTime.UtcNow - File.GetLastWriteTimeUtc(cachePath)).TotalDays < 7)
                    xml = File.ReadAllText(cachePath);
            }
            catch { }

            if (string.IsNullOrEmpty(xml))
            {
                xml = HttpGet(GamesXmlUrl);
                if (string.IsNullOrEmpty(xml))
                    throw new Exception("Steam catalog could not be loaded (no appinfo shards and no internet list).");
                string dir = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(cachePath, xml);
            }

            List<uint> ids = new List<uint>();
            HashSet<uint> seen = new HashSet<uint>();
            const string openTag = "<game";
            const string closeTag = "</game>";
            int index = 0;
            while (true)
            {
                index = xml.IndexOf(openTag, index, StringComparison.Ordinal);
                if (index < 0)
                    break;
                int gt = xml.IndexOf('>', index);
                int end = gt < 0 ? -1 : xml.IndexOf(closeTag, gt, StringComparison.Ordinal);
                if (end < 0)
                    break;
                uint id;
                string number = xml.Substring(gt + 1, end - gt - 1).Trim();
                if (uint.TryParse(number, out id) && id > 0 && seen.Add(id))
                    ids.Add(id);
                index = end + closeTag.Length;
            }
            return ids;
        }

        /// <summary>
        /// Magaza aramasindan tum katalogdaki app id'leri toplar (yavas, tek seferlik).
        /// </summary>
        public static List<uint> CrawlStoreCatalog(Action<int, int> progress, int delayMs, int maxPages)
        {
            const int pageSize = 100;
            const string marker = "data-ds-appid=";
            List<uint> ids = new List<uint>();
            HashSet<uint> seen = new HashSet<uint>();
            int total = -1;

            for (int page = 0; page < maxPages; page++)
            {
                int start = page * pageSize;
                string url = "https://store.steampowered.com/search/results/?query&start=" + start +
                             "&count=" + pageSize + "&infinite=1&json=1";
                string json = HttpGet(url);
                if (json == null)
                    break;

                if (total < 0)
                {
                    int ti = json.IndexOf("\"total_count\":", StringComparison.Ordinal);
                    if (ti >= 0)
                    {
                        ti += "\"total_count\":".Length;
                        int ts = ti;
                        while (ti < json.Length && json[ti] >= '0' && json[ti] <= '9')
                            ti++;
                        int parsed;
                        if (int.TryParse(json.Substring(ts, ti - ts), out parsed))
                            total = parsed;
                    }
                }

                int added = 0;
                int index = 0;
                while (true)
                {
                    index = json.IndexOf(marker, index, StringComparison.Ordinal);
                    if (index < 0)
                        break;
                    index += marker.Length;
                    while (index < json.Length && (json[index] == '\\' || json[index] == '"'))
                        index++;
                    int quote = json.IndexOf('"', index);
                    if (quote < 0)
                        break;
                    string value = json.Substring(index, quote - index).TrimEnd('\\');
                    foreach (string part in value.Split(','))
                    {
                        uint id;
                        if (uint.TryParse(part.Trim(), out id) && id > 0 && seen.Add(id))
                        {
                            ids.Add(id);
                            added++;
                        }
                    }
                    index = quote + 1;
                }

                if (progress != null)
                    progress(ids.Count, total);
                if (added == 0 && start > 0)
                    break;
                if (total > 0 && start + pageSize >= total)
                    break;
                if (delayMs > 0)
                    System.Threading.Thread.Sleep(delayMs);
            }
            return ids;
        }

        private static string HttpGet(string url)
        {
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Timeout = 30000;
                request.ReadWriteTimeout = 30000;
                request.UserAgent = "ACHunter/1.0";
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            catch
            {
                return null;
            }
        }
    }
}
