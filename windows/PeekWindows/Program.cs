namespace Peek;

public static class Defaults
{
    public const string Version = "1.5.1";
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("-v") || args.Contains("--version"))
        {
            Utils.AttachConsole();
            Console.Error.WriteLine($"Peek {Defaults.Version}");
            return 0;
        }

        if (args.Any(a => a == "--selftest" || a.StartsWith("--selftest=", StringComparison.Ordinal)))
        {
            return SelfTest.RunAsync(SelfTest.ParseFormat(args)).GetAwaiter().GetResult();
        }

        ApplicationConfiguration.Initialize();
        Application.AddMessageFilter(new InputModeFilter());
        Settings.Initialize();

        if (!Ffmpeg.Available)
        {
            MessageBox.Show(
                "Peek requires FFmpeg. Install FFmpeg and make sure ffmpeg.exe is on your PATH.",
                "Peek", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        HotkeyManager.Apply(Settings.Instance.KeybindingToggleRecording);
        Application.Run(new MainForm());
        return 0;
    }
}

/// <summary>
/// Headless end-to-end check: records an area of the screen for a couple of
/// seconds, renders a GIF and verifies it with ffprobe.
/// </summary>
internal static class SelfTest
{
    public static OutputFormat ParseFormat(string[] args)
    {
        var argument = args.FirstOrDefault(a => a.StartsWith("--selftest=", StringComparison.Ordinal));
        return argument?.Split('=')[1].ToLowerInvariant() switch
        {
            "apng" => OutputFormat.Apng,
            "webm" => OutputFormat.Webm,
            _ => OutputFormat.Gif,
        };
    }

    public static async Task<int> RunAsync(OutputFormat format)
    {
        Utils.AttachConsole();
        var report = new System.Text.StringBuilder();
        var logFile = Path.Combine(Path.GetTempPath(), "peek-selftest.log");
        var exitCode = 1;

        try
        {
            report.AppendLine($"Peek {Defaults.Version} self test ({format.DisplayName()})");
            report.AppendLine($"FFmpeg: {Ffmpeg.FindExecutable("ffmpeg") ?? "not found"}");
            report.AppendLine($"ffprobe: {Ffmpeg.FindExecutable("ffprobe") ?? "not found"}");

            var settings = new Settings
            {
                OutputFormat = format,
                Framerate = 10,
                Downsample = 1,
                StartDelay = 0,
                CaptureMouse = false,
            };

            var recorder = new Recorder(settings);
            recorder.Aborted += error => report.AppendLine("Recorder aborted: " + error.Message);

            report.AppendLine("Recording 320x200 at 0,0 for 2.5 seconds ...");
            recorder.Start(new Rectangle(0, 0, 320, 200));
            await Task.Delay(2500);

            var output = await recorder.StopAsync();
            if (output == null || !File.Exists(output))
            {
                throw new RecordingException("No output file was produced.");
            }

            var info = new FileInfo(output);
            var signature = new byte[12];
            using (var stream = File.OpenRead(output))
            {
                stream.ReadExactly(signature);
            }

            var frames = Ffmpeg.CountFrames(output);
            report.AppendLine($"Output: {output} ({info.Length} bytes)");
            report.AppendLine($"Signature: {Convert.ToHexString(signature.AsSpan(0, 4))}");
            report.AppendLine($"Frames: {frames}");

            var signatureOk = format switch
            {
                OutputFormat.Gif => signature[0] == (byte)'G' && signature[1] == (byte)'I' && signature[2] == (byte)'F',
                OutputFormat.Apng => signature[0] == 0x89 && signature[1] == (byte)'P'
                    && signature[2] == (byte)'N' && signature[3] == (byte)'G',
                _ => signature[0] == 0x1A && signature[1] == 0x45 && signature[2] == 0xDF && signature[3] == 0xA3,
            };
            if (!signatureOk)
            {
                throw new RecordingException("Unexpected file signature.");
            }

            if (frames < 5)
            {
                throw new RecordingException($"Too few frames in the animation ({frames}).");
            }

            recorder.Discard();
            exitCode = 0;
        }
        catch (Exception e)
        {
            report.AppendLine("FAILED: " + e);
        }

        report.AppendLine(exitCode == 0 ? "SELF TEST PASSED" : "SELF TEST FAILED");
        try
        {
            File.WriteAllText(logFile, report.ToString());
        }
        catch
        {
            // ignore
        }

        Console.Out.WriteLine(report.ToString());
        Console.Out.WriteLine("Report: " + logFile);
        return exitCode;
    }
}
