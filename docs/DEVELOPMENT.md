# ACHunter - Geliştirici Notları

## Yapı

```
src\Core   - Paylaşılan kütüphane (Achunter.Core.dll)
  Apps\        AppCatalog, AppInfoShards, SteamCatalog, isim/sayı önbelleği
  Backup\      AppProgress + BackupManager (JSON yedekler)
  History\     HistoryStore (geri alma geçmişi)
  Native\      kernel32 P/Invoke'ları
  Schedule\    ScheduleStore (zamanlanmış açmalar)
  Schema\      GameSchema (appcache\stats\UserGameStatsSchema_*.bin)
  Settings\    AppSettings (JSON)
  Steam\       SteamConnection, StatsMap, CallbackPump, VTableProbe
  Update\      UpdateChecker (GitHub Releases)
  Vdf\         Valve KeyValues (metin + ikili)
src\Cli    - Konsol arayüzü (achunter-cli.exe)
src\Gui    - WinForms arayüzü (ACHunter.exe)
tests\     - Bağımlılıksız birim testleri (CoreTests.cs)
tools\     - csc (Roslyn) ve yardımcı betikler
```

## Steam erişimi

Oyun başlatmadan başarım yönetmek için `steamclient64.dll` doğrudan yüklenir
(`LoadLibraryEx` + `CreateInterface`).

- `IClientEngine` → `CreateSteamPipe` → `ConnectToGlobalUser` → `GetIClientUserStats`
  ile `IClientUserStatsMap` alınır.
- Bu arayüzün metodları **app id parametresi** alır; süreç bir oyuna kayıtlı olmak
  zorunda değildir.
- Steam sürümleri vtable sıralamasını değiştirdiği için `VTableProbe` her metodu
  stub'ın içine gömülü **isimden** bulur ve **argüman şeklinden** (AppId değeri mi
  yoksa CGameID işaretçisi mi) imzayı doğrular.
- Tüm çağrılar 64-bit süreç varsayar; `bool` dönüşleri C++ ABI'sine uygun olarak
  `byte` üzerinden okunur.

## Şema dosyaları

`UserGameStatsSchema_<appid>.bin` Valve ikili KeyValues formatındadır:

- Kök: `<appid> { stats { ... } version gamename }`
- `stats` altındaki her grup ya başarımları (`bits` + `type = ACHIEVEMENTS`) ya da
  tek bir istatistiği (`name`, `type = INT/FLOAT`, `display`, `min/max/default`)
  tanımlar.
- `GameSchema.Parse` her iki durumu da ele alır ve oyun adını `gamename`'den okur.

## Derleme ve test

```powershell
.\build.ps1          # build\ACHunter.exe + achunter-cli.exe
ISCC.exe installer.iss   # dist\ACHunter-Setup-1.0.0.exe
```

Birim testleri: `tests\CoreTests.cs` csc ile derlenip `CoreTests.exe` olarak
çalıştırılır (15 test: VDF, yedekleme, geçmiş, zamanlama, önbellek, sürüm).

## Veri dosyaları

`%APPDATA%\ACHunter\` altında: `settings.json`, `appnames.tsv`, `counts.tsv`,
`icons\`, `backups\`, `history.json`, `schedule.json`, `crash.log`.
