using System.Diagnostics;
using System.Text;

namespace Peek;

public sealed class RecordingException : Exception
{
    public RecordingException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

internal static class Ffmpeg
{
    public static bool Available => FindExecutable("ffmpeg") != null;

    public static string? FindExecutable(string name)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        var extensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE")
            .Split(';', StringSplitOptions.RemoveEmptyEntries);

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var extension in extensions.Prepend(""))
            {
                var candidate = Path.Combine(directory.Trim('"'), name + extension.ToLowerInvariant());
                if (File.Exists(candidate)) return candidate;
                candidate = Path.Combine(directory.Trim('"'), name + extension.ToUpperInvariant());
                if (File.Exists(candidate)) return candidate;
            }
        }

        return null;
    }

    public static Process Start(ICollection<string> arguments, bool redirectInput = false)
    {
        var info = new ProcessStartInfo("ffmpeg")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = redirectInput,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return Process.Start(info)
            ?? throw new RecordingException("Could not start FFmpeg.");
    }

    /// <summary>Runs FFmpeg to completion and throws on a non-zero exit status.</summary>
    public static void Run(ICollection<string> arguments, Action<Process>? onStarted = null)
    {
        using var process = Start(arguments);
        onStarted?.Invoke(process);
        var output = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEndAsync();
        process.WaitForExit();
        var message = stdout.Result + output.Result;
        if (process.ExitCode != 0)
        {
            throw new RecordingException(
                $"Command \"ffmpeg {string.Join(" ", arguments)}\" failed with status " +
                $"{process.ExitCode}.\n\nOutput:\n{message.Trim()}");
        }
    }

    public static int CountFrames(string file)
    {
        var info = new ProcessStartInfo("ffprobe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
                 {
                     "-v", "error", "-count_frames", "-select_streams", "v:0",
                     "-show_entries", "stream=nb_read_frames", "-of", "default=nw=1:nk=1", file,
                 })
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info);
        if (process == null) return -1;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return int.TryParse(output.Trim(), out var frames) ? frames : -1;
    }
}

/// <summary>
/// Records a screen area with FFmpeg's gdigrab input and post processes it to
/// GIF, APNG or WebM. Mirrors src/recording/base-screen-recorder.vala,
/// ffmpeg-screen-recorder.vala and src/post-processing/*.vala.
/// </summary>
public sealed class Recorder
{
    private readonly Settings settings;
    private readonly List<string> tempFiles = new();
    private readonly object tempFilesLock = new();
    private readonly StringBuilder log = new();

    private Process? capture;
    private Process? renderProcess;
    private Stopwatch? clock;
    private TaskCompletionSource<string?>? pendingRender;
    private bool cancelled;
    private string? intermediate;

    public Recorder(Settings settings)
    {
        this.settings = settings;
    }

    public bool IsRecording { get; private set; }

    public bool IsRendering { get; private set; }

    /// <summary>True when <see cref="StopAsync"/> started a post processing run.</summary>
    public bool HasPendingRender => pendingRender != null;

    public long ElapsedSeconds => clock?.ElapsedMilliseconds / 1000 ?? 0;

    /// <summary>Raised when the recorder fails on its own, e.g. FFmpeg dies.</summary>
    public event Action<RecordingException>? Aborted;

    public void Start(Rectangle area)
    {
        Cancel();

        cancelled = false;
        log.Clear();
        intermediate = TempFiles.Create("mkv");
        lock (tempFilesLock) tempFiles.Add(intermediate);

        var arguments = new List<string>
        {
            "-hide_banner", "-loglevel", "error",
            "-f", "gdigrab",
            "-framerate", Math.Clamp(settings.Framerate, 1, 60).ToString(),
            "-offset_x", area.X.ToString(),
            "-offset_y", area.Y.ToString(),
            "-video_size", $"{Math.Max(2, area.Width)}x{Math.Max(2, area.Height)}",
        };

        if (!settings.CaptureMouse)
        {
            arguments.Add("-draw_mouse");
            arguments.Add("0");
        }

        arguments.AddRange(new[]
        {
            "-i", "desktop",
            "-c:v", "libx264",
            "-preset", "ultrafast",
            "-qp", "0",
            "-pix_fmt", "yuv444p",
        });

        var downsample = Math.Clamp(settings.Downsample, 1, 4);
        if (downsample > 1)
        {
            arguments.Add("-vf");
            arguments.Add($"scale=trunc(iw/{downsample}/2)*2:trunc(ih/{downsample}/2)*2");
        }

        arguments.Add("-y");
        arguments.Add(intermediate);

        try
        {
            capture = Ffmpeg.Start(arguments, redirectInput: true);
        }
        catch (Exception e)
        {
            TempFiles.Delete(intermediate);
            lock (tempFilesLock) tempFiles.Remove(intermediate);
            intermediate = null;
            throw new RecordingException("Could not start the screen recorder.", e);
        }

        capture.ErrorDataReceived += (_, args) =>
        {
            if (args.Data != null)
            {
                lock (log) log.AppendLine(args.Data);
            }
        };
        capture.EnableRaisingEvents = true;
        capture.Exited += OnCaptureExited;
        capture.BeginErrorReadLine();

        clock = Stopwatch.StartNew();
        IsRecording = true;
    }

