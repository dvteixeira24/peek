using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Peek;

/// <summary>Which corners of a rounded rectangle are actually rounded.</summary>
[Flags]
public enum Corners
{
    None = 0,
    TopLeft = 1,
    TopRight = 2,
    BottomRight = 4,
    BottomLeft = 8,
    All = TopLeft | TopRight | BottomRight | BottomLeft,
}

/// <summary>
/// Shared visual primitives: type scale, spacing and drawn iconography. Icons
/// are authored paths so stroke weight and optical size stay consistent
/// between the header, the menus and the dialogs.
/// </summary>
public static class Ui
{
    public const int Radius = 6;
    public const int RadiusSmall = 4;
    public const int RadiusMenu = 8;
    public const int ControlHeight = 32;
    public const int RowHeight = 36;

    /// <summary>True while the last input came from the keyboard, so focus rings only show then.</summary>
    public static bool KeyboardCues { get; set; }

    private static readonly string BodyFamily = PickFamily(
        "Segoe UI Variable Text", "Segoe UI", "Tahoma");
    private static readonly string DisplayFamily = PickFamily(
        "Segoe UI Variable Display", "Segoe UI Variable Text", "Segoe UI");
    private static readonly Dictionary<(string, float, FontStyle), Font> FontCache = new();

    public static Font Body(float size = 9f, FontStyle style = FontStyle.Regular)
        => FontFor(BodyFamily, size, style);

    public static Font Display(float size, FontStyle style = FontStyle.Regular)
        => FontFor(DisplayFamily, size, style);

    private static string PickFamily(params string[] candidates)
    {
        try
        {
            using var installed = new InstalledFontCollection();
            var names = installed.Families
                .Select(family => family.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var candidate in candidates)
            {
                if (names.Contains(candidate)) return candidate;
            }
        }
        catch
        {
            // Font enumeration can fail in constrained sessions.
        }

        return SystemFonts.MessageBoxFont?.FontFamily.Name ?? "Segoe UI";
    }

    private static Font FontFor(string family, float size, FontStyle style)
    {
        var key = (family, size, style);
        if (FontCache.TryGetValue(key, out var cached)) return cached;
        var font = new Font(family, size, style, GraphicsUnit.Point);
        FontCache[key] = font;
        return font;
    }

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => RoundedRect(bounds, radius, Corners.All);

    /// <summary>
    /// Builds the outline clockwise from the top edge, rounding only the
    /// requested corners, so adjacent controls can share one pill.
    /// </summary>
    public static GraphicsPath RoundedRect(Rectangle bounds, int radius, Corners corners)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (radius <= 0 || corners == Corners.None || diameter < 2)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var r = diameter / 2f;
        var topLeft = corners.HasFlag(Corners.TopLeft);
        var topRight = corners.HasFlag(Corners.TopRight);
        var bottomRight = corners.HasFlag(Corners.BottomRight);
        var bottomLeft = corners.HasFlag(Corners.BottomLeft);

        if (topLeft)
        {
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        }

        path.AddLine(
            bounds.Left + (topLeft ? r : 0), bounds.Top,
            bounds.Right - (topRight ? r : 0), bounds.Top);
        if (topRight)
        {
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        }

