# ACHunter - Developer Notes

## Layout

```
src\Core   - Shared library (Achunter.Core.dll)
  Apps\        AppCatalog, AppInfoShards, SteamCatalog, name/count caches
  Backup\      AppProgress + BackupManager (JSON backups)
  History\     HistoryStore (undo history)
  Native\      kernel32 P/Invoke declarations
  Schedule\    ScheduleStore (scheduled unlocks)
  Schema\      GameSchema (appcache\stats\UserGameStatsSchema_*.bin)
  Settings\    AppSettings (JSON)
  Steam\       SteamConnection, StatsMap, CallbackPump, VTableProbe
  Update\      UpdateChecker (GitHub Releases)
  Vdf\         Valve KeyValues (text + binary)
src\Cli    - Console frontend (achunter-cli.exe)
src\Gui    - WinForms frontend (ACHunter.exe)
tests\     - Dependency-free unit tests (CoreTests.cs)
tools\     - csc (Roslyn) and helper scripts
```

## Steam access

To manage achievements without launching a game, `steamclient64.dll` is loaded
directly (`LoadLibraryEx` + `CreateInterface`).

- `IClientEngine` -> `CreateSteamPipe` -> `ConnectToGlobalUser` -> `GetIClientUserStats`
  yields `IClientUserStatsMap`.
- Methods on that interface take an **app id argument**; the process does not need
  to be registered as a game.
- Steam reorders vtables between releases, so `VTableProbe` locates every method by
  the **name embedded in its stub** and validates the **argument shape** (AppId value
  vs. CGameID pointer).
- All calls assume a 64-bit process; `bool` results are read as `byte` to match
  the C++ ABI.

## Schema files

`UserGameStatsSchema_<appid>.bin` is Valve binary KeyValues:

- Root: `<appid> { stats { ... } version gamename }`
- Each group under `stats` defines either achievements (`bits` + `type = ACHIEVEMENTS`)
  or a single statistic (`name`, `type = INT/FLOAT`, `display`, `min/max/default`).
- `GameSchema.Parse` handles both and reads the game name from `gamename`.

## Build and test

```powershell
.\build.ps1              # build\ACHunter.exe + achunter-cli.exe
ISCC.exe installer.iss   # dist\ACHunter-Setup-1.0.0.exe
```

Unit tests: compile `tests\CoreTests.cs` with csc and run `CoreTests.exe`
(15 tests covering VDF, backups, history, scheduling, caches, versioning).

## Data files

Under `%APPDATA%\ACHunter\`: `settings.json`, `appnames.tsv`, `counts.tsv`,
`icons\`, `backups\`, `history.json`, `schedule.json`, `crash.log`.
