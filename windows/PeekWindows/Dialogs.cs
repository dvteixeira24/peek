using System.Diagnostics;

namespace Peek;

public static class ErrorDialog
{
    public static void Show(IWin32Window owner, string summary, Exception? error = null)
    {
        var text = error == null ? summary : $"{summary}\n\n{error.Message}";
        MessageBox.Show(owner, text, "Peek", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}

/// <summary>
/// Preferences, mirroring the original Linux dialog and its settings keys.
/// Changes are applied immediately.
/// </summary>
public sealed class PreferencesForm : Form
{
    private const int RowWidthLogical = 500;

    private readonly Settings settings = Settings.Instance;
    private readonly Theme theme = Theme.Current;
    private readonly FlowLayoutPanel column;
    private readonly KeyChip hotkeyValue;

    public PreferencesForm()
    {
        Text = "Peek preferences";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = theme.Window;
        ForeColor = theme.Text;
        Font = Ui.Body();
        Padding = new Padding(D(24));

        column = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = theme.Window,
        };
        // Padding on the form only sizes the window; a positioned child still
        // sits at the origin, so the column keeps the same inset itself.
        column.Location = new Point(D(24), D(24));
        Controls.Add(column);

        hotkeyValue = new KeyChip
        {
            Width = D(132),
            Height = D(28),
            Value = DisplayHotkey(settings.KeybindingToggleRecording),
        };

        AddSection("User interface");
        AddRow(Check("Open file manager after saving",
            settings.OpenFileManagerAfterSaving, value =>
            {
                settings.OpenFileManagerAfterSaving = value;
                settings.Save();
            }));
        AddRow(Check("Prefer dark theme",
            settings.PreferDarkTheme, value =>
            {
                settings.PreferDarkTheme = value;
                settings.NotifyChanged();
                ApplyTheme();
            }));
        AddRow("Start / stop recording", BuildHotkeyEditor(
            () => settings.KeybindingToggleRecording,
            value => settings.KeybindingToggleRecording = value,
            HotkeyManager.Apply));
        AddRow("Show Peek window", BuildHotkeyEditor(
            () => settings.KeybindingShowWindow,
            value => settings.KeybindingShowWindow = value,
            HotkeyManager.ApplyShowWindow));

        AddSection("Startup");
        AddRow(Check("Start Peek when I sign in", Autostart.Enabled, value =>
            Autostart.Enabled = value));

        AddSection("Recording");
        AddRow("Output format", BuildFormatSelector());
        AddRow("Framerate", Number(settings.Framerate, 1, 60, value =>
        {
            settings.Framerate = value;
            settings.Save();
        }));
        AddRow("Resolution downsampling", Number(settings.Downsample, 1, 4, value =>
        {
            settings.Downsample = value;
            settings.Save();
        }));
        AddRow("Delay in seconds before recording starts",
            Number(settings.StartDelay, 0, 60, value =>
            {
                settings.StartDelay = value;
                settings.Save();
            }));
        AddRow(Check("Capture mouse cursor", settings.CaptureMouse, value =>
        {
            settings.CaptureMouse = value;
            settings.Save();
        }));

        // Sound capture is PulseAudio only in the GTK version and has no
        // equivalent on Windows, so like unavailable gifski it stays hidden.

        var footer = new Panel
        {
            Width = D(RowWidthLogical),
            Height = D(Ui.ControlHeight),
            Margin = new Padding(0, 18, 0, 0),
            BackColor = theme.Window,
        };
        var close = new PeekButton
        {
            Text = "Close",
            Variant = PeekButtonVariant.Neutral,
            Width = D(88),
            Height = D(Ui.ControlHeight),
            Location = new Point(footer.Width - D(88), 0),
        };
        close.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };
        footer.Controls.Add(close);
        column.Controls.Add(footer);

        AcceptButton = close;
        CancelButton = close;
        Ui.AttachWindowTheme(this);
    }

    private int D(int value) => LogicalToDeviceUnits(value);

    private void ApplyTheme()
    {
        var current = Theme.Current;
        BackColor = current.Window;
        ForeColor = current.Text;
        column.BackColor = current.Window;
        Retheme(this, current);
        Ui.ApplyWindowTheme(this);
        Invalidate(true);
    }

