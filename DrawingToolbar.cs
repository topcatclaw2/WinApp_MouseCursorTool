using System.Runtime.InteropServices;

namespace CursorCrosshair;

internal sealed class DrawingToolbar : Form
{
    private readonly Label _status;
    private readonly Button _drawingButton;
    private readonly Button _toolButton;
    private readonly Button _undoButton;
    private readonly ToolTip _toolTip = new();
    private Point? _dragOffset;

    public DrawingToolbar(bool drawingHotkey, bool captureHotkey)
    {
        Text = "塗鴉控制";
        AccessibleName = Text;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Padding = new Padding(1);
        BackColor = SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(81, 101, 129);

        var panel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(8, 7, 3, 7),
            BackColor = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(20, 32, 52)
        };

        _status = new Label
        {
            TextAlign = ContentAlignment.MiddleLeft,
            Size = new Size(92, 32),
            Margin = new Padding(3, 0, 5, 0),
            Cursor = Cursors.SizeAll
        };
        _status.MouseDown += BeginDrag;
        _status.MouseMove += MoveToolbar;
        _status.MouseUp += (_, _) => _status.Capture = false;
        _status.MouseCaptureChanged += (_, _) =>
        {
            if (!_status.Capture)
            {
                _dragOffset = null;
            }
        };

        _drawingButton = CreateButton("開始塗鴉", 84, () => ToggleRequested?.Invoke());
        _toolButton = CreateButton("筆", 76, () => ChangeToolRequested?.Invoke());
        _undoButton = CreateButton("復原", 55, () => UndoRequested?.Invoke());
        var capture = CreateButton("截圖", 55, () => CaptureRequested?.Invoke());
        var clear = CreateButton("清除", 55, () => ClearRequested?.Invoke());
        var close = CreateButton("×", 34, () => CloseRequested?.Invoke());
        close.AccessibleName = "結束並清除塗鴉";

        _toolTip.SetToolTip(_status, "拖曳以移動工具列");
        _toolTip.SetToolTip(_drawingButton, drawingHotkey ? "開始或暫停塗鴉（Ctrl+Shift+P）" : "開始或暫停塗鴉");
        _toolTip.SetToolTip(_undoButton, "復原上一筆畫線或擦除");
        _toolTip.SetToolTip(capture, captureHotkey ? "擷取畫面與塗鴉（Ctrl+Shift+S）" : "擷取畫面與塗鴉");
        _toolTip.SetToolTip(clear, "清除所有塗鴉");
        _toolTip.SetToolTip(close, "收起工具列並清除所有塗鴉");

        panel.Controls.AddRange([_status, _drawingButton, _toolButton, _undoButton, capture, clear, close]);
        Controls.Add(panel);
        SetDrawingState(false);
        SetTool(erase: false);
        SetUndoAvailable(false);
    }

    public event Action? ToggleRequested;
    public event Action? ChangeToolRequested;
    public event Action? UndoRequested;
    public event Action? CaptureRequested;
    public event Action? ClearRequested;
    public event Action? CloseRequested;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WsExToolWindow = 0x00000080;
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExToolWindow;
            return parameters;
        }
    }

    public void SetDrawingState(bool drawing)
    {
        _status.AccessibleName = drawing ? "塗鴉中" : "已暫停";
        _status.Text = drawing ? "≡  ● 塗鴉中" : "≡  ● 已暫停";
        _status.ForeColor = SystemInformation.HighContrast
            ? SystemColors.WindowText
            : drawing ? Color.FromArgb(190, 236, 134) : Color.FromArgb(250, 211, 145);
        _drawingButton.Text = drawing ? "暫停" : "開始塗鴉";
    }

    public void SetTool(bool erase)
    {
        _toolButton.Text = erase ? "橡皮擦" : "筆";
        var description = erase ? "目前為橡皮擦，點擊切換為筆" : "目前為筆，點擊切換為橡皮擦";
        _toolButton.AccessibleName = description;
        _toolTip.SetToolTip(_toolButton, description);
        if (!SystemInformation.HighContrast)
        {
            _toolButton.BackColor = erase ? Color.FromArgb(85, 63, 34) : Color.FromArgb(37, 55, 79);
        }
    }

    public void SetUndoAvailable(bool available)
    {
        if (_undoButton.Enabled != available)
        {
            _undoButton.Enabled = available;
        }
    }

    public void ShowAtUpperRight(Rectangle workArea)
    {
        MoveToUpperRight(workArea);
        Show();
        MoveToUpperRight(workArea);
    }

    public void RaiseWithoutActivation()
    {
        if (Visible)
        {
            const uint NoSize = 0x0001;
            const uint NoMove = 0x0002;
            const uint NoActivate = 0x0010;
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, NoSize | NoMove | NoActivate);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            CloseRequested?.Invoke();
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (_toolTip is not null && !Disposing && !IsDisposed)
        {
            _toolTip.Active = Visible;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private static Button CreateButton(string text, int width, Action action)
    {
        var button = new Button
        {
            Text = text,
            Size = new Size(width, 32),
            Margin = new Padding(0, 0, 5, 0),
            UseVisualStyleBackColor = true
        };

        if (!SystemInformation.HighContrast)
        {
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(81, 101, 129);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 76, 107);
            button.BackColor = Color.FromArgb(37, 55, 79);
            button.ForeColor = Color.WhiteSmoke;
        }

        button.Click += (_, _) => action();
        return button;
    }

    private void MoveToUpperRight(Rectangle workArea)
    {
        var margin = LogicalToDeviceUnits(16);
        MoveInside(new Point(workArea.Right - Width - margin, workArea.Top + margin), workArea);
    }

    private void BeginDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            var cursor = Cursor.Position;
            _dragOffset = new Point(cursor.X - Left, cursor.Y - Top);
            _status.Capture = true;
        }
    }

    private void MoveToolbar(object? sender, MouseEventArgs e)
    {
        if (_dragOffset is Point offset)
        {
            var cursor = Cursor.Position;
            var workArea = Screen.FromPoint(cursor).WorkingArea;
            MoveInside(new Point(cursor.X - offset.X, cursor.Y - offset.Y), workArea);
        }
    }

    private void MoveInside(Point location, Rectangle workArea)
    {
        Location = new Point(
            Math.Clamp(location.X, workArea.Left, Math.Max(workArea.Left, workArea.Right - Width)),
            Math.Clamp(location.Y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - Height)));
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y,
        int width, int height, uint flags);
}
