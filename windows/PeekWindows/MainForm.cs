using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Peek;

/// <summary>
/// The Peek window. Like the original Linux version the window itself is the
/// viewfinder: everything below the header bar is cut out of the window region,
/// so the recorded application stays visible and clickable, and the capture
/// area is exactly that hole.
/// </summary>
public sealed class MainForm : Form
{
    private enum State
    {
        Idle,
        CountingDown,
        Recording,
        Rendering,
    }

    private const int WmNchittest = 0x84;
    private const int WmNclbuttondown = 0xA1;
    private const int HtClient = 1;
    private const int HtCaption = 2;
    private const int HtLeft = 10;
    private const int HtRight = 11;
    private const int HtTop = 12;
    private const int HtTopLeft = 13;
    private const int HtTopRight = 14;
    private const int HtBottom = 15;
    private const int HtBottomLeft = 16;
    private const int HtBottomRight = 17;

    private const int SmallWindowSize = 400;
    private const int HeaderHeightLogical = 46;
    private const int FrameLogical = 6;
    private const int WindowRadiusLogical = 10;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private readonly Settings settings = Settings.Instance;
    private readonly Recorder recorder;
    private readonly ToolTip tooltip = new();
    private readonly DoubleBufferedPanel header = new();
    private readonly PeekButton recordButton = new()
    {
        Icon = PeekIcon.Record,
        Variant = PeekButtonVariant.Accent,
        IconLogicalSize = 14,
    };
    private readonly PeekButton stopButton = new()
    {
        Icon = PeekIcon.Stop,
        Variant = PeekButtonVariant.Danger,
        IconLogicalSize = 12,
    };
    private readonly PeekButton formatButton = new()
    {
        Icon = PeekIcon.Chevron,
        Variant = PeekButtonVariant.Accent,
        IconLogicalSize = 12,
    };
    private readonly PeekButton menuButton = new()
    {
        Icon = PeekIcon.Menu,
        Variant = PeekButtonVariant.Ghost,
        IconLogicalSize = 16,
    };
    private readonly PeekButton minimizeButton = new()
    {
        Icon = PeekIcon.Minimize,
        Variant = PeekButtonVariant.Ghost,
        IconLogicalSize = 12,
    };
    private readonly PeekButton closeButton = new()
    {
        Icon = PeekIcon.Close,
        Variant = PeekButtonVariant.WindowClose,
        IconLogicalSize = 12,
    };
    private readonly System.Windows.Forms.Timer clockTimer = new();

    private State state = State.Idle;
    private string? stateText;
    private Region? appliedRegion;

    public MainForm()
    {
        recorder = new Recorder(settings);
        recorder.Aborted += OnRecorderAborted;

        Text = "Peek";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        MinimumSize = new Size(D(180), D(110));
        Font = Ui.Body();
        BackColor = theme.Chrome;
        KeyPreview = true;
        SetStyle(ControlStyles.ResizeRedraw
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.AllPaintingInWmPaint, true);

        StyleTooltip();
        BuildHeader();
        ApplyGeometry();
        ApplyRegion();

        clockTimer.Interval = 500;
        clockTimer.Tick += (_, _) =>
        {
            if (state != State.Recording) return;
            stateText = Utils.FormatTime(recorder.ElapsedSeconds);
            header.Invalidate();
        };

        Settings.Changed += OnSettingsChanged;
        HotkeyManager.Pressed += ToggleRecording;
        TrayIcon.Attach(this);

        Resize += (_, _) =>
        {
            ApplyRegion();
            UpdateButtonLabels();
            header.Invalidate();
            NotifyAreaChanged();
        };
        Move += (_, _) => NotifyAreaChanged();
        FormClosing += OnFormClosing;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyRegion();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateButtonLabels();
        ApplyRegion();
        header.Invalidate();
    }

    private Theme theme => Theme.Current;

    private int D(int value) => LogicalToDeviceUnits(value);

    private int HeaderBarHeight => D(HeaderHeightLogical);

    private int FrameWidth => D(FrameLogical);

