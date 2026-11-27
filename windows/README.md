# Peek for Windows

A Windows port of [Peek](https://github.com/phw/peek), the animated GIF screen
recorder. It keeps the original workflow: place the Peek window over the area
you want to record, press **Record**, then **Stop** — the recording is converted
to GIF, APNG or WebM and you choose where to save it.

The Linux application in this repository is written in Vala, GTK+ 3 and talks to
X11 (x11grab capture, X window shapes for the transparent recording area,
libkeybinder for the global shortcut, D-Bus for desktop integration). None of
that runs on Windows, so this folder is a native port written in C# on WinForms
and .NET 8. The user interface, workflow, defaults and settings mirror the GTK
version; capture and encoding still use FFmpeg, exactly like the original.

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
capture contains only that application, never Peek's own chrome. Like the GTK
version, moving or resizing the window during a recording cancels it.

Menu entries:

- **New window** — a second, independent Peek window
- **Set window size** — set the capture area to an exact pixel size
- **Preferences** — output format, framerate, downsampling, start delay,
  mouse cursor capture, hotkey, theme, and what happens after saving
- **About Peek**

The format button next to **Record** switches between GIF, APNG and WebM.

Settings are stored in `%APPDATA%\Peek\settings.json`, temporary recordings in
`%LOCALAPPDATA%\Peek\cache`, the equivalents of the GTK version's GSettings
schema (`data/com.uploadedlobster.peek.gschema.xml`) and cache directory. The
defaults match the schema: GIF, 10 fps, no downsampling, three second start
delay, mouse cursor captured, dark theme, <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>R</kbd>,
file name format `Peek %Y-%m-%d %H-%M`.

## How the port maps to the original

| Linux (Vala/GTK) | Windows (C#/WinForms) |
| --- | --- |
| `recording/ffmpeg-screen-recorder.vala` — `ffmpeg -f x11grab -i DISPLAY+X,Y` | `Recorder.cs` — `ffmpeg -f gdigrab -offset_x X -offset_y Y -video_size WxH -i desktop` |
| `recording/cli-screen-recorder.vala` — `q` on stdin to stop FFmpeg | same: `q` on FFmpeg's stdin |
| `post-processing/ffmpeg-post-processor.vala` — palettegen/paletteuse GIF | same two-pass FFmpeg pipeline |
| `recording/ffmpeg.vala` — WebM/VP9 output parameters | same VP9 parameters |
| `ui/application-window.vala` — the window *is* the recording area, transparent hole, always on top, size indicator, timer, start delay, cancel on move | `MainForm.cs` — window region with a hole, `TopMost`, same states and behaviour |
| `GtkHelper.create_region_from_widget` plus input shapes — clicks pass through the transparent area | the hole is not part of the window region, so clicks reach the recorded application |
| `libkeybinder` global shortcut | `RegisterHotKey`, editable in the preferences |
| GSettings schema defaults and keys | `Settings.cs`, same defaults and `settings.json` |
| GtkAboutDialog, preferences and window size dialogs | `Dialogs.cs` |
| `data/icons/com.uploadedlobster.peek.svg` | `peek.ico` (a Windows rendition of the record mark) |
| GNOME Shell / Wayland recorders | not applicable on Windows |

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

- **Sound** is not captured. The GTK version only supported PulseAudio input for
  WebM and there is no equivalent on Windows without a virtual audio device; the
  preference is hidden.
- **gifski** post-processing is not used; the FFmpeg palette pipeline of the
  original is always used.
- **Notifications** are not shown after saving (Windows toasts need an app
  identity and an installer). "Open file manager after saving" selects the file
  in Explorer instead.
- **Command line control** of a running instance (`-s`, `-p`, `-t`, D-Bus) is
  not implemented. Every window has its own recording; the global shortcut
  toggles all open windows, like the GTK version. `--version` and `--selftest`
  exist.
- The window chrome is drawn by the port to look like Peek's GTK header bar;
  dialogs use native Windows chrome.
- gettext translations are not wired up yet; the interface is English.
- If another application already owns the configured shortcut, registration
  fails silently; the preferences warn when changing it to a taken combination.

## Self test

```
peek.exe --selftest
peek.exe --selftest=apng
peek.exe --selftest=webm
```

Records a 320x200 area of the desktop for 2.5 seconds through the real capture
and post-processing pipeline, checks the file with `ffprobe` and exits with
status 0 on success. The report is written to `%TEMP%\peek-selftest.log`. The
test needs an interactive desktop session, so it is not suitable for a service
style CI runner.
