using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Peek;

public static class Utils
{
    /// <summary>Formats seconds as MM:SS like src/utils.vala.</summary>
    public static string FormatTime(long seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

    /// <summary>
    /// Expands the GDateTime style specifiers of the configured default file
    /// name ("Peek %Y-%m-%d %H-%M").
    /// </summary>
    public static string FormatFileName(string pattern, DateTime now)
    {
        return Regex.Replace(pattern, "%[YymdHMSbBaA%]", match => match.Value switch
        {
            "%Y" => now.ToString("yyyy"),
            "%y" => now.ToString("yy"),
            "%m" => now.ToString("MM"),
            "%d" => now.ToString("dd"),
            "%H" => now.ToString("HH"),
            "%M" => now.ToString("mm"),
            "%S" => now.ToString("ss"),
            "%b" => now.ToString("MMM"),
            "%B" => now.ToString("MMMM"),
            "%a" => now.ToString("ddd"),
            "%A" => now.ToString("dddd"),
            "%%" => "%",
            _ => match.Value,
        });
    }

    /// <summary>Videos folder, the Windows equivalent of the XDG videos dir.</summary>
    public static string VideoFolder()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        }
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
        return folder;
    }

    public static string DefaultSaveFolder()
    {
        var folder = Settings.Instance.SaveFolder;
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
        {
            return folder;
        }
        return VideoFolder();
    }

    public static void AttachConsole()
    {
        NativeConsole.Attach();
    }
}

internal static class TempFiles
{
    private static string CacheDirectory()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Peek", "cache");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string Create(string extension)
    {
        return Path.Combine(CacheDirectory(),
            "peek" + Guid.NewGuid().ToString("N")[..10] + "." + extension);
    }

    public static void Delete(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            File.Delete(path);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Error deleting temporary file {path}: {e.Message}");
        }
    }
}

internal static class NativeConsole
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);

    private static bool attached;

    public static void Attach()
    {
        if (attached) return;
        attached = true;
        try
        {
            AttachConsole(-1);
            var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            Console.SetOut(output);
            var error = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
            Console.SetError(error);
        }
        catch
        {
            // No parent console (started from Explorer); console output is dropped.
        }
    }
}
