namespace CursorCrosshair;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly UserSettings _settings;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _trayIconImage;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly CrosshairOverlayForm _overlay;
    private readonly System.Windows.Forms.Timer _cursorTimer;
    private bool _isExiting;

    public TrayApplicationContext()
    {
        _settings = UserSettings.Load();
        _overlay = new CrosshairOverlayForm(_settings.CrosshairColor);

        _toggleItem = new ToolStripMenuItem("顯示十字線", null, (_, _) => SetEnabled(!_settings.IsEnabled));
        var colorItem = new ToolStripMenuItem("設定十字線顏色…", null, (_, _) => ChooseColor());
        var exitItem = new ToolStripMenuItem("結束", null, (_, _) => ExitApplication());
        var menu = new ContextMenuStrip();
        menu.Items.AddRange([_toggleItem, colorItem, new ToolStripSeparator(), exitItem]);

        _trayIconImage = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
            ?? (Icon)SystemIcons.Application.Clone();
        _trayIcon = new NotifyIcon
        {
            Icon = _trayIconImage,
            Text = "滑鼠十字線",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => SetEnabled(!_settings.IsEnabled);

        _cursorTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _cursorTimer.Tick += (_, _) => UpdateOverlay();
        _cursorTimer.Start();

        SetEnabled(_settings.IsEnabled, save: false);
        UpdateOverlay();
    }

    private void ChooseColor()
    {
        using var dialog = new ColorDialog
        {
            Color = _settings.CrosshairColor,
            FullOpen = true,
            AnyColor = true,
            AllowFullOpen = true
        };

        if (dialog.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        _settings.CrosshairColor = dialog.Color;
        _settings.Save();
        _overlay.SetCrosshair(_settings.CrosshairColor);
        UpdateOverlay();
    }

    private void SetEnabled(bool enabled, bool save = true)
    {
        _settings.IsEnabled = enabled;
        _toggleItem.Checked = enabled;

        if (save)
        {
            _settings.Save();
        }

        UpdateOverlay();
    }

    private void UpdateOverlay()
    {
        if (_isExiting || !_settings.IsEnabled)
        {
            _overlay.Hide();
            return;
        }

        var cursor = Cursor.Position;
        var screen = Screen.FromPoint(cursor);
        if (_overlay.Bounds != screen.Bounds)
        {
            _overlay.Bounds = screen.Bounds;
        }

        _overlay.SetCursorPosition(new Point(cursor.X - screen.Bounds.X, cursor.Y - screen.Bounds.Y));
        if (!_overlay.Visible)
        {
            _overlay.Show();
        }
    }

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _cursorTimer.Stop();
        _cursorTimer.Dispose();
        _overlay.Close();
        _overlay.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _trayIconImage.Dispose();
        ExitThread();
    }
}