        path.AddLine(
            bounds.Right, bounds.Top + (topRight ? r : 0),
            bounds.Right, bounds.Bottom - (bottomRight ? r : 0));
        if (bottomRight)
        {
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter,
                diameter, diameter, 0, 90);
        }

        path.AddLine(
            bounds.Right - (bottomRight ? r : 0), bounds.Bottom,
            bounds.Left + (bottomLeft ? r : 0), bounds.Bottom);
        if (bottomLeft)
        {
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        }

        path.AddLine(
            bounds.Left, bounds.Bottom - (bottomLeft ? r : 0),
            bounds.Left, bounds.Top + (topLeft ? r : 0));
        path.CloseFigure();
        return path;
    }

    public static void Fill(Graphics g, Rectangle bounds, int radius, Color color,
        Corners corners = Corners.All)
    {
        using var path = RoundedRect(bounds, radius, corners);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void Stroke(Graphics g, Rectangle bounds, int radius, Color color,
        float weight = 1f, Corners corners = Corners.All)
    {
        using var path = RoundedRect(bounds, radius, corners);
        using var pen = new Pen(color, weight);
        g.DrawPath(pen, path);
    }

    public static void Chevron(Graphics g, RectangleF box, Color color, bool up = false, float weight = 1.5f)
    {
        using var pen = StrokePen(color, weight);
        var left = new PointF(box.Left, box.Top + box.Height * (up ? 0.65f : 0.35f));
        var middle = new PointF(box.Left + box.Width / 2f, box.Top + box.Height * (up ? 0.25f : 0.75f));
        var right = new PointF(box.Right, box.Top + box.Height * (up ? 0.65f : 0.35f));
        g.DrawLines(pen, new[] { left, middle, right });
    }

    public static void Checkmark(Graphics g, Rectangle box, Color color, float weight = 1.7f)
    {
        using var pen = StrokePen(color, weight);
        var left = new PointF(box.Left, box.Top + box.Height * 0.55f);
        var middle = new PointF(box.Left + box.Width * 0.36f, box.Bottom - box.Height * 0.1f);
        var right = new PointF(box.Right, box.Top + box.Height * 0.12f);
        g.DrawLines(pen, new[] { left, middle, right });
    }

    public static void Minimize(Graphics g, Rectangle box, Color color, float weight = 1.4f)
    {
        using var pen = StrokePen(color, weight);
        var y = box.Top + box.Height / 2f;
        g.DrawLine(pen, box.Left, y, box.Right, y);
    }

    public static void Close(Graphics g, Rectangle box, Color color, float weight = 1.4f)
    {
        using var pen = StrokePen(color, weight);
        g.DrawLine(pen, box.Left, box.Top, box.Right, box.Bottom);
        g.DrawLine(pen, box.Right, box.Top, box.Left, box.Bottom);
    }

    public static void MenuIcon(Graphics g, Rectangle box, Color color, float weight = 1.5f)
    {
        using var pen = StrokePen(color, weight);
        var step = (box.Height - 2f) / 2f;
        var y = box.Top + 1f;
        for (var i = 0; i < 3; i++)
        {
            g.DrawLine(pen, box.Left, y, box.Right, y);
            y += step;
        }
    }

    public static void RecordDot(Graphics g, Rectangle box, Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, box);
    }

    public static void StopSquare(Graphics g, Rectangle box, Color color)
    {
        using var path = RoundedRect(box, 2);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void FocusRing(Graphics g, Rectangle bounds, Color color, int radius,
        Corners corners = Corners.All)
    {
        var ring = Rectangle.Inflate(bounds, -2, -2);
        using var path = RoundedRect(ring, Math.Max(2, radius - 1), corners);
        using var pen = new Pen(Color.FromArgb(210, color), 1f);
        g.DrawPath(pen, path);
    }

    /// <summary>Matches the window frame of dialogs to the dark or light theme.</summary>
    public static void ApplyWindowTheme(Form form)
    {
        if (!form.IsHandleCreated) return;
        var theme = Theme.Current;
        var dark = Settings.Instance.PreferDarkTheme ? 1 : 0;
        var caption = ColorRef(theme.Chrome);
        var text = ColorRef(theme.Text);
        var border = ColorRef(theme.Border);
        try
        {
            _ = DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 36, ref text, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
        }
        catch
        {
            // Older Windows versions ignore the immersive dark mode attributes.
        }
    }

    private static int ColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);

    /// <summary>Re-applies the frame colour once the window is created and shown.</summary>
    public static void AttachWindowTheme(Form form)
    {
        form.HandleCreated += (_, _) => ApplyWindowTheme(form);
        form.Shown += (_, _) => ApplyWindowTheme(form);
        form.Deactivate += (_, _) => KeyboardCues = false;
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute,
        ref int value, int size);

    private static Pen StrokePen(Color color, float weight)
    {
        return new Pen(color, weight)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
    }
}

/// <summary>Tracks whether the user is driving the UI from the keyboard.</summary>
public sealed class InputModeFilter : IMessageFilter
{
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmLeftButtonDown = 0x0201;
    private const int WmRightButtonDown = 0x0204;
    private const int WmMiddleButtonDown = 0x0207;

    public bool PreFilterMessage(ref Message m)
    {
        switch (m.Msg)
        {
            case WmKeyDown:
            case WmSysKeyDown:
                Ui.KeyboardCues = true;
                break;
            case WmLeftButtonDown:
            case WmRightButtonDown:
            case WmMiddleButtonDown:
                Ui.KeyboardCues = false;
                break;
        }

        return false;
    }
}
