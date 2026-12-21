using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Achunter.Core.Vdf;

namespace Achunter.Core.Schema
{
    public sealed class AchievementDef
    {
        public string ApiName;
        public string DisplayName;
        public string Description;
        public bool Hidden;
        public string IconHash;
        public string IconGrayHash;
        public string Group;
        public int Order;

        public override string ToString()
        {
            return ApiName + " - " + DisplayName;
        }
    }

    public sealed class StatDef
    {
        public string ApiName;
        public string DisplayName;
        public string TypeName; // "int" / "float"
        public bool IncrementOnly;
        public bool Hidden;
        public string Group;
        public string DefaultValue;

        public bool IsFloat
        {
            get { return string.Equals(TypeName, "float", StringComparison.OrdinalIgnoreCase); }
        }

        public override string ToString()
        {
            return ApiName + " (" + TypeName + ")";
        }
    }

    /// <summary>
    /// appcache\stats\UserGameStatsSchema_&lt;appid&gt;.bin dosyasini okur.
    /// Dosya: appid (cstring) + ikili VDF ("stats" koku).
    /// </summary>
    public sealed class GameSchema
    {
        public uint AppId;
        public string GameName;
        public List<AchievementDef> Achievements = new List<AchievementDef>();
        public List<StatDef> Stats = new List<StatDef>();
        private Dictionary<string, AchievementDef> _achievementsByApi = new Dictionary<string, AchievementDef>(StringComparer.Ordinal);

        public AchievementDef FindAchievement(string apiName)
        {
            AchievementDef a;
            return _achievementsByApi.TryGetValue(apiName, out a) ? a : null;
        }

        public static string SchemaPath(string steamPath, uint appId)
        {
            return Path.Combine(steamPath, "appcache", "stats", "UserGameStatsSchema_" + appId + ".bin");
        }

        /// <summary>Basarim ikonunun yerel yolu (appcache\achievementscache\&lt;appid&gt;\&lt;hash&gt;).</summary>
        public static string IconPath(string steamPath, uint appId, string hash)
        {
            if (string.IsNullOrEmpty(steamPath) || string.IsNullOrEmpty(hash))
                return null;
            string name = hash;
            int dot = name.LastIndexOf('.');
            if (dot > 0)
                name = name.Substring(0, dot);
            return Path.Combine(steamPath, "appcache", "achievementscache", appId.ToString(), name);
        }

        public static GameSchema Load(string steamPath, uint appId, string language)
        {
            string path = SchemaPath(steamPath, appId);
            if (!File.Exists(path))
                return null;
            GameSchema schema = Parse(File.ReadAllBytes(path), language);
            if (schema != null)
                schema.AppId = appId;
            return schema;
        }

        public static GameSchema Parse(byte[] data, string language)
        {
            if (data == null || data.Length < 8)
                return null;
            if (string.IsNullOrEmpty(language))
                language = "english";

            int pos = 0;
            GameSchema schema = new GameSchema();

            KvNode root = KvBinary.ParseFirst(data, ref pos);
            KvNode app = root.Children.Count > 0 ? root.Children[0] : root;
            uint appId;
            if (uint.TryParse(app.Name, out appId))
                schema.AppId = appId;

            KvNode stats = app.Get("stats") ?? app;
            schema.GameName = app.GetString("gamename", null);
            foreach (KvNode group in stats.Children)
            {
                string groupType = group.GetString("type", "");
                KvNode bits = group.Get("bits");
                if (bits != null && (string.Equals(groupType, "ACHIEVEMENTS", StringComparison.OrdinalIgnoreCase) || LooksLikeAchievements(bits)))
                {
                    int order = 0;
                    foreach (KvNode ach in bits.Children)
                    {
                        AchievementDef def = new AchievementDef();
                        def.ApiName = ach.GetString("name", ach.Name);
                        def.Hidden = ach.GetInt("hidden", 0) != 0;
                        def.IconHash = ach.GetString("icon", "");
                        def.IconGrayHash = ach.GetString("icon_gray", "");
                        def.Group = group.Name;
                        def.Order = order++;

                        KvNode display = ach.Get("display");
                        if (display != null)
                        {
                            def.DisplayName = Localized(display.Get("name"), language);
                            def.Description = Localized(display.Get("desc"), language);
                            if (display.GetInt("hidden", 0) != 0)
                                def.Hidden = true;
                            if (display.Has("icon"))
                                def.IconHash = display.GetString("icon", "");
                            if (display.Has("icon_gray"))
                                def.IconGrayHash = display.GetString("icon_gray", "");
                        }
                        if (string.IsNullOrEmpty(def.DisplayName))
                            def.DisplayName = def.ApiName;

                        if (!string.IsNullOrEmpty(def.ApiName) && !schema._achievementsByApi.ContainsKey(def.ApiName))
                        {
                            schema.Achievements.Add(def);
                            schema._achievementsByApi[def.ApiName] = def;
                        }
                    }
                }
                else
                {
                    // Tek istatistik tanimi: grup dogrudan "name"/"type" alanlarini tasir
                    // (bazi semalarda "bits" altinda da olabilir).
                    List<KvNode> statNodes = new List<KvNode>();
                    if (bits != null && bits.Children.Count > 0)
                    {
                        foreach (KvNode s in bits.Children)
                            statNodes.Add(s);
                    }
                    else if (group.Has("name"))
                    {
                        statNodes.Add(group);
                    }

                    foreach (KvNode stat in statNodes)
                    {
                        StatDef def = new StatDef();
                        def.ApiName = stat.GetString("name", stat.Name);
                        def.TypeName = stat.GetString("type", groupType);
                        def.IncrementOnly = stat.GetInt("incrementonly", 0) != 0;
                        def.Hidden = stat.GetInt("hidden", 0) != 0;
                        def.DefaultValue = stat.GetString("default", "");
                        def.Group = group.Name;

                        KvNode display = stat.Get("display");
                        if (display != null)
                            def.DisplayName = Localized(display.Get("name"), language);
                        if (string.IsNullOrEmpty(def.DisplayName))
                            def.DisplayName = def.ApiName;

                        if (string.IsNullOrEmpty(def.TypeName))
                            def.TypeName = "int";

                        if (!string.IsNullOrEmpty(def.ApiName))
                            schema.Stats.Add(def);
                    }
                }
            }
            return schema;
        }

        private static bool LooksLikeAchievements(KvNode bits)
        {
            foreach (KvNode child in bits.Children)
            {
                if (child.Get("display") != null || child.Get("icon") != null || child.Get("icon_gray") != null)
                    return true;
            }
            return false;
        }

        private static string Localized(KvNode display, string language)
        {
            if (display == null)
                return null;
            string value = display.GetString(language, null);
            if (value == null)
                value = display.GetString("english", null);
            if (value == null && display.Children.Count > 0)
                value = display.Children[0].AsString(null);
            return value;
        }
    }
}