    private int WindowRadius => D(WindowRadiusLogical);

    /// <summary>True while a countdown or recording owns the capture area.</summary>
    private bool IsRecording => state is State.CountingDown or State.Recording;

    /// <summary>The recording area in client coordinates: the window minus the chrome.</summary>
    private Rectangle HoleRect()
    {
        var frame = FrameWidth;
        return new Rectangle(
            frame,
            HeaderBarHeight,
            Math.Max(1, ClientSize.Width - frame * 2),
            Math.Max(1, ClientSize.Height - HeaderBarHeight - frame));
    }

    /// <summary>The recording area in physical screen pixels, as FFmpeg's gdigrab expects.</summary>
    private Rectangle HoleScreenRect()
    {
        var hole = HoleRect();
        var origin = PointToScreen(hole.Location);
        return Rectangle.Intersect(
            new Rectangle(origin.X, origin.Y, hole.Width, hole.Height),
            SystemInformation.VirtualScreen);
    }

    private void StyleTooltip()
    {
        tooltip.OwnerDraw = true;
        tooltip.Popup += (_, e) =>
        {
            var text = e.AssociatedControl == null
                ? ""
                : tooltip.GetToolTip(e.AssociatedControl);
            var size = TextRenderer.MeasureText(text, Ui.Body(),
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            e.ToolTipSize = new Size(size.Width + D(18), size.Height + D(10));
        };
        tooltip.Draw += (_, e) =>
        {
            var theme = Theme.Current;
            e.Graphics.Clear(theme.Chrome);
            using var border = new Pen(theme.Border);
            e.Graphics.DrawRectangle(border, 0, 0,
                e.Bounds.Width - 1, e.Bounds.Height - 1);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, Ui.Body(),
                Rectangle.Inflate(e.Bounds, -D(8), 0), theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        };
    }

    private void BuildHeader()
    {
        header.Dock = DockStyle.Top;
        header.Height = HeaderBarHeight;
        header.BackColor = theme.Chrome;
        header.Paint += OnHeaderPaint;
        header.MouseDown += OnHeaderMouseDown;
        Controls.Add(header);

        AddHeaderButton(recordButton, "Start recording");
        AddHeaderButton(stopButton, "Stop recording");
        AddHeaderButton(formatButton, "Choose the output format");
        AddHeaderButton(menuButton, "Menu");
        AddHeaderButton(minimizeButton, "Minimize");
        AddHeaderButton(closeButton, "Close");

        // The split segments overlap by a pixel; paint the format segment on
        // top so the shared edge has no antialiased seam.
        formatButton.BringToFront();

        stopButton.Visible = false;

        recordButton.Click += (_, _) =>
        {
            if (state == State.Idle) BeginRecording();
        };
        stopButton.Click += (_, _) => RequestStop();
        formatButton.Click += (_, _) => ShowFormatMenu();
        menuButton.Click += (_, _) => ShowMenu();
        minimizeButton.Click += (_, _) => WindowState = FormWindowState.Minimized;
        closeButton.Click += (_, _) => Close();

        UpdateButtonLabels();
    }

    private void AddHeaderButton(PeekButton button, string tooltipText)
    {
        button.AccessibleName = tooltipText;
        button.TabStop = button != minimizeButton && button != closeButton;
        header.Controls.Add(button);
        tooltip.SetToolTip(button, tooltipText);
    }

    private void ApplyGeometry()
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        var width = Math.Max(D(200), settings.WindowWidth);
        var height = Math.Max(D(120), settings.WindowHeight);
        var x = settings.WindowX;
        var y = settings.WindowY;
        var visible = new Rectangle(x, y, width, height);

        if (settings.WindowX == -1 || settings.WindowY == -1
            || !Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(visible)))
        {
            x = area.Left + (area.Width - width) / 2;
            y = area.Top + (area.Height - height) / 2;
        }

