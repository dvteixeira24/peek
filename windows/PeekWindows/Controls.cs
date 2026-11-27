using System.Drawing.Drawing2D;

namespace Peek;

public enum PeekIcon
{
    None,
    Record,
    Stop,
    Menu,
    Chevron,
    Minimize,
    Close,
}

public enum PeekButtonVariant
{
    Accent,
    Danger,
    Neutral,
    Ghost,
    WindowClose,
}

/// <summary>
/// Flat, owner drawn button used everywhere so the chrome, the dialogs and
/// the menus share one interaction and focus language.
/// </summary>
public sealed class PeekButton : Button
{
    private bool hover;
    private bool pressed;

    public PeekButton()
    {
        SetStyle(ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Ui.Body();
        Cursor = Cursors.Hand;
        TabStop = true;
        Height = Ui.ControlHeight;
    }

    public PeekIcon Icon { get; set; }

    public PeekButtonVariant Variant { get; set; } = PeekButtonVariant.Neutral;

    public int IconLogicalSize { get; set; } = 14;

    public int RadiusLogical { get; set; } = Ui.Radius;

    /// <summary>Rounded corners; a split control rounds only its outer edge.</summary>
    public Corners Corners { get; set; } = Corners.All;

    protected override void OnMouseEnter(EventArgs e)
    {
        hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = false;
        pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        pressed = true;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var theme = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Parent?.BackColor ?? theme.Chrome);

        var radius = LogicalToDeviceUnits(RadiusLogical);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var (fill, content, border) = Resolve(theme);

        if (fill.HasValue)
        {
            Ui.Fill(g, bounds, radius, fill.Value, Corners);
        }

        if (border.HasValue)
        {
            Ui.Stroke(g, bounds, radius, border.Value, 1f, Corners);
        }

        var iconSize = Icon == PeekIcon.None ? 0 : LogicalToDeviceUnits(IconLogicalSize);
        var gap = LogicalToDeviceUnits(8);
        var padding = Variant is PeekButtonVariant.Ghost or PeekButtonVariant.WindowClose
            ? 0
            : LogicalToDeviceUnits(12);
        var text = Text;
        var textWidth = string.IsNullOrEmpty(text)
            ? 0
            : TextRenderer.MeasureText(g, text, Font,
                new Size(int.MaxValue, Height),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        var contentWidth = iconSize
            + (iconSize > 0 && textWidth > 0 ? gap : 0)
            + textWidth;
        var x = Math.Max(LogicalToDeviceUnits(2), (Width - contentWidth) / 2);

        if (iconSize > 0)
        {
            var iconBox = new Rectangle(x, (Height - iconSize) / 2, iconSize, iconSize);
            DrawIcon(g, iconBox, content);
            x = iconBox.Right + (textWidth > 0 ? gap : 0);
        }

        if (textWidth > 0)
        {
            var textBounds = new Rectangle(x, 0, Math.Max(0, Width - x - padding), Height);
            TextRenderer.DrawText(g, text, Font, textBounds, content,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
                | TextFormatFlags.EndEllipsis);
        }

        if (Focused && Ui.KeyboardCues)
        {
            var focusColor = Variant is PeekButtonVariant.Accent or PeekButtonVariant.Danger
                || (Variant == PeekButtonVariant.WindowClose && hover)
                ? Color.White
                : theme.Accent;
            Ui.FocusRing(g, bounds, focusColor, radius, Corners);
        }
    }

    private (Color? fill, Color content, Color? border) Resolve(Theme theme)
    {
        if (!Enabled)
        {
            // Icons on the header stay transparent when disabled; only real
            // buttons fall back to the insensitive control surface.
            return Variant is PeekButtonVariant.Ghost or PeekButtonVariant.WindowClose
                ? (null, theme.Muted, null)
                : (theme.Control, theme.Muted, theme.Border);
        }

        return Variant switch
        {
            PeekButtonVariant.Accent => (
                pressed ? theme.AccentPressed : hover ? theme.AccentHover : theme.Accent,
                Color.White,
                null),
            PeekButtonVariant.Danger => (
                pressed ? theme.DangerPressed : hover ? theme.DangerHover : theme.Danger,
                Color.White,
                null),
            PeekButtonVariant.Neutral => (
                pressed ? theme.ControlPressed : hover ? theme.ControlHover : theme.Control,
                theme.Text,
                theme.Border),
            PeekButtonVariant.Ghost => (
                hover || pressed ? theme.ChromeHover : theme.Chrome,
                theme.Text,
                null),
            PeekButtonVariant.WindowClose => (
                hover || pressed ? theme.Danger : theme.Chrome,
                hover || pressed ? Color.White : theme.Text,
                null),
            _ => (null, theme.Text, null),
        };
    }

    private void DrawIcon(Graphics g, Rectangle box, Color color)
    {
        var inset = LogicalToDeviceUnits(2);
        switch (Icon)
        {
            case PeekIcon.Record:
                Ui.RecordDot(g, Rectangle.Inflate(box, -inset, -inset), color);
                break;
            case PeekIcon.Stop:
                Ui.StopSquare(g, Rectangle.Inflate(box, -LogicalToDeviceUnits(2),
                    -LogicalToDeviceUnits(2)), color);
                break;
            case PeekIcon.Menu:
                Ui.MenuIcon(g, new Rectangle(
                    box.X + inset,
                    box.Y + LogicalToDeviceUnits(3),
                    box.Width - inset * 2,
                    box.Height - LogicalToDeviceUnits(6)), color);
                break;
            case PeekIcon.Chevron:
                Ui.Chevron(g, new RectangleF(
                    box.X + inset,
                    box.Y + box.Height * 0.32f,
                    box.Width - inset * 2,
                    box.Height * 0.4f), color);
                break;
            case PeekIcon.Minimize:
                Ui.Minimize(g, new Rectangle(
                    box.X + inset,
                    box.Y,
                    box.Width - inset * 2,
                    box.Height), color);
                break;
            case PeekIcon.Close:
                Ui.Close(g, new Rectangle(
                    box.X + inset,
                    box.Y + inset,
                    box.Width - inset * 2,
                    box.Height - inset * 2), color);
                break;
        }
    }
}

/// <summary>Owner drawn checkbox: a 16px rounded box with a drawn check.</summary>
public sealed class PeekCheckBox : CheckBox
{
    private bool hover;

