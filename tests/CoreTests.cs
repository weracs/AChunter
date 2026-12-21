using System;
using System.Collections.Generic;
using System.IO;
using Achunter.Core.Apps;
using Achunter.Core.Backup;
using Achunter.Core.History;
using Achunter.Core.Schedule;
using Achunter.Core.Update;
using Achunter.Core.Vdf;

/// <summary>Cekirdek icin bagimlilik gerektirmeyen birim testleri.</summary>
internal static class CoreTests
{
    private static int _failures;

    private static void Check(bool condition, string name)
    {
        Console.WriteLine((condition ? "OK   " : "FAIL ") + name);
        if (!condition)
            _failures++;
    }

    private static int Main()
    {
        TestVdfText();
        TestVdfBinary();
        TestBackup();
        TestHistory();
        TestSchedule();
        TestNameCache();
        TestUpdateCheck();
        Console.WriteLine();
        Console.WriteLine(_failures == 0 ? "Tum testler gecti." : _failures + " test basarisiz.");
        return _failures == 0 ? 0 : 1;
    }

    private static void TestVdfText()
    {
        KvNode root = KvText.Parse("\"AppState\" { \"appid\" \"440\" \"name\" \"TF2\" }");
        KvNode state = root.Get("AppState");
        Check(state != null && state.GetString("appid", "") == "440", "metin VDF: appid");
        Check(state.GetString("name", "") == "TF2", "metin VDF: isim");
    }

    private static void TestVdfBinary()
    {
        // { "a" { "b" "c" } }
        byte[] data = { 0, (byte)'a', 0, 1, (byte)'b', 0, (byte)'c', 0, 8, 8 };
        int pos = 0;
        KvNode root = KvBinary.Parse(data, ref pos);
        KvNode a = root.Get("a");
        Check(a != null && a.GetString("b", "") == "c", "ikili VDF: ic ice");
    }

    private static void TestBackup()
    {
        string dir = Path.Combine(Path.GetTempPath(), "achunter-test-" + Guid.NewGuid().ToString("N"));
        BackupManager manager = new BackupManager(dir);
        AppProgress p = new AppProgress();
        p.AppId = 440;
        p.GameName = "TF2";
        p.Achievements.Add(new AchievementSnapshot { Name = "ACH", Achieved = true, UnlockTime = 123 });
        p.Stats.Add(new StatSnapshot { Name = "S", Type = "int", Value = "7" });
        string path = manager.Save(p);
        AppProgress loaded = manager.Load(path);
        Check(loaded.AppId == 440 && loaded.Achievements.Count == 1 && loaded.Achievements[0].Achieved, "yedek: kaydet/yukle");
        Check(manager.List().Count == 1, "yedek: listeleme");
        Check(BackupManager.Sanitize("A B/C") == "A_BC", "yedek: dosya adi");
        Directory.Delete(dir, true);
    }

    private static void TestHistory()
    {
        string path = Path.Combine(Path.GetTempPath(), "achunter-history-" + Guid.NewGuid().ToString("N") + ".json");
        HistoryStore store = new HistoryStore(path);
        HistoryEntry entry = new HistoryEntry { AppId = 440, Action = "test" };
        entry.Achievements.Add(new AchievementSnapshot { Name = "A", Achieved = true });
        store.Add(entry);
        Check(store.FindLastFor(440) != null, "gecmis: bul");
        HistoryStore again = new HistoryStore(path);
        Check(again.FindLastFor(440) != null, "gecmis: kalici");
        Check(again.Remove(again.FindLastFor(440)), "gecmis: sil");
        File.Delete(path);
    }

    private static void TestSchedule()
    {
        string path = Path.Combine(Path.GetTempPath(), "achunter-schedule-" + Guid.NewGuid().ToString("N") + ".json");
        ScheduleStore store = new ScheduleStore(path);
        List<ScheduledItem> items = new List<ScheduledItem>();
        items.Add(new ScheduledItem
        {
            AppId = 440,
            Achievement = "A",
            DueUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 5
        });
        store.AddRange(items);
        Check(store.Due(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Count == 1, "zamanlama: vadesi gelen");
        ScheduleStore again = new ScheduleStore(path);
        Check(again.Items.Count == 1, "zamanlama: kalici");
        File.Delete(path);
    }

    private static void TestNameCache()
    {
        string path = Path.Combine(Path.GetTempPath(), "achunter-names-" + Guid.NewGuid().ToString("N") + ".tsv");
        AppNameCache cache = new AppNameCache(path);
        cache.Set(440, "Team Fortress 2");
        cache.Save();
        AppNameCache again = new AppNameCache(path);
        string name;
        Check(again.TryGet(440, out name) && name == "Team Fortress 2", "isim onbellegi: kalici");
        File.Delete(path);
    }

    private static void TestUpdateCheck()
    {
        Check(UpdateChecker.IsNewer("v9.0.0"), "guncelleme: yeni surum");
        Check(!UpdateChecker.IsNewer("v0.0.1"), "guncelleme: eski surum");
        Check(!UpdateChecker.IsNewer(""), "guncelleme: bos");
    }
}
