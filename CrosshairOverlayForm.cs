using System.Drawing.Drawing2D;

namespace CursorCrosshair;

internal sealed class CrosshairOverlayForm : Form
{
    private static readonly Color TransparentColor = Color.Magenta;
    private Point _cursorPosition;
    private Color _crosshairColor;

    public CrosshairOverlayForm(Color crosshairColor)
    {
        _crosshairColor = crosshairColor;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = TransparentColor;
        TransparencyKey = TransparentColor;
        TopMost = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        var screen = Screen.PrimaryScreen ?? Screen.AllScreens[0];
        Bounds = screen.Bounds;
    }

    public void SetCrosshair(Color color)
    {
        _crosshairColor = color;
        Invalidate();
    }

    public void SetCursorPosition(Point position)
    {
        if (_cursorPosition == position)
        {
            return;
        }

        _cursorPosition = position;
        Invalidate();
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

        e.Graphics.SmoothingMode = SmoothingMode.None;
        using var pen = new Pen(_crosshairColor, 2f);
        e.Graphics.DrawLine(pen, _cursorPosition.X, 0, _cursorPosition.X, ClientSize.Height);
        e.Graphics.DrawLine(pen, 0, _cursorPosition.Y, ClientSize.Width, _cursorPosition.Y);
    }
}