    public PeekCheckBox()
    {
        SetStyle(ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer, true);
        AutoSize = false;
        Height = LogicalToDeviceUnits(24);
        Font = Ui.Body();
        Cursor = Cursors.Hand;
        UseMnemonic = false;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var theme = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? theme.Window);

        var size = LogicalToDeviceUnits(16);
        var box = new Rectangle(0, (Height - size) / 2, size, size);
        var radius = LogicalToDeviceUnits(Ui.RadiusSmall);

        if (Checked)
        {
            Ui.Fill(g, box, radius, hover ? theme.AccentHover : theme.Accent);
            var check = new Rectangle(
                box.X + LogicalToDeviceUnits(3),
                box.Y + LogicalToDeviceUnits(4),
                box.Width - LogicalToDeviceUnits(6),
                box.Height - LogicalToDeviceUnits(7));
            Ui.Checkmark(g, check, Color.White, LogicalToDeviceUnits(2) / 1.6f);
        }
        else
        {
            Ui.Fill(g, box, radius, theme.Field);
            Ui.Stroke(g, box, radius, hover ? theme.Muted : theme.Border);
        }

        var textLeft = size + LogicalToDeviceUnits(9);
        var textColor = Enabled ? theme.Text : theme.Muted;
        TextRenderer.DrawText(g, Text, Font,
            new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft), Height),
            textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis);

        if (Focused && Ui.KeyboardCues)
        {
            var textWidth = TextRenderer.MeasureText(Text, Font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            var ringWidth = Math.Min(Width, size + LogicalToDeviceUnits(9) + textWidth
                + LogicalToDeviceUnits(4));
            Ui.FocusRing(g, new Rectangle(0, 0, Math.Max(ringWidth, size), Height - 1),
                theme.Accent, LogicalToDeviceUnits(Ui.RadiusSmall));
        }
    }
}

