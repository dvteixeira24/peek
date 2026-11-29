# Peek for Windows

A native Windows port of [Peek](https://github.com/phw/peek), the animated GIF
screen recorder. **This repository is a Windows-only fork**: it contains the
C#/.NET 8 WinForms implementation and none of the original Vala/GTK Linux
application. Upstream Peek was declared deprecated and no longer accepts issues.

Peek makes short, silent screencasts of a screen area: place the window over the
area to record, press **Record**, press **Stop**, then save the result as GIF,
APNG or WebM.

- **Capture and encoding:** FFmpeg (`gdigrab`, GIF palette pipeline, VP9/WebM)
- **Interface:** owner-drawn WinForms chrome, dark and light themes
- **Desktop integration:** close to the notification area, start with Windows,
  global shortcuts to record and to show the window
- **Settings:** `%APPDATA%\Peek\settings.json`
- **Version:** 1.5.1, following the last upstream release

## Requirements

- Windows 10 or later (64 bit)
- [FFmpeg](https://ffmpeg.org/) on `PATH` (`ffmpeg.exe`)
- .NET 8 Desktop Runtime, or nothing at all with the self-contained build

## Build and run

```
dotnet build windows/PeekWindows/PeekWindows.csproj -c Release
dotnet run --project windows/PeekWindows/PeekWindows.csproj
```

See [windows/README.md](windows/README.md) for publishing a single executable,
usage, settings, visual design and the differences from the original Linux
application.

## Documentation

- [windows/README.md](windows/README.md) — build, usage, menus, known differences, self test
- [CHANGES.md](CHANGES.md) — original Linux application changelog (historical)
- [AUTHORS](AUTHORS) — original project authors and translators
- [LICENSE](LICENSE) — GNU General Public License v3 or later

## License

Peek is licensed under the GNU General Public License, version 3 or later.
See [LICENSE](LICENSE) and [AUTHORS](AUTHORS).