        Bounds = new Rectangle(x, y, width, height);
    }

    /// <summary>Keeps the window region a ring: everything but the recording area.</summary>
    private void ApplyRegion()
    {
        if (!IsHandleCreated) return;
        if (ClientSize.Width <= 2 || ClientSize.Height <= 2) return;

        using var outer = Ui.RoundedRect(ClientRectangle, WindowRadius);
        var ring = new Region(outer);
        using (var hole = new Region(HoleRect()))
        {
            ring.Exclude(hole);
        }

        var previous = appliedRegion;
        appliedRegion = ring;
        Region = ring;
        previous?.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Ui.Stroke(g, new Rectangle(0, 0, Width - 1, Height - 1), WindowRadius, theme.BorderStrong);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;

        // Hairline where the chrome meets the recording area, so the capture
        // region reads as a deliberate frame instead of a cut-out gap.
        var hole = HoleRect();
        using (var inner = new Pen(theme.Border))
        {
            g.DrawRectangle(inner, hole.X - 1, hole.Y - 1, hole.Width + 1, hole.Height + 1);
        }
    }

    private void OnHeaderPaint(object? sender, PaintEventArgs e)
    {
        var graphics = e.Graphics;

        // The header covers the form's top border, so the rounded top edge is
        // redrawn here, including the frame's vertical sides inside the header.
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var outline = new Rectangle(0, 0, header.Width - 1, header.Height + WindowRadius);
        using (var path = Ui.RoundedRect(outline, WindowRadius,
            Corners.TopLeft | Corners.TopRight))
        using (var border = new Pen(theme.BorderStrong))
        {
            graphics.DrawPath(border, path);
        }

        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        using (var divider = new Pen(theme.Border))
        {
            graphics.DrawLine(divider, 0, header.Height - 1, header.Width, header.Height - 1);
        }

        var left = ((formatButton.Visible ? formatButton : recordButton.Visible ? recordButton : null)?.Right ?? 0) + D(14);
        var right = (menuButton.Visible ? menuButton.Left : header.Width) - D(14);
        if (right <= left) return;

        var available = right - left;
        var bounds = new Rectangle(left, 0, available, header.Height - 1);

        if (stateText != null)
        {
            var statusFont = stateText.Length <= 5
                ? Ui.Display(12f, FontStyle.Bold)
                : Ui.Body(10f, FontStyle.Bold);
            TextRenderer.DrawText(graphics, stateText, statusFont, bounds, theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return;
        }

        var hole = HoleRect();
        var sizeText = $"{hole.Width} \u00d7 {hole.Height}";
        var sizeFont = Ui.Body(9f, FontStyle.Bold);
        var hintFont = Ui.Body(9f);
        var hint = settings.KeybindingToggleRecording;
        var gap = D(14);
        var sizeWidth = Measure(sizeText, sizeFont);

        string? hintText = null;
        if (!string.IsNullOrEmpty(hint))
        {
            foreach (var candidate in new[] { $"Start/Stop: {hint}", hint })
            {
                if (sizeWidth + gap + Measure(candidate, hintFont) <= available)
                {
                    hintText = candidate;
                    break;
                }
            }
        }

        if (hintText == null)
        {
            TextRenderer.DrawText(graphics, sizeText, sizeFont, bounds, theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return;
        }

        var hintWidth = Measure(hintText, hintFont);
        var x = left + (available - sizeWidth - gap - hintWidth) / 2;
        var line = new Rectangle(x, 0, sizeWidth + 2, header.Height - 1);
        TextRenderer.DrawText(graphics, sizeText, sizeFont, line, theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

        x += sizeWidth + gap / 2;
        var dotBounds = new Rectangle(x - D(2), 0, D(5), header.Height - 1);
        TextRenderer.DrawText(graphics, "\u00b7", hintFont, dotBounds, theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

        x += gap / 2 + D(1);
        var hintBounds = new Rectangle(x, 0, hintWidth + 2, header.Height - 1);
        TextRenderer.DrawText(graphics, hintText, hintFont, hintBounds, theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    private static int Measure(string text, Font font)
    {
        return TextRenderer.MeasureText(text, font,
            new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
    }

    private void OnHeaderMouseDown(object? sender, MouseEventArgs e)
    {
        // Moving the window would cancel the recording.
        if (e.Button != MouseButtons.Left || IsRecording) return;
        ReleaseCapture();
        SendMessage(Handle, WmNclbuttondown, HtCaption, IntPtr.Zero);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);

        if (m.Msg != WmNchittest || m.Result.ToInt32() != HtClient) return;

        // Resizing the frame would cancel the recording, so the chrome keeps the
        // default hit test and no resize handle appears.
        if (IsRecording) return;

        var screenPoint = new Point(
            (short)(m.LParam.ToInt64() & 0xFFFF),
            (short)((m.LParam.ToInt64() >> 16) & 0xFFFF));
        var point = PointToClient(screenPoint);
        var band = FrameWidth;
        var left = point.X < band;
        var right = point.X >= ClientSize.Width - band;
        var top = point.Y < band;
        var bottom = point.Y >= ClientSize.Height - band;

        m.Result = (left, right, top, bottom) switch
        {
            (true, _, true, _) => HtTopLeft,
            (_, true, true, _) => HtTopRight,
            (true, _, _, true) => HtBottomLeft,
            (_, true, _, true) => HtBottomRight,
            (true, _, _, _) => HtLeft,
            (_, true, _, _) => HtRight,
            (_, _, true, _) => HtTop,
            (_, _, _, true) => HtBottom,
            _ => m.Result,
        };
    }

    private void UpdateButtonLabels()
    {
        if (header.ClientSize.Width <= 0) return;
        var roomy = HoleRect().Width >= D(SmallWindowSize);
        recordButton.Text = roomy ? $"Record as {settings.OutputFormat.DisplayName()}" : "";
        stopButton.Text = roomy ? "Stop" : "";
        LayoutHeader();
    }

    private void LayoutHeader()
    {
        var width = header.ClientSize.Width;
        if (width <= D(80)) return;

        var padding = D(8);
        var height = D(Ui.ControlHeight);
        var y = (header.Height - height) / 2;

        var right = width - padding;
        closeButton.Bounds = new Rectangle(right - D(40), y, D(40), height);
        right = closeButton.Left;
        minimizeButton.Bounds = new Rectangle(right - D(40), y, D(40), height);
        right = minimizeButton.Left - D(8);
        menuButton.Bounds = new Rectangle(right - D(36), y, D(36), height);

        var x = padding;
        var split = recordButton.Visible && formatButton.Visible;
        recordButton.Corners = split ? Corners.TopLeft | Corners.BottomLeft : Corners.All;
        formatButton.Corners = split ? Corners.TopRight | Corners.BottomRight : Corners.All;

        if (recordButton.Visible)
        {
            recordButton.Bounds = new Rectangle(x, y, ButtonWidth(recordButton), height);
            x = recordButton.Right + D(split ? 0 : 6);
        }

        if (stopButton.Visible)
        {
            stopButton.Bounds = new Rectangle(x, y, ButtonWidth(stopButton), height);
            x = stopButton.Right + D(6);
        }

        if (formatButton.Visible)
        {
            // Overlap the label segment by one pixel so the two fills meet
            // without a hairline; keep the outer edge in the same place.
            formatButton.Bounds = new Rectangle(
                split ? x - D(1) : x, y, D(split ? 27 : 34), height);
        }
    }

    private int ButtonWidth(PeekButton button)
    {
        var textWidth = string.IsNullOrEmpty(button.Text)
            ? 0
            : Measure(button.Text, button.Font);
        if (textWidth == 0)
        {
            return D(34);
        }

        var iconWidth = button.Icon == PeekIcon.None ? 0 : D(button.IconLogicalSize);
        var gapWidth = iconWidth > 0 ? D(8) : 0;
        return Math.Max(D(34), textWidth + iconWidth + gapWidth + D(26));
    }

    private void OnSettingsChanged()
    {
        BackColor = theme.Chrome;
        header.BackColor = theme.Chrome;
        UpdateButtonLabels();
        header.Invalidate();
        Invalidate();
        HotkeyManager.Apply(settings.KeybindingToggleRecording);
    }

    private void NotifyAreaChanged()
    {
        if (state != State.Recording) return;
        recorder.Cancel();
        LeaveRecordingUi();
    }

    private void ToggleRecording()
    {
        // A hidden or minimized window has no visible capture area, so a
        // recording started by the shortcut would capture something else.
        if (state == State.Idle && (!Visible || WindowState == FormWindowState.Minimized))
        {
            return;
        }

        switch (state)
        {
            case State.Idle:
                BeginRecording();
                break;
            case State.CountingDown:
            case State.Recording:
                RequestStop();
                break;
        }
    }

    private async void BeginRecording()
    {
        if (state != State.Idle) return;

        state = State.CountingDown;
        recordButton.Visible = false;
        stopButton.Visible = true;
        stopButton.Enabled = true;
        formatButton.Visible = false;
        menuButton.Enabled = false;
        tooltip.Active = false;
        tooltip.Hide(recordButton);
        tooltip.Hide(formatButton);
        tooltip.Hide(menuButton);
        UpdateButtonLabels();

        try
        {
            for (var remaining = settings.StartDelay; remaining > 0; remaining--)
            {
                if (state != State.CountingDown) return;
                stateText = remaining.ToString();
                header.Invalidate();
                await Task.Delay(1000);
            }

            if (state != State.CountingDown) return;
            state = State.Recording;
            stateText = "00:00";
            header.Invalidate();

            // Give the header a moment to repaint before the capture starts.
            await Task.Delay(120);
            if (state != State.Recording) return;

            recorder.Start(HoleScreenRect());
            clockTimer.Start();
        }
        catch (Exception e)
        {
            clockTimer.Stop();
            LeaveRecordingUi();
            ErrorDialog.Show(this, "Recording could not be started due to an unexpected error.", e);
        }
    }

    private void RequestStop()
    {
        if (state == State.CountingDown)
        {
            LeaveRecordingUi();
            return;
        }

        if (state != State.Recording) return;

        if (!recorder.IsRecording)
        {
            LeaveRecordingUi();
            return;
        }

        clockTimer.Stop();
        stopButton.Enabled = false;
        var pending = recorder.StopAsync();
        if (!recorder.HasPendingRender)
        {
            LeaveRecordingUi();
            return;
        }

        state = State.Rendering;
        stateText = "Rendering\u2026";
        header.Invalidate();
        _ = FinishRecordingAsync(pending);
    }

    private async Task FinishRecordingAsync(Task<string?> pending)
    {
        using var dialog = CreateSaveDialog();
        if (ShowSaveDialog(dialog) != DialogResult.OK)
        {
            recorder.Cancel();
            LeaveRecordingUi();
            return;
        }

        try
        {
            var file = await pending;
            if (file == null || !File.Exists(file))
            {
                return;
            }

            File.Copy(file, dialog.FileName, true);
            settings.SaveFolder = Path.GetDirectoryName(dialog.FileName) ?? "";
            settings.Save();
            HandleSavedFile(dialog.FileName);
        }
        catch (Exception e)
        {
            ErrorDialog.Show(this, "The file could not be saved to the selected location.", e);
        }
        finally
        {
            recorder.Discard();
            LeaveRecordingUi();
        }
    }

    private SaveFileDialog CreateSaveDialog()
    {
        var extension = settings.OutputFormat.Extension();
        return new SaveFileDialog
        {
            Title = "Save animation",
            Filter = $"{settings.OutputFormat.DisplayName()} (*.{extension})|*.{extension}",
            DefaultExt = extension,
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Utils.DefaultSaveFolder(),
            FileName = Utils.FormatFileName(settings.DefaultFileNameFormat, DateTime.Now) + "." + extension,
        };
    }

    private void HandleSavedFile(string path)
    {
        if (!settings.OpenFileManagerAfterSaving) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Launching the file manager failed: {e.Message}");
        }
    }

    private void LeaveRecordingUi()
    {
        state = State.Idle;
        stateText = null;
        clockTimer.Stop();
        recordButton.Visible = true;
        stopButton.Visible = false;
        stopButton.Enabled = true;
        formatButton.Visible = true;
        menuButton.Enabled = true;
        tooltip.Active = true;
        UpdateButtonLabels();
        header.Invalidate();
    }

    private void OnRecorderAborted(RecordingException error)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(() => OnRecorderAborted(error));
            }
            catch (InvalidOperationException)
            {
                // Window already gone.
            }

            return;
        }

        if (state == State.Recording)
        {
            LeaveRecordingUi();
        }

        ErrorDialog.Show(this, "An unexpected error occurred during recording. Recording was aborted.",
            error);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        SaveBounds();

        // Closing hides the window instead of quitting; only the tray icon or
        // Application.Exit() ends the process.
        if (e.CloseReason == CloseReason.UserClosing && !TrayIcon.Quitting)
        {
            e.Cancel = true;
            if (state is State.CountingDown or State.Recording)
            {
                recorder.Cancel();
                LeaveRecordingUi();
            }

            Hide();
            TrayIcon.NotifyHidden();
            return;
        }

        Settings.Changed -= OnSettingsChanged;
        HotkeyManager.Pressed -= ToggleRecording;
        clockTimer.Stop();

        if (state is State.Recording or State.CountingDown or State.Rendering)
        {
            recorder.Cancel();
        }
    }

    private void SaveBounds()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        settings.WindowX = bounds.X;
        settings.WindowY = bounds.Y;
        settings.WindowWidth = bounds.Width;
        settings.WindowHeight = bounds.Height;
        settings.Save();
    }

    private void ShowFormatMenu()
    {
        tooltip.Hide(formatButton);
        var menu = Menus.Create(checkable: true);
        foreach (var format in new[] { OutputFormat.Gif, OutputFormat.Apng, OutputFormat.Webm })
        {
            var item = Menus.Item(format.DisplayName(), () =>
            {
                settings.OutputFormat = format;
                settings.NotifyChanged();
            });
            item.Checked = settings.OutputFormat == format;
            menu.Items.Add(item);
        }

        menu.Show(formatButton, new Point(0, formatButton.Height + D(2)));
    }

    private void ShowMenu()
    {
        tooltip.Hide(menuButton);
        var menu = Menus.Create();
        menu.Items.Add(Menus.Item("New window", () => new MainForm().Show()));
        menu.Items.Add(Menus.Item("Set window size", ShowSetSizeDialog));
        menu.Items.Add(Menus.Separator());
        menu.Items.Add(Menus.Item("Preferences", ShowPreferences));
        menu.Items.Add(Menus.Item("About Peek", ShowAbout));
        menu.Show(menuButton, new Point(0, menuButton.Height + D(2)));
    }

    private void ShowSetSizeDialog()
    {
        var hole = HoleRect();
        using var dialog = new SetSizeDialog(hole.Width, hole.Height);
        if (ShowDialogAbove(dialog) != DialogResult.OK) return;
        ResizeRecordingArea(dialog.ResultWidth, dialog.ResultHeight);
    }

    private void ResizeRecordingArea(int width, int height)
    {
        if (state != State.Idle) return;
        var hole = HoleRect();
        Size = new Size(Width + (width - hole.Width), Height + (height - hole.Height));
    }

    private void ShowPreferences()
    {
        using var dialog = new PreferencesForm();
        ShowDialogAbove(dialog);
    }

    private void ShowAbout()
    {
        using var dialog = new AboutDialog();
        ShowDialogAbove(dialog);
    }

    private DialogResult ShowDialogAbove(Form dialog)
    {
        var wasTopMost = TopMost;
        TopMost = false;
        try
        {
            return dialog.ShowDialog(this);
        }
        finally
        {
            TopMost = wasTopMost;
            ApplyRegion();
        }
    }

    private DialogResult ShowSaveDialog(SaveFileDialog dialog)
    {
        var wasTopMost = TopMost;
        TopMost = false;
        try
        {
            return dialog.ShowDialog(this);
        }
        finally
        {
            TopMost = wasTopMost;
            ApplyRegion();
        }
    }
}