    public Task<string?> StopAsync()
    {
        if (!IsRecording || pendingRender != null)
        {
            return Task.FromResult<string?>(null);
        }

        // Like src/recording/base-screen-recorder.vala: recordings shorter than
        // a second are discarded instead of being saved.
        if (ElapsedSeconds <= 0)
        {
            Cancel();
            return Task.FromResult<string?>(null);
        }

        IsRecording = false;
        pendingRender = new TaskCompletionSource<string?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            capture?.StandardInput.Write("q");
            capture?.StandardInput.Flush();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Stopping FFmpeg failed: {e.Message}");
            StopProcess(capture);
        }

        // Make sure a stuck FFmpeg cannot keep the save dialog waiting forever.
        var process = capture;
        _ = Task.Delay(TimeSpan.FromSeconds(15)).ContinueWith(_ => StopProcess(process));

        return pendingRender.Task;
    }

    public void Cancel()
    {
        cancelled = true;
        clock?.Stop();
        clock = null;
        IsRecording = false;

        var captureProcess = capture;
        capture = null;
        StopProcess(captureProcess);

        var render = renderProcess;
        renderProcess = null;
        StopProcess(render);

        IsRendering = false;
        pendingRender?.TrySetResult(null);
        pendingRender = null;

        Discard();
    }

    /// <summary>Deletes all temporary files, e.g. after the result was copied.</summary>
    public void Discard()
    {
        lock (tempFilesLock)
        {
            foreach (var file in tempFiles)
            {
                TempFiles.Delete(file);
            }
            tempFiles.Clear();
        }
        intermediate = null;
    }

    private void OnCaptureExited(object? sender, EventArgs e)
    {
        var process = capture;
        if (process != null)
        {
            capture = null;
            try
            {
                process.Exited -= OnCaptureExited;
            }
            catch
            {
                // ignore
            }
            process.Dispose();
        }

        clock?.Stop();

        if (pendingRender == null)
        {
            // FFmpeg exited although no stop was requested.
            IsRecording = false;
            var output = string.Join('\n', ReadLog());
            Discard();
            if (!cancelled)
            {
                Aborted?.Invoke(new RecordingException(
                    "FFmpeg exited unexpectedly during recording.\n\n" + output));
            }
            return;
        }

        IsRecording = false;
        _ = FinalizeAsync(pendingRender);
    }

    private async Task FinalizeAsync(TaskCompletionSource<string?> completion)
    {
        IsRendering = true;
        var input = intermediate;
        try
        {
            var output = await Task.Run(() => Render(input!));
            if (cancelled)
            {
                completion.TrySetResult(null);
                return;
            }

            completion.TrySetResult(output);
        }
        catch (Exception) when (cancelled)
        {
            completion.TrySetResult(null);
        }
        catch (RecordingException e)
        {
            completion.TrySetException(e);
        }
        catch (Exception e)
        {
            completion.TrySetException(new RecordingException("Post processing failed.", e));
        }
        finally
        {
            IsRendering = false;
            pendingRender = null;
            renderProcess = null;
        }
    }

    /// <summary>Runs the FFmpeg post processing pipeline and returns the output file.</summary>
    private string Render(string input)
    {
        var format = settings.OutputFormat;
        var extension = format.Extension();
        var output = TempFiles.Create(extension);
        lock (tempFilesLock) tempFiles.Add(output);
        var framerate = Math.Clamp(settings.Framerate, 1, 60).ToString();

        if (format == OutputFormat.Webm)
        {
            Ffmpeg.Run(new[]
            {
                "-hide_banner", "-loglevel", "error", "-y",
                "-i", input,
                "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2",
                "-codec:v", "libvpx-vp9",
                "-qmin", "10", "-qmax", "50", "-crf", "13", "-b:v", "1M",
                "-pix_fmt", "yuv420p",
                "-r", framerate,
                output,
            }, process => renderProcess = process);
            return output;
        }

        var palette = TempFiles.Create("png");
        lock (tempFilesLock) tempFiles.Add(palette);
        Ffmpeg.Run(new[]
        {
            "-hide_banner", "-loglevel", "error", "-y",
            "-i", input,
            "-vf", $"fps={framerate},palettegen",
            palette,
        }, process => renderProcess = process);

        var arguments = new List<string>
        {
            "-hide_banner", "-loglevel", "error", "-y",
            "-i", input,
            "-i", palette,
            "-filter_complex", $"fps={framerate},paletteuse",
        };

        if (format == OutputFormat.Apng)
        {
            arguments.Add("-plays");
            arguments.Add("0");
        }

        arguments.Add("-r");
        arguments.Add(framerate);
        arguments.Add(output);

        Ffmpeg.Run(arguments, process => renderProcess = process);
        TempFiles.Delete(palette);
        lock (tempFilesLock) tempFiles.Remove(palette);
        return output;
    }

    private string[] ReadLog()
    {
        lock (log)
        {
            return log.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
    }

    private static void StopProcess(Process? process)
    {
        if (process == null) return;
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch
        {
            // Process already gone.
        }
    }
}
