namespace CursorCrosshair;

internal sealed class CrosshairOverlayForm : Form
{
    private readonly InkStrokes _ink;
    private Point? _cursorPosition;
    private Color _color;

    public CrosshairOverlayForm(Rectangle screenBounds, InkStrokes ink, Color color)
    {
        ScreenBounds = screenBounds;
        _ink = ink;

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        Bounds = screenBounds;
        SetCrosshairColor(color);
    }

    public Rectangle ScreenBounds { get; }

    public void SetCrosshairColor(Color color)
    {
        if (_color == color)
        {
            return;
        }

        _color = color;
        var key = color.ToArgb() == Color.Magenta.ToArgb() ? Color.Cyan : Color.Magenta;
        BackColor = key;
        TransparencyKey = key;
        Invalidate();
    }

    public void SetCursorPosition(Point? position)
    {
        Point? local = position is Point point && ScreenBounds.Contains(point)
            ? new Point(point.X - ScreenBounds.Left, point.Y - ScreenBounds.Top)
            : null;

        if (_cursorPosition == local)
        {
            return;
        }

        InvalidateCrosshair(_cursorPosition);
        _cursorPosition = local;
        InvalidateCrosshair(local);
    }

    public void InvalidateInk(Rectangle screenArea)
    {
        var area = Rectangle.Intersect(screenArea, ScreenBounds);
        if (area.Width > 0 && area.Height > 0)
        {
            area.Offset(-ScreenBounds.Left, -ScreenBounds.Top);
            Invalidate(area);
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int WsExTransparent = 0x00000020;
            const int WsExToolWindow = 0x00000080;
            const int WsExNoActivate = 0x08000000;

            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExTransparent | WsExToolWindow | WsExNoActivate;
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var screenClip = e.ClipRectangle;
        screenClip.Offset(ScreenBounds.Location);
        _ink.DrawOverlay(e.Graphics, ScreenBounds.Location, screenClip, _color, TransparencyKey);

        if (_cursorPosition is Point cursor)
        {
            using var brush = new SolidBrush(_color);
            e.Graphics.FillRectangle(brush, cursor.X, 0, 2, ClientSize.Height);
            e.Graphics.FillRectangle(brush, 0, cursor.Y, ClientSize.Width, 2);
        }
    }

    private void InvalidateCrosshair(Point? position)
    {
        if (position is Point cursor)
        {
            Invalidate(new Rectangle(cursor.X, 0, 2, ClientSize.Height));
            Invalidate(new Rectangle(0, cursor.Y, ClientSize.Width, 2));
        }
    }
}
