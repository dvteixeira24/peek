using System.Text.Json;

namespace Peek;

/// <summary>
/// Output formats of the original Peek.
/// </summary>
public enum OutputFormat
{
    Apng,
    Gif,
    Webm,
}

public static class OutputFormatExtensions
{
    public static string Extension(this OutputFormat format) => format switch
    {
        OutputFormat.Apng => "apng",
        OutputFormat.Gif => "gif",
        _ => "webm",
    };

    public static string DisplayName(this OutputFormat format) => format switch
    {
        OutputFormat.Apng => "APNG",
        OutputFormat.Gif => "GIF",
        _ => "WebM",
    };
}

/// <summary>
/// Persistent settings, mirroring the original GSettings keys.
/// </summary>
public sealed class Settings
{
    private const string DefaultFileName = "Peek %Y-%m-%d %H-%M";

    public static Settings Instance { get; private set; } = new();

    public static event Action? Changed;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    // User interface
    public bool OpenFileManagerAfterSaving { get; set; }
    public string DefaultFileNameFormat { get; set; } = DefaultFileName;
    public bool PreferDarkTheme { get; set; } = true;

    // Global keybinding, e.g. "Ctrl+Alt+R"
    public string KeybindingToggleRecording { get; set; } = "Ctrl+Alt+R";

    // Global keybinding that shows the window again, e.g. "Ctrl+Alt+P"
    public string KeybindingShowWindow { get; set; } = "Ctrl+Alt+P";

    // Recording
    public OutputFormat OutputFormat { get; set; } = OutputFormat.Gif;
    public int StartDelay { get; set; } = 3;
    public int Framerate { get; set; } = 10;
    public int Downsample { get; set; } = 1;
    public bool CaptureMouse { get; set; } = true;

    // Persisted state
    public int WindowX { get; set; } = -1;
    public int WindowY { get; set; } = -1;
    public int WindowWidth { get; set; } = 500;
    public int WindowHeight { get; set; } = 300;
    public string SaveFolder { get; set; } = "";

    private static string FilePath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Peek");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.json");
        }
    }

    public static void Initialize()
    {
        Instance = Load();
    }

    private static Settings Load()
    {
        try
        {
            var path = FilePath;
            if (File.Exists(path))
            {
                var settings = JsonSerializer.Deserialize<Settings>(
                    File.ReadAllText(path), JsonOptions);
                if (settings != null)
                {
                    return settings.Sanitized();
                }
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Loading settings failed: {e.Message}");
        }

        return new Settings();
    }

    private Settings Sanitized()
    {
        Framerate = Math.Clamp(Framerate, 1, 60);
        Downsample = Math.Clamp(Downsample, 1, 4);
        StartDelay = Math.Clamp(StartDelay, 0, 60);
        if (string.IsNullOrWhiteSpace(DefaultFileNameFormat))
        {
            DefaultFileNameFormat = DefaultFileName;
        }
        if (WindowWidth < 60) WindowWidth = 500;
        if (WindowHeight < 60) WindowHeight = 300;
        return this;
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Saving settings failed: {e.Message}");
        }
    }

    public void NotifyChanged()
    {
        Save();
        Changed?.Invoke();
    }
}
