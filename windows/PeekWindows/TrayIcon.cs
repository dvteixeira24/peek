namespace Peek;

/// <summary>
/// The notification area icon that keeps Peek alive after its window is
/// closed and brings it back, by menu, double click or global shortcut.
/// </summary>
internal static class TrayIcon
{
    private static NotifyIcon? icon;
    private static MainForm? window;
    private static bool explained;

    public static bool Quitting { get; private set; }

    /// <summary>Tracks the window that "Show Peek" should bring back.</summary>
    public static void Attach(MainForm form)
    {
        window = form;
        if (icon != null)
        {
            return;
        }

        var menu = Menus.Create();
        menu.Items.Add(Menus.Item("Show Peek", ShowWindow));
        menu.Items.Add(Menus.Separator());
        menu.Items.Add(Menus.Item("Quit Peek", Quit));

        Icon? appIcon;
        try
        {
            appIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath);
        }
        catch (Exception)
        {
            appIcon = null;
        }

        icon = new NotifyIcon
        {
            Icon = appIcon ?? SystemIcons.Application,
            Text = "Peek",
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.DoubleClick += (_, _) => ShowWindow();
    }

    public static void ShowWindow()
    {
        if (window is not { IsDisposed: false })
        {
            window = new MainForm();
        }

        window.WindowState = FormWindowState.Normal;
        window.Show();
        window.BringToFront();
        window.Activate();
    }

    /// <summary>Explains the first time the window disappears into the tray.</summary>
    public static void NotifyHidden()
    {
        if (explained || icon == null)
        {
            return;
        }

        explained = true;
        icon.ShowBalloonTip(4000, "Peek is still running",
            "Peek stays in the notification area. Show it again from the tray icon or its shortcut.",
            ToolTipIcon.Info);
    }

    public static void Quit()
    {
        Quitting = true;
        if (icon != null)
        {
            icon.Visible = false;
            icon.Dispose();
            icon = null;
        }

        Application.Exit();
    }
}
