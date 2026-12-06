using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CursorCrosshair;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly UserSettings _settings;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _trayIconImage;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly ToolStripMenuItem _drawingItem;
    private readonly ContextMenuStrip _menu;
    private readonly InkStrokes _ink = new();
    private readonly List<CrosshairOverlayForm> _overlays = [];
    private readonly GlobalHotkeys _hotkeys;
    private readonly DrawingToolbar _toolbar;
    private readonly GlobalInputHooks _inputHooks;
    private readonly System.Windows.Forms.Timer _cursorTimer;
    private bool _isDrawingEnabled;
    private bool _isToolbarOpen;
    private bool _eraserSelected;
    private bool _dialogOpen;
    private bool _isExiting;

    public TrayApplicationContext()
    {
        _settings = UserSettings.Load();
        _hotkeys = new GlobalHotkeys();
        _hotkeys.DrawingPressed += ToggleDrawing;
        _hotkeys.CapturePressed += QueueCapture;

        _toolbar = new DrawingToolbar(_hotkeys.DrawingRegistered, _hotkeys.CaptureRegistered);
        _toolbar.ToggleRequested += ToggleDrawing;
        _toolbar.ChangeToolRequested += ToggleDrawingTool;
        _toolbar.UndoRequested += UndoStroke;
        _toolbar.CaptureRequested += QueueCapture;
        _toolbar.ClearRequested += ConfirmClearStrokes;
        _toolbar.CloseRequested += CloseDrawingToolbar;

        _inputHooks = new GlobalInputHooks
        {
            ShouldPassLeftPress = point => _toolbar.Visible && _toolbar.Bounds.Contains(point)
        };
        _inputHooks.StrokeStarted += point => _ink.Start(point, _eraserSelected);
        _inputHooks.StrokeContinued += _ink.Extend;
        _inputHooks.StrokeEnded += _ink.End;
        _inputHooks.EscapePressed += () => _hotkeys.BeginInvoke(() =>
        {
            if (_isDrawingEnabled)
            {
                ConfirmClearStrokes();
            }
        });

        _toggleItem = new ToolStripMenuItem("顯示十字線", null, (_, _) => SetEnabled(!_settings.IsEnabled));
        _drawingItem = new ToolStripMenuItem("開始／恢復塗鴉", null, (_, _) => ToggleDrawing())
        {
            ShortcutKeyDisplayString = _hotkeys.DrawingRegistered ? "Ctrl+Shift+P" : "快捷鍵無法使用"
        };
        var colorItem = new ToolStripMenuItem("設定十字線顏色…", null, (_, _) => ChooseColor());
        var captureItem = new ToolStripMenuItem("擷取畫面…", null, (_, _) => QueueCapture())
        {
            ShortcutKeyDisplayString = _hotkeys.CaptureRegistered ? "Ctrl+Shift+S" : "快捷鍵無法使用"
        };
        var exitItem = new ToolStripMenuItem("結束", null, (_, _) => ExitApplication());
        _menu = new ContextMenuStrip();
        _menu.Items.AddRange([_toggleItem, _drawingItem, colorItem, captureItem, new ToolStripSeparator(), exitItem]);
        _menu.VisibleChanged += (_, _) => UpdateInputCapture();

        _trayIconImage = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
            ?? (Icon)SystemIcons.Application.Clone();
        _trayIcon = new NotifyIcon
        {
            Icon = _trayIconImage,
            Text = "滑鼠十字線",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => SetEnabled(!_settings.IsEnabled);

        _cursorTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _cursorTimer.Tick += (_, _) => UpdateOverlay();
        _cursorTimer.Start();

        SetEnabled(_settings.IsEnabled, save: false);
    }

    private void ChooseColor()
    {
        if (_dialogOpen || _isExiting)
        {
            return;
        }

        SetDialogOpen(true);
        try
        {
            using var dialog = new ColorDialog
            {
                Color = _settings.CrosshairColor,
                FullOpen = true,
                AnyColor = true,
                AllowFullOpen = true
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                _settings.CrosshairColor = dialog.Color;
                _settings.Save();
            }
        }
        finally
        {
            SetDialogOpen(false);
        }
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

    private void ToggleDrawing()
    {
        if (_isExiting || _dialogOpen)
        {
            return;
        }

        var enabled = !_isDrawingEnabled;
        if (enabled && !_inputHooks.Start(out var error))
        {
            SetDialogOpen(true);
            try
            {
                MessageBox.Show($"無法啟用塗鴉模式：{error}", "滑鼠十字線",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetDialogOpen(false);
            }

            return;
        }

        var revealToolbar = !_isToolbarOpen;
        _isToolbarOpen = true;
        SetDrawingState(enabled);
        if (revealToolbar)
        {
            _toolbar.ShowAtUpperRight(Screen.FromPoint(Cursor.Position).WorkingArea);
        }
    }

    private void CloseDrawingToolbar()
    {
        _isToolbarOpen = false;
        _ink.Clear();
        SetDrawingState(false);
        _toolbar.Hide();
    }

    private void SetDrawingState(bool enabled)
    {
        _isDrawingEnabled = enabled;
        _drawingItem.Checked = enabled;
        _drawingItem.Text = enabled
            ? "暫停塗鴉"
            : "開始／恢復塗鴉";

        _toolbar.SetDrawingState(enabled);
        UpdateInputCapture();
        UpdateOverlay();
    }

    private void ToggleDrawingTool()
    {
        _eraserSelected = !_eraserSelected;
        _toolbar.SetTool(_eraserSelected);
    }

    private void UndoStroke()
    {
        _ink.Undo();
        UpdateOverlay();
    }

    private void ConfirmClearStrokes()
    {
        if (_isExiting || !_isToolbarOpen || _dialogOpen || _menu.Visible)
        {
            return;
        }

        SetDialogOpen(true);

        try
        {
            var result = MessageBox.Show(
                "是否清除畫面上的所有塗鴉？",
                "清除塗鴉",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);

            if (result == DialogResult.Yes)
            {
                _ink.Clear();
            }
        }
        finally
        {
            SetDialogOpen(false);
        }
    }

    private void QueueCapture()
    {
        if (!_dialogOpen && !_isExiting)
        {
            _hotkeys.BeginInvoke(CaptureScreenshot);
        }
    }

    private void CaptureScreenshot()
    {
        if (_isExiting || _dialogOpen)
        {
            return;
        }

        SetDialogOpen(true);

        try
        {
            _menu.Close();
            DwmFlush();
            using var screenshot = CaptureDesktopWithInk();
            using var dialog = new SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = "png",
                FileName = $"MouseCursorTool_{DateTime.Now:yyyyMMdd_HHmmss}.png",
                Filter = "PNG 圖片 (*.png)|*.png",
                FilterIndex = 1,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                OverwritePrompt = true,
                Title = "擷取畫面"
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                screenshot.Save(dialog.FileName, ImageFormat.Png);
            }
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"擷取畫面失敗：{exception.Message}",
                "滑鼠十字線",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            SetDialogOpen(false);
        }
    }

    private Bitmap CaptureDesktopWithInk()
    {
        var screens = Screen.AllScreens;
        if (screens.Length == 0)
        {
            throw new InvalidOperationException("找不到可擷取的螢幕範圍。");
        }

        var virtualBounds = screens.Select(screen => screen.Bounds).Aggregate(Rectangle.Union);
        if (virtualBounds.Width <= 0 || virtualBounds.Height <= 0)
        {
            throw new InvalidOperationException("找不到可擷取的螢幕範圍。");
        }

        var bitmap = new Bitmap(virtualBounds.Width, virtualBounds.Height, PixelFormat.Format32bppRgb);
        try
        {
            using var graphics = Graphics.FromImage(bitmap);
            graphics.Clear(Color.Black);

            foreach (var screen in screens)
            {
                var destination = new Point(
                    screen.Bounds.Left - virtualBounds.Left,
                    screen.Bounds.Top - virtualBounds.Top);
                graphics.CopyFromScreen(
                    screen.Bounds.Location,
                    destination,
                    screen.Bounds.Size,
                    CopyPixelOperation.SourceCopy);
            }

            _ink.DrawOnScreenshot(graphics, virtualBounds, _settings.CrosshairColor);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private void SetDialogOpen(bool open)
    {
        _dialogOpen = open;
        UpdateInputCapture();
        if (_isExiting)
        {
            return;
        }

        if (open)
        {
            _toolbar.Hide();
        }

        UpdateOverlay();
        if (!open && _isToolbarOpen)
        {
            _toolbar.Show();
        }
    }

    private void UpdateInputCapture()
    {
        var enabled = !_isExiting && _isDrawingEnabled && !_dialogOpen && !_menu.Visible;
        _inputHooks.MouseCaptureEnabled = enabled;
        _inputHooks.EscapeEnabled = enabled;
        if (!enabled)
        {
            _ink.Finish();
        }
    }

    private void UpdateOverlay()
    {
        if (!_isExiting)
        {
            _toolbar.SetUndoAvailable(_ink.CanUndo);
        }

        if (_isExiting || _dialogOpen || (!_settings.IsEnabled && !_ink.HasStrokes))
        {
            foreach (var overlay in _overlays)
            {
                overlay.Hide();
            }

            return;
        }

        RefreshScreens();
        var inkBounds = _ink.TakePaintBounds();
        Point? cursor = _settings.IsEnabled ? Cursor.Position : null;
        var showedOverlay = false;
        foreach (var overlay in _overlays)
        {
            overlay.SetCrosshairColor(_settings.CrosshairColor);
            overlay.SetCursorPosition(cursor);
            overlay.InvalidateInk(inkBounds);
            if (!overlay.Visible)
            {
                overlay.Show();
                overlay.Invalidate();
                showedOverlay = true;
            }
        }

        if (showedOverlay)
        {
            _toolbar.RaiseWithoutActivation();
        }
    }

    private void RefreshScreens()
    {
        var screens = Screen.AllScreens;
        if (_overlays.Select(overlay => overlay.ScreenBounds).SequenceEqual(screens.Select(screen => screen.Bounds)))
        {
            return;
        }

        foreach (var overlay in _overlays)
        {
            overlay.Dispose();
        }

        _overlays.Clear();
        foreach (var screen in screens)
        {
            _overlays.Add(new CrosshairOverlayForm(screen.Bounds, _ink, _settings.CrosshairColor));
        }
    }

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _inputHooks.Dispose();
        _cursorTimer.Stop();
        _cursorTimer.Dispose();
        foreach (var overlay in _overlays)
        {
            overlay.Dispose();
        }

        _ink.Dispose();
        _toolbar.Dispose();
        _hotkeys.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _menu.Dispose();
        _trayIconImage.Dispose();
        ExitThread();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();
}