/// <summary>
/// Numeric field with drawn steppers, so it matches the rest of the fields on
/// both themes instead of falling back to the system up/down control.
/// </summary>
public sealed class PeekNumberBox : Control
{
    private readonly TextBox input = new();
    private int value;
    private int minimum;
    private int maximum = 100;
    private int hoverStep = -1;
    private bool pressedStep;

    public PeekNumberBox()
    {
        SetStyle(ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Height = LogicalToDeviceUnits(Ui.ControlHeight);
        Width = LogicalToDeviceUnits(120);
        Font = Ui.Body();
        Cursor = Cursors.IBeam;
        AccessibleRole = AccessibleRole.SpinButton;

        input.BorderStyle = BorderStyle.None;
        input.Font = Ui.Body();
        input.ShortcutsEnabled = true;
        input.GotFocus += (_, _) => Invalidate();
        input.LostFocus += (_, _) => Invalidate();
        input.Enter += (_, _) => input.SelectAll();
        input.Leave += (_, _) => Commit();
        input.KeyDown += OnInputKeyDown;
        input.MouseWheel += OnInputWheel;
        Controls.Add(input);
    }

    public event EventHandler? ValueChanged;

    public int Value
    {
        get => value;
        set => SetValue(value, true);
    }

    public int Minimum
    {
        get => minimum;
        set
        {
            minimum = value;
            if (maximum < minimum) maximum = minimum;
            SetValue(this.value, true);
        }
    }

    public int Maximum
    {
        get => maximum;
        set
        {
            maximum = Math.Max(value, minimum);
            SetValue(this.value, true);
        }
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var padding = LogicalToDeviceUnits(11);
        var height = input.PreferredHeight;
        input.SetBounds(
            padding,
            (Height - height) / 2,
            Math.Max(LogicalToDeviceUnits(10), Width - padding - SpinWidth - LogicalToDeviceUnits(3)),
            height);
    }

    private int SpinWidth => LogicalToDeviceUnits(24);

    protected override void OnPaint(PaintEventArgs e)
    {
        var theme = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? theme.Window);
        input.BackColor = theme.Field;
        input.ForeColor = theme.Text;

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var radius = LogicalToDeviceUnits(Ui.Radius);
        Ui.Fill(g, bounds, radius, theme.Field);
        Ui.Stroke(g, bounds, radius, input.Focused ? theme.Accent : theme.Border);

        var steps = new Rectangle(Width - SpinWidth - 1, 1,
            SpinWidth, Height - 2);
        var half = steps.Height / 2;
        var up = new Rectangle(steps.X, steps.Y, steps.Width, half);
        var down = new Rectangle(steps.X, steps.Y + half, steps.Width, steps.Height - half);

        using (var divider = new Pen(theme.Border))
        {
            g.DrawLine(divider, steps.X, steps.Y, steps.X, steps.Bottom);
            g.DrawLine(divider, up.X, up.Bottom, up.Right, up.Bottom);
        }

        if (hoverStep == 0)
        {
            Ui.Fill(g, Rectangle.Inflate(up, -1, -1), LogicalToDeviceUnits(3),
                pressedStep ? theme.ControlPressed : theme.ControlHover);
        }
        if (hoverStep == 1)
        {
            Ui.Fill(g, Rectangle.Inflate(down, -1, -1), LogicalToDeviceUnits(3),
                pressedStep ? theme.ControlPressed : theme.ControlHover);
        }

        var glyph = new Rectangle(0, 0, LogicalToDeviceUnits(9), LogicalToDeviceUnits(5));
        var upCenter = new Point(up.X + up.Width / 2, up.Y + up.Height / 2);
        Ui.Chevron(g, new RectangleF(
            upCenter.X - glyph.Width / 2f,
            upCenter.Y - glyph.Height / 2f,
            glyph.Width, glyph.Height), hoverStep == 0 ? theme.Text : theme.Muted, up: true, 1.6f);
        var downCenter = new Point(down.X + down.Width / 2, down.Y + down.Height / 2);
        Ui.Chevron(g, new RectangleF(
            downCenter.X - glyph.Width / 2f,
            downCenter.Y - glyph.Height / 2f,
            glyph.Width, glyph.Height), hoverStep == 1 ? theme.Text : theme.Muted, false, 1.6f);

        if (Focused && Ui.KeyboardCues)
        {
            Ui.FocusRing(g, bounds, theme.Accent, radius);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var step = StepAt(e.Location);
        if (step != hoverStep)
        {
            hoverStep = step;
            Cursor = step >= 0 ? Cursors.Hand : Cursors.IBeam;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hoverStep = -1;
        pressedStep = false;
        Cursor = Cursors.IBeam;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        var step = StepAt(e.Location);
        if (step >= 0)
        {
            pressedStep = true;
            Step(step == 0 ? 1 : -1);
            Invalidate();
            return;
        }

        input.Focus();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (pressedStep)
        {
            pressedStep = false;
            Invalidate();
        }

        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        Step(e.Delta > 0 ? 1 : -1);
        base.OnMouseWheel(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        input.Focus();
        Invalidate();
        base.OnGotFocus(e);
    }

    private int StepAt(Point point)
    {
        if (point.X < Width - SpinWidth - 1) return -1;
        var half = (Height - 2) / 2;
        return point.Y <= half ? 0 : 1;
    }

    private void Step(int delta)
    {
        Commit();
        SetValue(value + delta, true);
    }

    private void SetValue(int newValue, bool raise)
    {
        var clamped = Math.Clamp(newValue, minimum, maximum);
        var changed = clamped != value;
        value = clamped;
        input.Text = value.ToString();
        if (raise && changed)
        {
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Applies text typed into the field to <see cref="Value"/>.</summary>
    public void Commit()
    {
        if (int.TryParse(input.Text.Trim(), out var parsed))
        {
            SetValue(parsed, true);
        }

        input.Text = value.ToString();
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Up:
                Step(1);
                e.SuppressKeyPress = true;
                break;
            case Keys.Down:
                Step(-1);
                e.SuppressKeyPress = true;
                break;
            case Keys.Enter:
                Commit();
                e.SuppressKeyPress = true;
                break;
        }
    }

    private void OnInputWheel(object? sender, MouseEventArgs e)
    {
        Step(e.Delta > 0 ? 1 : -1);
    }
}

/// <summary>
/// Dropdown bound to a short option list, drawn like the numeric and text
/// fields. Replaces the system combo box so the closed control matches.
/// </summary>
public sealed class PeekSelect : Control
{
    private readonly List<string> items = new();
    private int selectedIndex = -1;
    private bool hover;

    public PeekSelect()
    {
        SetStyle(ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Height = LogicalToDeviceUnits(Ui.ControlHeight);
        Width = LogicalToDeviceUnits(160);
        Font = Ui.Body();
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.ComboBox;
        TabStop = true;
    }

    public event EventHandler? SelectedIndexChanged;

    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            var clamped = value < 0 ? -1 : Math.Min(value, items.Count - 1);
            if (clamped == selectedIndex) return;
            selectedIndex = clamped;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? SelectedItem => selectedIndex >= 0 && selectedIndex < items.Count
        ? items[selectedIndex]
        : null;

    public void SetItems(IEnumerable<string> values)
    {
        items.Clear();
        items.AddRange(values);
        selectedIndex = items.Count > 0 ? Math.Max(0, selectedIndex) : -1;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnClick(EventArgs e)
    {
        OpenMenu();
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Space:
            case Keys.Enter:
            case Keys.Down when e.Alt:
            case Keys.F4:
                OpenMenu();
                e.SuppressKeyPress = true;
                break;
            case Keys.Down:
                StepSelection(1);
                e.SuppressKeyPress = true;
                break;
            case Keys.Up:
                StepSelection(-1);
                e.SuppressKeyPress = true;
                break;
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        StepSelection(e.Delta > 0 ? -1 : 1);
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var theme = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? theme.Window);

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var radius = LogicalToDeviceUnits(Ui.Radius);
        Ui.Fill(g, bounds, radius, theme.Field);
        Ui.Stroke(g, bounds, radius, Focused ? theme.Accent : theme.Border);

        var arrow = LogicalToDeviceUnits(10);
        var arrowBox = new Rectangle(
            Width - arrow - LogicalToDeviceUnits(11),
            (Height - LogicalToDeviceUnits(6)) / 2,
            arrow,
            LogicalToDeviceUnits(6));
        Ui.Chevron(g, arrowBox, hover ? theme.Text : theme.Muted);

        TextRenderer.DrawText(g, SelectedItem ?? "", Font,
            new Rectangle(LogicalToDeviceUnits(11), 0,
                Width - arrow - LogicalToDeviceUnits(26), Height),
            theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis);

        if (Focused && Ui.KeyboardCues)
        {
            Ui.FocusRing(g, bounds, theme.Accent, radius);
        }
    }

    private void StepSelection(int delta)
    {
        if (items.Count == 0) return;
        var next = selectedIndex + delta;
        if (next < 0) next = items.Count - 1;
        if (next >= items.Count) next = 0;
        SelectedIndex = next;
    }

    private void OpenMenu()
    {
        var menu = Menus.Create(checkable: true);
        for (var i = 0; i < items.Count; i++)
        {
            var index = i;
            var item = Menus.Item(items[i], () => SelectedIndex = index);
            item.Checked = i == selectedIndex;
            menu.Items.Add(item);
        }

        menu.Closed += (_, _) =>
        {
            Focus();
            Invalidate();
        };
        menu.Show(this, new Point(0, Height + LogicalToDeviceUnits(2)));
    }
}

/// <summary>Small bordered chip that shows the current keyboard shortcut.</summary>
public sealed class KeyChip : Control
{
    private string value = "";

    public KeyChip()
    {
        SetStyle(ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Font = Ui.Body(9f, FontStyle.Regular);
        Height = LogicalToDeviceUnits(28);
        Width = LogicalToDeviceUnits(132);
    }

    public string Value
    {
        get => value;
        set
        {
            this.value = value ?? "";
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var theme = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? theme.Window);

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var radius = LogicalToDeviceUnits(Ui.RadiusSmall);
        Ui.Fill(g, bounds, radius, theme.Field);
        Ui.Stroke(g, bounds, radius, theme.Border);

        TextRenderer.DrawText(g, value, Font, bounds, theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Menu colours for the dark and light themes.</summary>
public sealed class PeekColorTable : ProfessionalColorTable
{
    private readonly Theme theme;

    public PeekColorTable(Theme theme)
    {
        this.theme = theme;
    }

    public override Color ToolStripDropDownBackground => theme.Chrome;
    public override Color MenuItemSelected => theme.ControlHover;
    public override Color MenuItemBorder => theme.ControlHover;
    public override Color MenuItemPressedGradientBegin => theme.ControlHover;
    public override Color MenuItemPressedGradientEnd => theme.ControlHover;
    public override Color ImageMarginGradientBegin => theme.Chrome;
    public override Color ImageMarginGradientMiddle => theme.Chrome;
    public override Color ImageMarginGradientEnd => theme.Chrome;
    public override Color SeparatorDark => theme.Border;
    public override Color SeparatorLight => theme.Border;
}

/// <summary>Draws the dropdowns with the same radii, spacing and check marks.</summary>
public sealed class PeekMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly Theme theme;
    private readonly bool checkable;

    public PeekMenuRenderer(Theme theme, bool checkable = false) : base(new PeekColorTable(theme))
    {
        this.theme = theme;
        this.checkable = checkable;
        RoundedEdges = false;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        e.Graphics.Clear(theme.Chrome);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var bounds = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        Ui.Stroke(e.Graphics, bounds, Scale(e.ToolStrip, Ui.RadiusMenu), theme.BorderStrong);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled || e.Item is ToolStripSeparator) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        // The item's own width can exceed the popup, so size the highlight to
        // the dropdown itself; otherwise its right corners are clipped off.
        var bounds = new Rectangle(Logical(e, 4), Logical(e, 2),
            (e.ToolStrip?.Width ?? e.Item.Width) - Logical(e, 8), e.Item.Height - Logical(e, 4));
        Ui.Fill(e.Graphics, bounds, Logical(e, Ui.Radius), theme.ControlHover);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var color = e.Item.Enabled ? theme.Text : theme.Muted;
        // The base renderer top-aligns the text inside the padded row, which
        // reads high on the taller items; centre the line box instead.
        var bounds = new Rectangle(
            e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
            | TextFormatFlags.NoPrefix);
    }

    protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
    {
        // Item icons are not used; the checked state is drawn by OnRenderItemCheck.
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        if (!checkable) return;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(
            e.ImageRectangle.X + Logical(e, 3),
            (e.Item.Height - Logical(e, 9)) / 2,
            Logical(e, 12),
            Logical(e, 9));
        Ui.Checkmark(e.Graphics, box, theme.Accent, Logical(e, 2) / 1.6f);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(theme.Border);
        var y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, Logical(e, 10), y, e.Item.Width - Logical(e, 10), y);
    }

    private static int Logical(ToolStripItemRenderEventArgs e, int value)
        => Scale(e.ToolStrip, value);

    private static int Logical(ToolStripSeparatorRenderEventArgs e, int value)
        => Scale(e.ToolStrip, value);

    private static int Logical(ToolStripItemImageRenderEventArgs e, int value)
        => Scale(e.ToolStrip, value);

    private static int Scale(ToolStrip? strip, int value)
        => (int)Math.Round(value * (strip?.DeviceDpi ?? 96) / 96.0);
}

/// <summary>Creates consistently styled dropdowns.</summary>
public static class Menus
{
    public static ContextMenuStrip Create(bool checkable = false)
    {
        var theme = Theme.Current;
        var menu = new ContextMenuStrip
        {
            BackColor = theme.Chrome,
            ForeColor = theme.Text,
            Font = Ui.Body(),
            ShowImageMargin = checkable,
            ShowCheckMargin = false,
            Padding = new Padding(4),
            Renderer = new PeekMenuRenderer(theme, checkable),
            DropShadowEnabled = true,
        };

        menu.Opened += (_, _) => Round(menu);
        menu.SizeChanged += (_, _) =>
        {
            if (menu.Visible) Round(menu);
        };
        menu.Closed += (_, _) =>
        {
            menu.Region?.Dispose();
            menu.Region = null;
        };

        return menu;
    }

    private static void Round(ToolStripDropDown menu)
    {
        var previous = menu.Region;
        var radius = (int)Math.Round(Ui.RadiusMenu * (menu.DeviceDpi / 96.0));
        using (var path = Ui.RoundedRect(menu.ClientRectangle, radius))
        {
            menu.Region = new Region(path);
        }
        previous?.Dispose();
    }

    public static ToolStripMenuItem Item(string text, Action? action = null)
    {
        var item = new ToolStripMenuItem(text)
        {
            ForeColor = Theme.Current.Text,
            Font = Ui.Body(),
            Padding = new Padding(12, 7, 14, 7),
            Margin = Padding.Empty,
        };

        if (action != null)
        {
            item.Click += (_, _) => action();
        }

        return item;
    }

    public static ToolStripSeparator Separator() => new()
    {
        Margin = new Padding(6, 4, 6, 4),
    };
}
