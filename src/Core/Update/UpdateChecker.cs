using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace Achunter.Core.Update
{
    public sealed class UpdateInfo
    {
        public string LatestVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string ReleaseName { get; set; }
        public string AssetUrl { get; set; }
        public string AssetName { get; set; }
    }

    /// <summary>GitHub Releases uzerinden yeni surum kontrolu.</summary>
    public static class UpdateChecker
    {
        /// <summary>Calisan exe'nin gercek surumu (AssemblyVersion).</summary>
        public static string CurrentVersion
        {
            get
            {
                try
                {
                    System.Reflection.Assembly entry = System.Reflection.Assembly.GetEntryAssembly();
                    if (entry == null)
                        return "0.0.0";
                    return entry.GetName().Version.ToString(3);
                }
                catch
                {
                    return "0.0.0";
                }
            }
        }
        public const string Repository = "weracs/ACHunter";

        public static UpdateInfo Check()
        {
            string url = "https://api.github.com/repos/" + Repository + "/releases/latest";
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "ACHunter/" + CurrentVersion;
            request.Accept = "application/vnd.github+json";
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                string json = reader.ReadToEnd();
                Dictionary<string, object> map =
                    new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (map == null)
                    return null;

                UpdateInfo info = new UpdateInfo();
                object value;
                if (map.TryGetValue("tag_name", out value))
                    info.LatestVersion = Convert.ToString(value);
                if (map.TryGetValue("html_url", out value))
                    info.DownloadUrl = Convert.ToString(value);
                if (map.TryGetValue("name", out value))
                    info.ReleaseName = Convert.ToString(value);

                object assetsValue;
                if (map.TryGetValue("assets", out assetsValue))
                {
                    object[] assets = assetsValue as object[];
                    if (assets != null)
                    {
                        foreach (object asset in assets)
                        {
                            Dictionary<string, object> entry = asset as Dictionary<string, object>;
                            if (entry == null)
                                continue;
                            string name = entry.ContainsKey("name") ? Convert.ToString(entry["name"]) : null;
                            string assetUrl = entry.ContainsKey("browser_download_url")
                                ? Convert.ToString(entry["browser_download_url"])
                                : null;
                            if (string.IsNullOrEmpty(assetUrl))
                                continue;
                            bool isExe = name != null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
                            if (info.AssetUrl == null || isExe)
                            {
                                info.AssetName = name;
                                info.AssetUrl = assetUrl;
                                if (isExe)
                                    break;
                            }
                        }
                    }
                }
                return info;
            }
        }

        public static bool IsNewer(string latest)
        {
            if (string.IsNullOrEmpty(latest))
                return false;
            latest = latest.Trim().TrimStart('v', 'V');
            Version remote;
            if (!Version.TryParse(latest, out remote))
                return false;
            Version local;
            if (!Version.TryParse(CurrentVersion, out local))
                return true;
            return remote > local;
        }
    }
}
