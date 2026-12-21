using System;
using System.Collections.Generic;
using System.IO;
using Achunter.Core.Vdf;
using Microsoft.Win32;

namespace Achunter.Core.Steam
{
    public static class SteamLocator
    {
        /// <summary>Steam kurulum klasorunu bulur.</summary>
        public static string FindSteamPath()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (k != null)
                    {
                        string p = k.GetValue("SteamPath") as string;
                        if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
                            return p.Replace('/', '\\');
                    }
                }
            }
            catch { }

            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                {
                    if (k != null)
                    {
                        string p = k.GetValue("InstallPath") as string;
                        if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
                            return p;
                    }
                }
            }
            catch { }

            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Valve\Steam"))
                {
                    if (k != null)
                    {
                        string p = k.GetValue("InstallPath") as string;
                        if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
                            return p;
                    }
                }
            }
            catch { }

            string[] candidates =
            {
                @"C:\Program Files (x86)\Steam",
                @"C:\Program Files\Steam"
            };
            foreach (string c in candidates)
            {
                if (Directory.Exists(c))
                    return c;
            }
            return null;
        }

        /// <summary>Kutuphane klasorlerindeki steamapps yollarini dondurur.</summary>
        public static List<string> FindLibraryFolders(string steamPath)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(steamPath))
                return result;

            string main = Path.Combine(steamPath, "steamapps");
            if (Directory.Exists(main))
                result.Add(main);

            string lf = Path.Combine(main, "libraryfolders.vdf");
            if (!File.Exists(lf))
                return result;

            try
            {
                KvNode root = KvText.ParseFile(lf);
                KvNode libs = root.Get("libraryfolders") ?? root.Get("LibraryFolders");
                if (libs == null)
                    return result;
                foreach (KvNode entry in libs.Children)
                {
                    if (entry.Children.Count > 0)
                    {
                        // yeni format: "0" { path "D:\\Steam" ... }
                        string path = entry.GetString("path", null);
                        if (path != null)
                        {
                            string sa = Path.Combine(path, "steamapps");
                            if (Directory.Exists(sa) && !result.Contains(sa))
                                result.Add(sa);
                        }
                    }
                    else
                    {
                        // eski format: "1" "D:\\Steam"
                        string path = entry.StringValue;
                        if (!string.IsNullOrEmpty(path))
                        {
                            string sa = Path.Combine(path, "steamapps");
                            if (Directory.Exists(sa) && !result.Contains(sa))
                                result.Add(sa);
                        }
                    }
                }
            }
            catch { }
            return result;
        }

        /// <summary>Mimariye uygun steamclient kutuphanesi.</summary>
        public static string FindSteamClientDll(string steamPath)
        {
            if (string.IsNullOrEmpty(steamPath))
                return null;
            // 64-bit surecteyiz: steamclient64.dll tercih edilir
            string dll64 = Path.Combine(steamPath, "steamclient64.dll");
            if (IntPtr.Size == 8 && File.Exists(dll64))
                return dll64;
            string dll32 = Path.Combine(steamPath, "steamclient.dll");
            if (File.Exists(dll32))
                return dll32;
            if (File.Exists(dll64))
                return dll64;
            return null;
        }

        /// <summary>Steam dil ayari (ornek: "turkish", "english").</summary>
        public static string GetSteamLanguage()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (k != null)
                    {
                        string lang = k.GetValue("Language") as string;
                        if (!string.IsNullOrEmpty(lang))
                            return lang.ToLowerInvariant();
                    }
                }
            }
            catch { }
            return "english";
        }
    }
}
