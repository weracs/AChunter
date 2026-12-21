using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using Achunter.Core.Wishlist;

internal static class WishTest
{
    private static void Main()
    {
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
        string browser = ChromiumLogin.FindBrowser();
        Console.WriteLine("tarayici: " + browser);
        if (browser == null)
            return;
        string profile = Path.Combine(Path.GetTempPath(), "achunter-wishtest");
        Process process = ChromiumLogin.Launch(browser, profile, 9223);
        try
        {
            string target = ChromiumLogin.FindPageTarget(9223, 20000);
            Console.WriteLine("hedef: " + (target == null ? "BULUNAMADI" : target));
            if (target != null)
            {
                SteamCookies cookies = ChromiumLogin.ExtractCookies(target);
                Console.WriteLine("cerezler: " + (cookies == null ? "yok (giris yapilmamis - beklenen)" : cookies.SteamId));
            }
        }
        finally
        {
            try { process.CloseMainWindow(); } catch { }
            System.Threading.Thread.Sleep(1500);
            try { if (!process.HasExited) process.Kill(); } catch { }
        }
    }
}