    private static void Retheme(Control root, Theme current)
    {
        foreach (Control control in root.Controls)
        {
            control.BackColor = current.Window;
            if (control is Label label)
            {
                label.ForeColor = current.Text;
            }

            Retheme(control, current);
        }
    }

    private Control BuildHotkeyEditor(Func<string> read, Action<string> write,
        Func<string, bool> apply)
    {
        var panel = new Panel
        {
            Width = D(224),
            Height = D(32),
            BackColor = theme.Window,
        };

        var change = new PeekButton
        {
            Text = "Change",
            Variant = PeekButtonVariant.Neutral,
            Width = D(84),
            Height = D(Ui.ControlHeight),
            Location = new Point(panel.Width - D(84), 0),
        };
        change.Click += (_, _) =>
        {
            using var dialog = new HotkeyDialog(read());
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var accelerator = dialog.Accelerator ?? "";
            write(accelerator);
            if (!apply(accelerator) && !string.IsNullOrEmpty(accelerator))
            {
                MessageBox.Show(this, "This shortcut is already used by another application.",
                    "Peek", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            hotkeyValue.Value = DisplayHotkey(read());
            settings.NotifyChanged();
        };

        hotkeyValue.Location = new Point(0, D(2));
        panel.Controls.Add(hotkeyValue);
        panel.Controls.Add(change);
        return panel;
    }

    private static string DisplayHotkey(string accelerator) =>
        string.IsNullOrEmpty(accelerator) ? "deactivated" : accelerator;

    private Control BuildFormatSelector()
    {
        var select = new PeekSelect
        {
            Width = D(160),
        };
        select.SetItems(new[] { "GIF", "APNG", "WebM" });
        select.SelectedIndex = settings.OutputFormat switch
        {
            OutputFormat.Apng => 1,
            OutputFormat.Webm => 2,
            _ => 0,
        };
        select.SelectedIndexChanged += (_, _) =>
        {
            settings.OutputFormat = select.SelectedIndex switch
            {
                1 => OutputFormat.Apng,
                2 => OutputFormat.Webm,
                _ => OutputFormat.Gif,
            };
            settings.NotifyChanged();
        };
        return select;
    }

    private PeekNumberBox Number(int value, int minimum, int maximum, Action<int> changed)
    {
        var input = new PeekNumberBox
        {
            Minimum = minimum,
            Maximum = maximum,
            Width = D(120),
        };
        input.Value = value;
        input.ValueChanged += (_, _) => changed(input.Value);
        return input;
    }

    private PeekCheckBox Check(string text, bool value, Action<bool> changed)
    {
        var box = new PeekCheckBox
        {
            Text = text,
            Checked = value,
            Width = D(RowWidthLogical),
            Height = D(26),
        };
        box.CheckedChanged += (_, _) => changed(box.Checked);
        return box;
    }

    private void AddSection(string title)
    {
        var label = new Label
        {
            Text = title,
            AutoSize = true,
            Font = Ui.Body(10f, FontStyle.Bold),
            ForeColor = theme.Text,
            BackColor = theme.Window,
            Margin = new Padding(0, column.Controls.Count == 0 ? 0 : D(26), 0, D(8)),
        };
        column.Controls.Add(label);
    }

    private void AddRow(Control control) => column.Controls.Add(Row(null, control));

    private void AddRow(string label, Control control) => column.Controls.Add(Row(label, control));

    private Panel Row(string? label, Control control)
    {
        var height = D(Ui.RowHeight);
        var row = new Panel
        {
            Width = D(RowWidthLogical),
            Height = height,
            Margin = new Padding(0, 1, 0, 1),
            BackColor = theme.Window,
        };

        if (label != null)
        {
            var labelWidth = Math.Max(D(80), row.Width - control.Width - D(12));
            row.Controls.Add(new Label
            {
                Text = label,
                AutoSize = false,
                Width = labelWidth,
                Height = height,
                ForeColor = theme.Text,
                BackColor = theme.Window,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = Padding.Empty,
            });
            control.AccessibleName = label;
            control.Location = new Point(
                row.Width - control.Width,
                (height - control.Height) / 2);
        }
        else
        {
            control.Location = new Point(0, (height - control.Height) / 2);
        }

        row.Controls.Add(control);
        return row;
    }
}

public sealed class SetSizeDialog : Form
{
    private readonly PeekNumberBox widthInput;
    private readonly PeekNumberBox heightInput;

    public SetSizeDialog(int width, int height)
    {
        var theme = Theme.Current;
        Text = "Set window size";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = theme.Window;
        ForeColor = theme.Text;
        Font = Ui.Body();
        ClientSize = new Size(D(380), D(180));

        widthInput = SizeInput(width, D(24));
        heightInput = SizeInput(height, D(68));

        Controls.Add(SizeLabel("Width", D(24)));
        Controls.Add(SizeLabel("Height", D(68)));
        Controls.Add(widthInput);
        Controls.Add(heightInput);

        var cancel = new PeekButton
        {
            Text = "Cancel",
            Variant = PeekButtonVariant.Neutral,
            Width = D(88),
            Height = D(Ui.ControlHeight),
            Location = new Point(ClientSize.Width - D(24) - D(100) - D(8) - D(88), D(120)),
        };
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var accept = new PeekButton
        {
            Text = "Set size",
            Variant = PeekButtonVariant.Accent,
            Width = D(100),
            Height = D(Ui.ControlHeight),
            Location = new Point(ClientSize.Width - D(24) - D(100), D(120)),
        };
        accept.Click += (_, _) =>
        {
            // Enter presses AcceptButton before the field's Leave commits the typed text.
            widthInput.Commit();
            heightInput.Commit();
            ResultWidth = widthInput.Value;
            ResultHeight = heightInput.Value;
            DialogResult = DialogResult.OK;
            Close();
        };

        Controls.Add(cancel);
        Controls.Add(accept);
        AcceptButton = accept;
        CancelButton = cancel;
        Ui.AttachWindowTheme(this);
    }

    public int ResultWidth { get; private set; }

    public int ResultHeight { get; private set; }

    private int D(int value) => LogicalToDeviceUnits(value);

    private PeekNumberBox SizeInput(int value, int top) => new()
    {
        Minimum = 1,
        Maximum = 10000,
        Width = D(160),
        Value = value,
        Location = new Point(ClientSize.Width - D(24) - D(160), top),
    };

    private Label SizeLabel(string text, int top) => new()
    {
        Text = text,
        AutoSize = false,
        Width = D(156),
        Height = D(Ui.ControlHeight),
        ForeColor = Theme.Current.Text,
        BackColor = Theme.Current.Window,
        TextAlign = ContentAlignment.MiddleLeft,
        Location = new Point(D(24), top),
    };
}

public sealed class HotkeyDialog : Form
{
    private readonly Label hint;

    public HotkeyDialog(string current)
    {
        var theme = Theme.Current;
        Text = "Change shortcut";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = theme.Window;
        ForeColor = theme.Text;
        Font = Ui.Body();
        ClientSize = new Size(LogicalToDeviceUnits(400), LogicalToDeviceUnits(154));
        KeyPreview = true;

        hint = new Label
        {
            Text = "Press the new shortcut, or Backspace to deactivate it.",
            ForeColor = theme.Text,
            BackColor = theme.Window,
            AutoSize = false,
            Width = ClientSize.Width - LogicalToDeviceUnits(48),
            Height = LogicalToDeviceUnits(24),
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(LogicalToDeviceUnits(24), LogicalToDeviceUnits(22)),
        };
        var currentLabel = new Label
        {
            Text = "Current: " + (string.IsNullOrEmpty(current) ? "deactivated" : current),
            ForeColor = theme.Muted,
            BackColor = theme.Window,
            AutoSize = false,
            Width = ClientSize.Width - LogicalToDeviceUnits(48),
            Height = LogicalToDeviceUnits(22),
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(LogicalToDeviceUnits(24), LogicalToDeviceUnits(52)),
        };
        var cancel = new PeekButton
        {
            Text = "Cancel",
            Variant = PeekButtonVariant.Neutral,
            Width = LogicalToDeviceUnits(88),
            Height = LogicalToDeviceUnits(Ui.ControlHeight),
            Location = new Point(
                ClientSize.Width - LogicalToDeviceUnits(24) - LogicalToDeviceUnits(88),
                ClientSize.Height - LogicalToDeviceUnits(24) - LogicalToDeviceUnits(Ui.ControlHeight)),
        };
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        Controls.Add(hint);
        Controls.Add(currentLabel);
        Controls.Add(cancel);
        CancelButton = cancel;
        Ui.AttachWindowTheme(this);

        KeyDown += OnKeyDown;
    }

    public string? Accelerator { get; private set; }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu
            or Keys.LWin or Keys.RWin or Keys.None)
        {
            return;
        }

        if (e.KeyCode == Keys.Escape && e.Modifiers == Keys.None)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        if (e.KeyCode == Keys.Back)
        {
            Accelerator = "";
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        var modifiers = new List<string>();
        if (e.Control) modifiers.Add("Ctrl");
        if (e.Alt) modifiers.Add("Alt");
        if (e.Shift) modifiers.Add("Shift");

        if (modifiers.Count == 0)
        {
            hint.Text = "Use at least one modifier key: Ctrl, Alt or Shift.";
            return;
        }

        var key = e.KeyCode.ToString();
        if (key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1]))
        {
            key = key[1..];
        }

