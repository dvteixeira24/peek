using System.Runtime.InteropServices;

namespace Peek;

/// <summary>
/// Registers the global "start/stop recording" and "show window" shortcuts,
/// the Windows equivalent of libkeybinder in the GTK version.
/// </summary>
public static class HotkeyManager
{
    private const int WmHotkey = 0x0312;
    private const int RecordingHotkeyId = 0x50E;
    private const int ShowHotkeyId = 0x50F;

    private static readonly HotkeyWindow Window = new();
    private static string? registeredRecording;
    private static string? registeredShow;

    public static event Action? Pressed;

    public static event Action? ShowRequested;

    public static bool Apply(string accelerator) =>
        Apply(RecordingHotkeyId, ref registeredRecording, accelerator);

    public static bool ApplyShowWindow(string accelerator) =>
        Apply(ShowHotkeyId, ref registeredShow, accelerator);

    private static bool Apply(int id, ref string? registered, string accelerator)
    {
        if (registered == accelerator)
        {
            return registered != null;
        }

        Window.Unregister(id);
        registered = null;

        if (string.IsNullOrWhiteSpace(accelerator))
        {
            return true;
        }

        if (!TryParse(accelerator, out var modifiers, out var key))
        {
            return false;
        }

        if (!Window.Register(id, modifiers, key))
        {
            return false;
        }

        registered = accelerator;
        return true;
    }

    public static bool TryParse(string accelerator, out uint modifiers, out Keys key)
    {
        modifiers = 0;
        key = Keys.None;

        var parts = accelerator.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        for (var i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= NativeMethods.ModControl;
                    break;
                case "alt":
                    modifiers |= NativeMethods.ModAlt;
                    break;
                case "shift":
                    modifiers |= NativeMethods.ModShift;
                    break;
                case "win":
                case "super":
                    modifiers |= NativeMethods.ModWin;
                    break;
                default:
                    return false;
            }
        }

        var name = parts[^1];
        if (name.Length == 2 && (name[0] == 'D' || name[0] == 'd') && char.IsDigit(name[1]))
        {
            name = name[1..];
        }

        return Enum.TryParse(name, true, out key) && key != Keys.None;
    }

    private sealed class HotkeyWindow : Form
    {
        public HotkeyWindow()
        {
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(0, 0);
            CreateControl();
        }

        public bool Register(int id, uint modifiers, Keys key)
        {
            return NativeMethods.RegisterHotKey(Handle, id, modifiers, (uint)key);
        }

        public void Unregister(int id)
        {
            if (Handle != IntPtr.Zero)
            {
                NativeMethods.UnregisterHotKey(Handle, id);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey)
            {
                switch (m.WParam.ToInt32())
                {
                    case RecordingHotkeyId:
                        Pressed?.Invoke();
                        return;
                    case ShowHotkeyId:
                        ShowRequested?.Invoke();
                        return;
                }
            }

            base.WndProc(ref m);
        }
    }
}

internal static class NativeMethods
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
