using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Achunter.Core.Apps;
using Achunter.Core.Schema;
using Achunter.Core.Steam;
using Achunter.Core.Vdf;

namespace Achunter.Cli
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
            try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }

            if (args.Length == 0)
            {
                PrintUsage();
                return 1;
            }

            string cmd = args[0].ToLowerInvariant();
            try
            {
                switch (cmd)
                {
                    case "games":
                        return CmdGames();
                    case "schema":
                        return CmdSchema(ParseAppId(args, 1));
                    case "diag":
                        return CmdDiag();
                    case "ach":
                    case "achievements":
                        return CmdAchievements(ParseAppId(args, 1), args.Length > 2 ? args[2] : null);
                    case "unlock":
                        return CmdAchievementChange(ParseAppId(args, 1), args, true);
                    case "lock":
                        return CmdAchievementChange(ParseAppId(args, 1), args, false);
                    case "stats":
                        return CmdStats(ParseAppId(args, 1));
                    case "name":
                        return CmdName(ParseAppId(args, 1));
                    case "catalog":
                        return CmdCatalog();
                    case "json":
                        return CmdJson(args.Length > 1 ? args[1] : "games");
                    case "catalogfull":
                        return CmdCatalogFull(args.Length > 1 ? int.Parse(args[1]) : 3);
                    case "idle":
                        return CmdIdle(ParseAppId(args, 1));
                    case "kv":
                        return CmdDumpKv(args[1], args.Length > 2 ? int.Parse(args[2]) : 4);
                    case "schema-raw":
                        {
                            GameSchema s = GameSchema.Parse(File.ReadAllBytes(args[1]), "english");
                            Console.WriteLine("GameName: " + s.GameName);
                            Console.WriteLine("Basarim: " + s.Achievements.Count + ", Istatistik: " + s.Stats.Count);
                            return 0;
                        }
                    default:
                        PrintUsage();
                        return 1;
                }
            }
            catch (SteamException ex)
            {
                Console.Error.WriteLine("Steam hatasi: " + ex.Message);
                return 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Hata: " + ex.Message);
                return 2;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("ACHunter CLI");
            Console.WriteLine("Kullanim:");
            Console.WriteLine("  achunter-cli games                      Oyunlari listeler");
            Console.WriteLine("  achunter-cli schema <appid>             Basarim/istatistik semasini gosterir");
            Console.WriteLine("  achunter-cli diag                       Steam baglantisini test eder");
            Console.WriteLine("  achunter-cli ach <appid> [filtre]       Basarimlari durumlariyla listeler");
            Console.WriteLine("  achunter-cli unlock <appid> <isim...>   Basarim(lar)i acar");
            Console.WriteLine("  achunter-cli lock <appid> <isim...>     Basarim(lar)i kapatir");
            Console.WriteLine("  achunter-cli stats <appid>              Istatistik degerlerini gosterir");
            Console.WriteLine();
            Console.WriteLine("Steam istemcisi acik ve oturum acilmis olmalidir.");
        }

        private static uint ParseAppId(string[] args, int index)
        {
            if (args.Length <= index)
                throw new ArgumentException("appid gerekli");
            uint id;
            if (!uint.TryParse(args[index], out id))
                throw new ArgumentException("gecersiz appid: " + args[index]);
            return id;
        }

        private static string SteamPath()
        {
            string p = SteamLocator.FindSteamPath();
            if (string.IsNullOrEmpty(p))
                throw new Exception("Steam kurulumu bulunamadi.");
            return p;
        }

        private static int CmdGames()
        {
            List<GameEntry> games = AppCatalog.Load(SteamPath());
            Console.WriteLine(games.Count + " oyun/uygulama");
            Console.WriteLine();
            Console.WriteLine("{0,-10} {1,-9} {2,-7} {3}", "AppID", "Kurulu", "Sema", "Ad");
            foreach (GameEntry g in games)
            {
                Console.WriteLine("{0,-10} {1,-9} {2,-7} {3}", g.AppId, g.Installed ? "evet" : "-", g.HasSchema ? "var" : "-", g.DisplayName);
            }
            return 0;
        }

        private static int CmdSchema(uint appId)
        {
            GameSchema schema = GameSchema.Load(SteamPath(), appId, SteamLocator.GetSteamLanguage());
            if (schema == null)
            {
                Console.WriteLine("Sema bulunamadi: " + GameSchema.SchemaPath(SteamPath(), appId));
                return 1;
            }
            Console.WriteLine("App " + appId + ": " + schema.Achievements.Count + " basarim, " + schema.Stats.Count + " istatistik");
            Console.WriteLine();
            foreach (AchievementDef a in schema.Achievements)
            {
                Console.WriteLine("[{0}] {1,-28} {2}{3}", a.Hidden ? "gizli" : "acik", a.ApiName, a.DisplayName,
                    string.IsNullOrEmpty(a.Description) ? "" : " - " + a.Description);
            }
            if (schema.Stats.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Istatistikler:");
                foreach (StatDef s in schema.Stats)
                    Console.WriteLine("  {0,-30} {1}{2}", s.ApiName, s.TypeName, s.IncrementOnly ? " (artirmali)" : "");
            }
            return 0;
        }

        private static int CmdDiag()
        {
            string steamPath = SteamPath();
            Console.WriteLine("Steam: " + steamPath);
            using (SteamConnection conn = SteamConnection.Connect(steamPath))
            {
                Console.WriteLine("Baglandi. Pipe=" + conn.Pipe + " User=" + conn.User);
                Console.WriteLine("Vtable cozumleme:");
                foreach (string line in conn.Stats.Log)
                    Console.WriteLine("  " + line);

                uint[] owned = conn.ListOwnedApps();
                Console.WriteLine();
                Console.WriteLine("Sahip olunan uygulama: " + owned.Length);
                int shown = 0;
                foreach (uint id in owned)
                {
                    string appName = conn.GetAppName(id);
                    if (!string.IsNullOrEmpty(appName))
                    {
                        Console.WriteLine("  " + id + " = " + appName);
                        if (++shown >= 5)
                            break;
                    }
                }

                List<GameEntry> games = AppCatalog.Load(steamPath);
                GameEntry first = null;
                foreach (GameEntry g in games)
                {
                    if (g.Installed && g.HasSchema) { first = g; break; }
                }
                if (first != null)
                {
                    Console.WriteLine();
                    Console.WriteLine("Deneme: " + first.DisplayName + " (" + first.AppId + ")");
                    bool loaded = conn.LoadApp(first.AppId, 3000);
                    Console.WriteLine("LoadApp: " + loaded);
                    Console.WriteLine("NumAchievements: " + conn.Stats.GetNumAchievements(first.AppId));
                    Console.WriteLine("NumAchieved: " + conn.Stats.GetNumAchievedAchievements(first.AppId));

                    string firstName = conn.Stats.GetAchievementName(first.AppId, 0);
                    Console.WriteLine("Ilk basarim: " + firstName);
                    ulong call = conn.Stats.RequestGlobalAchievementPercentages(first.AppId);
                    Console.WriteLine("Global yuzde cagrisi: " + call);
                    if (call != 0 && firstName != null)
                    {
                        using (CallbackPump pump = conn.CreateCallbackPump())
                        {
                            bool ready = pump.WaitForGlobalAchievementPercentages(first.AppId, call, 2000);
                            Console.WriteLine("Global yuzde hazir: " + ready);
                        }
                        float pct;
                        bool ok = conn.Stats.GetAchievementAchievedPercent(first.AppId, firstName, out pct);
                        Console.WriteLine("Yuzde: " + ok + " " + pct.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    }
                }
            }
            return 0;
        }

        private static int CmdAchievements(uint appId, string filter)
        {
            string steamPath = SteamPath();
            GameSchema schema = GameSchema.Load(steamPath, appId, SteamLocator.GetSteamLanguage());
            if (schema == null)
            {
                Console.WriteLine("Sema bulunamadi.");
                return 1;
            }
            using (SteamConnection conn = SteamConnection.Connect(steamPath))
            {
                bool loaded = conn.LoadApp(appId, 3000);
                Console.WriteLine("Veri yuklendi: " + loaded);
                Console.WriteLine("NumAchievements: " + conn.Stats.GetNumAchievements(appId));
                Console.WriteLine();
                int achievedCount = 0;
                foreach (AchievementDef a in schema.Achievements)
                {
                    if (!string.IsNullOrEmpty(filter) &&
                        a.ApiName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                        (a.DisplayName ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    bool achieved;
                    uint unlockTime;
                    bool ok = conn.Stats.GetAchievement(appId, a.ApiName, out achieved, out unlockTime);
                    if (achieved) achievedCount++;
                    string time = achieved && unlockTime > 0
                        ? DateTimeOffset.FromUnixTimeSeconds(unlockTime).LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                        : "";
                    Console.WriteLine("{0} {1,-30} {2,-40} {3}", achieved ? "[X]" : "[ ]", a.ApiName, a.DisplayName, time);
                }
                Console.WriteLine();
                Console.WriteLine("Acilmis: " + achievedCount + " / " + schema.Achievements.Count);
            }
            return 0;
        }

        private static int CmdAchievementChange(uint appId, string[] args, bool unlock)
        {
            if (args.Length < 3)
                throw new ArgumentException("basarim adi gerekli");
            string steamPath = SteamPath();
            using (SteamConnection conn = SteamConnection.Connect(steamPath))
            {
                conn.LoadApp(appId, 3000);
                int changed = 0;
                for (int i = 2; i < args.Length; i++)
                {
                    string name = args[i];
                    bool ok = unlock ? conn.Stats.SetAchievement(appId, name) : conn.Stats.ClearAchievement(appId, name);
                    Console.WriteLine((unlock ? "ac " : "kapat ") + name + ": " + (ok ? "tamam" : "BASARISIZ"));
                    if (ok) changed++;
                }
                bool stored = conn.Stats.StoreStats(appId);
                Console.WriteLine("StoreStats: " + stored);
                using (CallbackPump pump = conn.CreateCallbackPump())
                    pump.PumpFor(500);
                Console.WriteLine(changed + " basarim degisti.");
            }
            return 0;
        }

        private static int CmdName(uint appId)
        {
            using (SteamConnection conn = SteamConnection.Connect(SteamPath()))
            {
                string name = conn.GetAppName(appId);
                Console.WriteLine(name ?? "(isim yok)");
            }
            return 0;
        }

        /// <summary>Betikleme icin JSON ciktisi: "json games".</summary>
        private static int CmdJson(string what)
        {
            if (what != "games")
            {
                Console.Error.WriteLine("Kullanim: achunter-cli json games");
                return 1;
            }
            List<GameEntry> games = AppCatalog.Load(SteamPath());
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append('[');
            bool first = true;
            foreach (GameEntry g in games)
            {
                if (!first)
                    sb.Append(',');
                first = false;
                sb.Append("{\"appid\":").Append(g.AppId)
                  .Append(",\"name\":\"").Append(JsonEscape(g.DisplayName)).Append('"')
                  .Append(",\"installed\":").Append(g.Installed ? "true" : "false")
                  .Append(",\"schema\":").Append(g.HasSchema ? "true" : "false")
                  .Append('}');
            }
            sb.Append(']');
            Console.WriteLine(sb.ToString());
            return 0;
        }

        private static string JsonEscape(string s)
        {
            if (s == null)
                return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32)
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private static int CmdCatalog()
        {
            string cache = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ACHunter", "catalog.xml");
            List<uint> ids = SteamCatalog.GetAllAppIds(SteamPath(), cache, false);
            Console.WriteLine(ids.Count + " uygulama (katalog)");
            return 0;
        }

        private static int CmdIdle(uint appId)
        {
            // Steam, SteamAppId ortam degiskeni ayarli bir surec baglaninca
            // hesabi o uygulamayi oynuyor gibi gosterir. Surec yasadigi surece surer.
            Environment.SetEnvironmentVariable("SteamAppId", appId.ToString(CultureInfo.InvariantCulture));
            using (SteamConnection conn = SteamConnection.Connect(SteamPath()))
            {
                Console.WriteLine("IDLE " + appId + " (durdurmak icin sureci kapat)");
                Console.Out.Flush();
                System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);
            }
            return 0;
        }

        private static int CmdCatalogFull(int pages)
        {
            List<uint> ids = SteamCatalog.CrawlStoreCatalog(
                delegate(int done, int total) { Console.Write("\r" + done + " / " + total); },
                100, pages);
            Console.WriteLine();
            Console.WriteLine(ids.Count + " uygulama (" + pages + " sayfa)");
            for (int i = 0; i < Math.Min(10, ids.Count); i++)
                Console.Write(ids[i] + " ");
            Console.WriteLine();
            return 0;
        }

        private static int CmdStats(uint appId)
        {
            string steamPath = SteamPath();
            GameSchema schema = GameSchema.Load(steamPath, appId, SteamLocator.GetSteamLanguage());
            using (SteamConnection conn = SteamConnection.Connect(steamPath))
            {
                bool loaded = conn.LoadApp(appId, 3000);
                Console.WriteLine("Veri yuklendi: " + loaded);
                if (schema == null)
                {
                    Console.WriteLine("Sema bulunamadi; istatistik adlari bilinmiyor.");
                    return 1;
                }
                foreach (StatDef s in schema.Stats)
                {
                    if (s.IsFloat)
                    {
                        float v;
                        bool ok = conn.Stats.GetStatFloat(appId, s.ApiName, out v);
                        Console.WriteLine("{0,-30} = {1} ({2})", s.ApiName, ok ? v.ToString(CultureInfo.InvariantCulture) : "?", s.TypeName);
                    }
                    else
                    {
                        int v;
                        bool ok = conn.Stats.GetStatInt(appId, s.ApiName, out v);
                        Console.WriteLine("{0,-30} = {1} ({2})", s.ApiName, ok ? v.ToString(CultureInfo.InvariantCulture) : "?", s.TypeName);
                    }
                }
            }
            return 0;
        }

        private static int CmdDumpKv(string path, int maxDepth)
        {
            byte[] data = File.ReadAllBytes(path);
            int pos = 0;
            int digits = 0;
            while (digits < data.Length && digits < 16 && data[digits] >= (byte)'0' && data[digits] <= (byte)'9')
                digits++;
            if (digits > 0 && digits < data.Length && data[digits] == 0)
            {
                Console.WriteLine("appid on eki: " + System.Text.Encoding.ASCII.GetString(data, 0, digits));
                pos = digits + 1;
            }
            KvNode root = KvBinary.ParseFirst(data, ref pos);
            foreach (KvNode child in root.Children)
                DumpNode(child, 0, maxDepth);
            Console.WriteLine("okunan konum: " + pos + " / " + data.Length);
            return 0;
        }

        private static void DumpNode(KvNode node, int depth, int maxDepth)
        {
            string indent = new string(' ', depth * 2);
            if (node.Children.Count > 0)
            {
                Console.WriteLine(indent + node.Name + " {");
                if (depth < maxDepth)
                {
                    int printed = 0;
                    foreach (KvNode c in node.Children)
                    {
                        if (printed++ >= 60)
                        {
                            Console.WriteLine(indent + "  ... (" + node.Children.Count + " cocuk)");
                            break;
                        }
                        DumpNode(c, depth + 1, maxDepth);
                    }
                }
                else
                {
                    Console.WriteLine(indent + "  ... " + node.Children.Count + " cocuk");
                }
                Console.WriteLine(indent + "}");
            }
            else
            {
                Console.WriteLine(indent + node.Name + " = " + node.AsString("") + " [" + node.Type + "]");
            }
        }
    }
}
