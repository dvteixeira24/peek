namespace Peek;

/// <summary>
/// Colour tokens for the window chrome, fields and controls. Dark is the
/// default like the GTK version's gtk_application_prefer_dark_theme.
/// </summary>
public sealed class Theme
{
    public Color Window { get; init; }
    public Color Chrome { get; init; }
    public Color ChromeHover { get; init; }
    public Color Field { get; init; }
    public Color Control { get; init; }
    public Color ControlHover { get; init; }
    public Color ControlPressed { get; init; }
    public Color Border { get; init; }
    public Color BorderStrong { get; init; }
    public Color Text { get; init; }
    public Color Muted { get; init; }
    public Color Accent { get; init; }
    public Color AccentHover { get; init; }
    public Color AccentPressed { get; init; }
    public Color Danger { get; init; }
    public Color DangerHover { get; init; }
    public Color DangerPressed { get; init; }

    public static readonly Theme Dark = new()
    {
        Window = Color.FromArgb(0x1e, 0x1f, 0x22),
        Chrome = Color.FromArgb(0x26, 0x28, 0x2c),
        ChromeHover = Color.FromArgb(0x34, 0x37, 0x3c),
        Field = Color.FromArgb(0x30, 0x33, 0x38),
        Control = Color.FromArgb(0x2f, 0x32, 0x37),
        ControlHover = Color.FromArgb(0x3a, 0x3e, 0x44),
        ControlPressed = Color.FromArgb(0x26, 0x29, 0x2d),
        Border = Color.FromArgb(0x3d, 0x41, 0x47),
        BorderStrong = Color.FromArgb(0x12, 0x13, 0x16),
        Text = Color.FromArgb(0xed, 0xef, 0xf2),
        Muted = Color.FromArgb(0xa2, 0xa8, 0xb0),
        Accent = Color.FromArgb(0x35, 0x84, 0xe4),
        AccentHover = Color.FromArgb(0x4a, 0x93, 0xec),
        AccentPressed = Color.FromArgb(0x2b, 0x6f, 0xc7),
        Danger = Color.FromArgb(0xe0, 0x1b, 0x24),
        DangerHover = Color.FromArgb(0xef, 0x4a, 0x52),
        DangerPressed = Color.FromArgb(0xb3, 0x16, 0x1e),
    };

    public static readonly Theme Light = new()
    {
        Window = Color.FromArgb(0xf7, 0xf6, 0xf5),
        Chrome = Color.FromArgb(0xf0, 0xef, 0xed),
        ChromeHover = Color.FromArgb(0xe2, 0xe0, 0xdd),
        Field = Color.FromArgb(0xff, 0xff, 0xff),
        Control = Color.FromArgb(0xe9, 0xe8, 0xe6),
        ControlHover = Color.FromArgb(0xde, 0xdc, 0xd8),
        ControlPressed = Color.FromArgb(0xd2, 0xcf, 0xca),
        Border = Color.FromArgb(0xcf, 0xcc, 0xc7),
        BorderStrong = Color.FromArgb(0xa9, 0xa5, 0xa0),
        Text = Color.FromArgb(0x1e, 0x21, 0x26),
        Muted = Color.FromArgb(0x5b, 0x60, 0x66),
        Accent = Color.FromArgb(0x1b, 0x6f, 0xd8),
        AccentHover = Color.FromArgb(0x2b, 0x7e, 0xe7),
        AccentPressed = Color.FromArgb(0x13, 0x59, 0xb3),
        Danger = Color.FromArgb(0xc0, 0x1c, 0x28),
        DangerHover = Color.FromArgb(0xd3, 0x32, 0x3d),
        DangerPressed = Color.FromArgb(0x99, 0x16, 0x1f),
    };

    public static Theme Current => Settings.Instance.PreferDarkTheme ? Dark : Light;
}

/// <summary>Double buffered panel used for the window header.</summary>
public sealed class DoubleBufferedPanel : Panel
{
    public DoubleBufferedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}