        Accelerator = string.Join("+", modifiers) + "+" + key;
        DialogResult = DialogResult.OK;
        Close();
    }
}

public sealed class AboutDialog : Form
{
    public AboutDialog()
    {
        var theme = Theme.Current;
        Text = "About Peek";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = theme.Window;
        ForeColor = theme.Text;
        Font = Ui.Body();
        ClientSize = new Size(LogicalToDeviceUnits(460), LogicalToDeviceUnits(268));

        var name = new Label
        {
            Text = "Peek",
            Font = Ui.Display(20f, FontStyle.Bold),
            ForeColor = theme.Text,
            BackColor = theme.Window,
            AutoSize = true,
            Location = new Point(LogicalToDeviceUnits(24), LogicalToDeviceUnits(18)),
        };
        var version = new Label
        {
            Text = $"Version {Defaults.Version} for Windows",
            ForeColor = theme.Muted,
            BackColor = theme.Window,
            AutoSize = true,
            Location = new Point(LogicalToDeviceUnits(26), LogicalToDeviceUnits(58)),
        };
        var comments = new Label
        {
            Text = "Animated GIF recorder",
            ForeColor = theme.Text,
            BackColor = theme.Window,
            Font = Ui.Body(9.5f),
            AutoSize = true,
            Location = new Point(LogicalToDeviceUnits(26), LogicalToDeviceUnits(84)),
        };
        var link = new LinkLabel
        {
            Text = "https://github.com/phw/peek",
            AutoSize = true,
            BackColor = theme.Window,
            LinkColor = theme.Accent,
            ActiveLinkColor = theme.AccentHover,
            VisitedLinkColor = theme.Accent,
            Location = new Point(LogicalToDeviceUnits(26), LogicalToDeviceUnits(112)),
        };
        link.LinkClicked += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://github.com/phw/peek")
                {
                    UseShellExecute = true,
                });
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"Opening the website failed: {e.Message}");
            }
        };
        link.LinkBehavior = LinkBehavior.HoverUnderline;

        var license = new Label
        {
            Text = "Licensed under the GNU General Public License, version 3 or later.\n"
                + "Copyright (c) 2015-2024 Philipp Wolfer and contributors.",
            ForeColor = theme.Muted,
            BackColor = theme.Window,
            Font = Ui.Body(8.5f),
            AutoSize = false,
            Width = ClientSize.Width - LogicalToDeviceUnits(52),
            Height = LogicalToDeviceUnits(40),
            Location = new Point(LogicalToDeviceUnits(26), LogicalToDeviceUnits(150)),
        };

        var close = new PeekButton
        {
            Text = "Close",
            Variant = PeekButtonVariant.Neutral,
            Width = LogicalToDeviceUnits(88),
            Height = LogicalToDeviceUnits(Ui.ControlHeight),
            Location = new Point(
                ClientSize.Width - LogicalToDeviceUnits(24) - LogicalToDeviceUnits(88),
                ClientSize.Height - LogicalToDeviceUnits(24) - LogicalToDeviceUnits(Ui.ControlHeight)),
        };
        close.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        Controls.Add(name);
        Controls.Add(version);
        Controls.Add(comments);
        Controls.Add(link);
        Controls.Add(license);
        Controls.Add(close);
        AcceptButton = close;
        CancelButton = close;
        Ui.AttachWindowTheme(this);
    }
}
