using System;
using System.IO;
using System.Net;

internal static class HttpTest
{
    private static void Main()
    {
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
        string url = "https://cdn.akamai.steamstatic.com/steamcommunity/public/images/apps/105600/0fbb33098c9da39d1d4771d8209afface9c46e81.jpg";
        try
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 8000;
            req.ReadWriteTimeout = 8000;
            req.UserAgent = "ACHunter/1.0";
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (FileStream fs = File.Create(Path.Combine(Path.GetTempPath(), "icon-test.jpg")))
                s.CopyTo(fs);
            Console.WriteLine("OK");
        }
        catch (Exception ex)
        {
            Console.WriteLine("HATA: " + ex);
        }
    }
}
