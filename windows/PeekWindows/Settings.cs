using System.Text.Json;
using System.Text.Json.Serialization;

namespace Peek;

/// <summary>
/// Output formats of the original Peek (src/defaults.vala).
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
/// Persistent settings, mirroring data/com.uploadedlobster.peek.gschema.xml.
/// </summary>
public sealed class Settings
{
    public static Settings Instance { get; private set; } = new();

    public static event Action? Changed;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    // User interface
    public bool OpenFileManagerAfterSaving { get; set; }
    public bool ShowNotificationAfterSaving { get; set; } = true;
    public int SizeIndicatorDelay { get; set; } = 1600;
    public string DefaultFileNameFormat { get; set; } = "Peek %Y-%m-%d %H-%M";
    public bool PreferDarkTheme { get; set; } = true;

    // Global keybinding, e.g. "Ctrl+Alt+R"
    public string KeybindingToggleRecording { get; set; } = "Ctrl+Alt+R";

    // Recording
    public OutputFormat OutputFormat { get; set; } = OutputFormat.Gif;
    public int StartDelay { get; set; } = 3;
    public int Framerate { get; set; } = 10;
    public int Downsample { get; set; } = 1;
    public bool CaptureMouse { get; set; } = true;
    public bool CaptureSound { get; set; } = false;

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
        SizeIndicatorDelay = Math.Clamp(SizeIndicatorDelay, 100, 60000);
        if (string.IsNullOrWhiteSpace(DefaultFileNameFormat))
        {
            DefaultFileNameFormat = "Peek %Y-%m-%d %H-%M";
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
