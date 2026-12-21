[![Turkish](https://img.shields.io/badge/lang-T%C3%BCrk%C3%A7e-blue)](README.tr.md)

# ACHunter

A lightweight, native C# rewrite of SamRewritten - a Steam achievement manager for Windows.

- **Target:** Windows 10/11 (x64), .NET Framework 4.8
- **UI:** WinForms - fast startup, no extra runtime
- **Steam access:** directly through `steamclient64.dll`; the game does not need to be launched

## Features

- Full Steam library (~30k owned apps) with search and filters
- Achievement list per game with icons, rarity percentages, search and sorting
- Unlock / lock single achievements or in bulk
- Batch operations across the whole library (unlock, lock, missing only, refresh counts)
- Stat editor (int / float)
- Scheduled unlocks spread over a chosen period
- Change history with one-click undo
- Backup, restore and JSON import/export
- Copy a friend's achievement state
- Idle mode: appear "in game" without launching the app
- Light / dark theme, Turkish / English UI, tray support, keyboard shortcuts
- Command-line tool (`achunter-cli.exe`)

## Requirements

- Windows 10 or 11 (64-bit)
- .NET Framework 4.8 (preinstalled on Windows 10/11)
- Steam client running and signed in

## Build

From PowerShell:

```powershell
.\build.ps1
```

Outputs `build\ACHunter.exe` (GUI) and `build\achunter-cli.exe` (CLI).
The Roslyn compiler bundled under `tools\roslyn` is used; nothing else is required.
If `tools\roslyn` is missing, run `.\tools\get-roslyn.ps1` first.

Installer (Inno Setup 6/7):

```powershell
ISCC.exe installer.iss
```

Produces `dist\ACHunter-Setup-1.0.0.exe`.

## Data files

The application keeps its data under `%APPDATA%\ACHunter`:

- `appnames.tsv` - app name cache
- `counts.tsv` - per-game achievement counts
- `icons\<appid>\` - achievement icons (downloaded once from the Steam CDN)
- `settings.json` - theme, last game, window size
- `backups\` - JSON backups
- `history.json`, `schedule.json` - undo history and scheduled unlocks
- `crash.log` - details if something goes wrong

## Project layout

```
src\Core   - Steam access, VDF/schema parsing, backups, settings (shared library)
src\Cli    - command-line frontend
src\Gui    - WinForms frontend
```

See `docs\DEVELOPMENT.md` for architecture notes.

## License

GPL-3.0. Inspired by SamRewritten (PaulCombal and contributors) and Gibbed's
SteamAchievementManager.
