# Peek for Windows

A Windows port of [Peek](https://github.com/phw/peek), the animated GIF screen
recorder. It keeps the original workflow: place the Peek window over the area
you want to record, press **Record**, then **Stop** — the recording is converted
to GIF, APNG or WebM and you choose where to save it.

This is the only application in this repository: C# on WinForms and .NET 8,
using FFmpeg for capture and encoding. The user interface, workflow, defaults
and settings mirror the original Vala/GTK Linux application, which is not part
of this repository; the known differences are listed below.

## Requirements

- Windows 10 or later (64 bit)
- [FFmpeg](https://ffmpeg.org/) on `PATH` (`ffmpeg.exe`); a full build such as
  `winget install Gyan.FFmpeg` includes the encoders Peek needs
- .NET 8 Desktop Runtime, or nothing at all with the self-contained build

## Build

```
dotnet build windows/PeekWindows/PeekWindows.csproj -c Release
```

Run it:

```
dotnet run --project windows/PeekWindows/PeekWindows.csproj
```

Single executable in `windows/dist`, framework dependent:

```
dotnet publish windows/PeekWindows/PeekWindows.csproj -c Release -r win-x64 ^
  --self-contained false -p:PublishSingleFile=true -o windows/dist
```

Single executable with the runtime included (no .NET installation needed, about
150 MB):

```
dotnet publish windows/PeekWindows/PeekWindows.csproj -c Release -r win-x64 ^
  --self-contained true -p:PublishSingleFile=true -o windows/dist
```

## Usage

Start `peek.exe`, drag the window over the content you want to record and
resize it with the window edges, the **Set window size** menu entry, or the
size dialog. The header shows the exact capture size. Press **Record** (or
<kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>R</kbd>), interact with the recorded
application through the transparent area, and press **Stop** (or the same
shortcut). Pick a file name in the save dialog; the animation is rendered while
the dialog is open, then the file is copied to the chosen location.

Everything below the header bar is cut out of the window, so the recording
area is not part of the window: clicks go to the application underneath and the
capture contains only that application, never Peek's own chrome. Like the
original, moving or resizing the window during a recording cancels it.

Menu entries:

- **New window** — a second, independent Peek window
- **Set window size** — set the capture area to an exact pixel size
- **Preferences** — output format, framerate, downsampling, start delay,
  mouse cursor capture, shortcuts, start with Windows, theme, and what happens
  after saving
- **About Peek**

The format button next to **Record** switches between GIF, APNG and WebM.

Closing the window does not quit Peek: it keeps running in the notification
area. Double-click the tray icon, choose **Show Peek**, or press the show-window
shortcut (<kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>P</kbd> by default) to bring the
window back, and use **Quit Peek** in the tray menu to exit.

**Preferences** can also add Peek to the login items of the current user; it then
starts hidden in the notification area, ready for its shortcuts. `peek.exe
--minimized` starts it that way by hand.

Settings are stored in `%APPDATA%\Peek\settings.json`, temporary recordings in
`%LOCALAPPDATA%\Peek\cache`, the equivalents of the original GSettings schema
and cache directory. The defaults match the original: GIF, 10 fps, no
downsampling, three second start delay, mouse cursor captured, dark theme,
<kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>R</kbd> to start and stop,
<kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>P</kbd> to show the window, file name
format `Peek %Y-%m-%d %H-%M`.

## Visual design

The chrome is drawn by the port so it looks the same on Windows 10 and 11.
Colours and the spacing/radius scale live in `Theme.cs` and `Ui.cs` (a dark and a
light palette, `Ui.ControlHeight`, `Ui.RowHeight`, `Ui.Radius`), with Segoe UI
Variable when it is installed and drawn icon paths instead of font glyphs. The
custom controls in `Controls.cs` — buttons, checkbox, numeric field, dropdown,
key chip and menus — share those tokens, the same hover/pressed/disabled states
and a keyboard-only focus ring. Dialogs request a matching title bar from DWM so
their frame follows the theme.

## Known differences

- **Sound** is not captured. The original only supported PulseAudio input for
  WebM and there is no equivalent on Windows without a virtual audio device; the
  preference is hidden.
- **gifski** post-processing is not used; the FFmpeg palette pipeline of the
  original is always used.
- **Notifications** are not shown after saving (Windows toasts need an app
  identity and an installer). "Open file manager after saving" selects the file
  in Explorer instead.
- **Command line control** of a running instance (`-s`, `-p`, `-t`, D-Bus) is
  not implemented. Every window has its own recording; the global shortcut
  toggles all open windows, like the original. `--version`, `--minimized`
  (start in the notification area) and `--selftest` exist.
- The window chrome is drawn by the port to look like the original header bar;
  dialogs use native Windows chrome.
- gettext translations are not wired up yet; the interface is English.
- If another application already owns the configured shortcut, registration
  fails silently; the preferences warn when changing it to a taken combination.

## Self test

```
peek.exe --selftest
peek.exe --selftest=apng
peek.exe --selftest=webm
peek.exe --selftest=startup
```

Records a 320x200 area of the desktop for 2.5 seconds through the real capture
and post-processing pipeline, checks the file with `ffprobe` and exits with
status 0 on success. The report is written to `%TEMP%\peek-selftest.log`. The
test needs an interactive desktop session, so it is not suitable for a service
style CI runner.

`--selftest=startup` needs no desktop: it checks shortcut parsing and toggles the
run-at-login registry entry, restoring it to its previous value.
