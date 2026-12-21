using System;
using System.Collections.Generic;
using System.IO;
using Achunter.Core.Steam;
using Achunter.Core.Schema;
using Achunter.Core.Vdf;

namespace Achunter.Core.Apps
{
    public sealed class GameEntry
    {
        public uint AppId;
        public string Name;
        public string InstallDir;
        public bool Installed;
        public bool Owned;
        public uint AchTotal;
        public uint AchUnlocked;
        public bool HasCounts;
        public long SizeOnDisk;
        public string LibraryPath;
        public bool HasSchema;
        public string Type;

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrEmpty(Name))
                    return Name;
                return "App " + AppId;
            }
        }

        public override string ToString()
        {
            return DisplayName + " (" + AppId + ")";
        }
    }

    /// <summary>Steam kutuphanesindeki oyunlari ve basarim semalari olan appleri toplar.</summary>
    public static class AppCatalog
    {
        public static List<GameEntry> Load(string steamPath)
        {
            return Load(steamPath, null);
        }

        public static List<GameEntry> Load(string steamPath, IList<uint> ownedAppIds)
        {
            List<GameEntry> games = new List<GameEntry>();
            Dictionary<uint, GameEntry> byId = new Dictionary<uint, GameEntry>();
            HashSet<uint> wanted = new HashSet<uint>();

            // 1) Kurulu oyunlar (appmanifest_*.acf)
            if (!string.IsNullOrEmpty(steamPath))
            {
                List<string> libraries = SteamLocator.FindLibraryFolders(steamPath);
                foreach (string steamapps in libraries)
                {
                    string[] manifests;
                    try { manifests = Directory.GetFiles(steamapps, "appmanifest_*.acf"); }
                    catch { continue; }

                    foreach (string manifest in manifests)
                    {
                        try
                        {
                            KvNode root = KvText.ParseFile(manifest);
                            KvNode state = root.Get("AppState");
                            if (state == null)
                                continue;
                            uint appId = ParseUInt(state.GetString("appid", "0"));
                            if (appId == 0)
                                continue;
                            GameEntry entry;
                            if (!byId.TryGetValue(appId, out entry))
                            {
                                entry = new GameEntry();
                                entry.AppId = appId;
                                byId[appId] = entry;
                                games.Add(entry);
                            }
                            entry.Installed = true;
                            entry.Name = state.GetString("name", entry.Name);
                            entry.InstallDir = state.GetString("installdir", entry.InstallDir);
                            entry.LibraryPath = steamapps;
                            long size;
                            if (long.TryParse(state.GetString("SizeOnDisk", "0"), out size))
                                entry.SizeOnDisk = size;
                            wanted.Add(appId);
                        }
                        catch { }
                    }
                }
            }

            // 2) Basarim semasi bulunan appler (oynanmis oyunlarin cogu)
            if (!string.IsNullOrEmpty(steamPath))
            {
                string statsDir = Path.Combine(steamPath, "appcache", "stats");
                if (Directory.Exists(statsDir))
                {
                    string[] files;
                    try { files = Directory.GetFiles(statsDir, "UserGameStatsSchema_*.bin"); }
                    catch { files = new string[0]; }
                    foreach (string file in files)
                    {
                        uint appId = ParseSchemaAppId(file);
                        if (appId == 0)
                            continue;
                        wanted.Add(appId);
                        GameEntry entry;
                        if (!byId.TryGetValue(appId, out entry))
                        {
                            entry = new GameEntry();
                            entry.AppId = appId;
                            byId[appId] = entry;
                            games.Add(entry);
                        }
                        entry.HasSchema = true;
                    }
                }
            }

            // 3) Adlari eski duz appinfo.vdf'den tamamla (yeni Steam surumleri
            //    appinfo'yu parcali ve farkli bir formatta tutar; o durumda
            //    adlar Steam'e baglaninca ISteamAppList uzerinden alinir)
            if (!string.IsNullOrEmpty(steamPath))
            {
                try
                {
                    string appinfo = Path.Combine(steamPath, "appcache", "appinfo.vdf");
                    if (File.Exists(appinfo))
                    {
                        Dictionary<uint, AppInfoEntry> infos = AppInfoReader.Read(appinfo, wanted);
                        foreach (KeyValuePair<uint, AppInfoEntry> pair in infos)
                        {
                            GameEntry entry;
                            if (byId.TryGetValue(pair.Key, out entry))
                            {
                                if (string.IsNullOrEmpty(entry.Name))
                                    entry.Name = pair.Value.Name;
                                entry.Type = pair.Value.Type;
                            }
                        }
                    }
                }
                catch { }
            }

            // 4) Sahip olunan tum uygulamalar (Steam'den gelen abonelik listesi)
            if (ownedAppIds != null)
            {
                foreach (uint id in ownedAppIds)
                {
                    if (id == 0)
                        continue;
                    GameEntry entry;
                    if (!byId.TryGetValue(id, out entry))
                    {
                        entry = new GameEntry();
                        entry.AppId = id;
                        byId[id] = entry;
                        games.Add(entry);
                    }
                    entry.Owned = true;
                }
            }

            games.Sort(delegate(GameEntry a, GameEntry b)
            {
                if (a.Installed != b.Installed)
                    return a.Installed ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
            });
            return games;
        }

        public static string SchemaPath(string steamPath, uint appId)
        {
            if (string.IsNullOrEmpty(steamPath))
                return null;
            return Path.Combine(steamPath, "appcache", "stats", "UserGameStatsSchema_" + appId + ".bin");
        }

        private static uint ParseSchemaAppId(string file)
        {
            try
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string digits = name.Substring("UserGameStatsSchema_".Length);
                uint id;
                return uint.TryParse(digits, out id) ? id : 0;
            }
            catch { return 0; }
        }

        private static uint ParseUInt(string s)
        {
            uint v;
            return uint.TryParse(s, out v) ? v : 0;
        }
    }
}
