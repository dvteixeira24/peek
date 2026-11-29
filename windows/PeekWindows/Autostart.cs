using Microsoft.Win32;

namespace Peek;

/// <summary>
/// Adds Peek to the current user's login items, so it can start hidden in the
/// notification area without an installer.
/// </summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Peek";

    public static bool Enabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string value && value.Length > 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"Reading autostart failed: {e.Message}");
                return false;
            }
        }
        set
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                if (!value)
                {
                    key.DeleteValue(ValueName, false);
                    return;
                }

                var path = Environment.ProcessPath;
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }

                key.SetValue(ValueName, $"\"{path}\" --minimized");
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"Updating autostart failed: {e.Message}");
            }
        }
    }
}
