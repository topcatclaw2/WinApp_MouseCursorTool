using System.Drawing.Drawing2D;

namespace CursorCrosshair;

internal sealed class InkStrokes : IDisposable
{
    private const int PenWidth = 4;
    private const int PaintMargin = PenWidth + 1;
    private readonly List<Stroke> _strokes = [];
    private Rectangle _pendingPaint;

    public bool HasStrokes => _strokes.Count != 0;

    public void Start(Point point)
    {
        var bounds = SegmentBounds(point, point);
        _strokes.Add(new Stroke(point, bounds));
        MarkForPaint(bounds);
    }

    public void Extend(Point point)
    {
        if (_strokes.Count == 0 || _strokes[^1].LastPoint == point)
        {
            return;
        }

        var stroke = _strokes[^1];
        var bounds = SegmentBounds(stroke.LastPoint, point);
        stroke.Path.AddLine(stroke.LastPoint, point);
        stroke.LastPoint = point;
        stroke.Bounds = Rectangle.Union(stroke.Bounds, bounds);
        MarkForPaint(bounds);
    }

    public Rectangle TakePaintBounds()
    {
        var bounds = _pendingPaint;
        _pendingPaint = Rectangle.Empty;
        return bounds;
    }

    public void Draw(Graphics graphics, Point origin, Rectangle screenClip, Color color, bool antialias)
    {
        if (!HasStrokes)
        {
            return;
        }

        var state = graphics.Save();
        try
        {
            graphics.TranslateTransform(-origin.X, -origin.Y);
            graphics.SmoothingMode = antialias ? SmoothingMode.AntiAlias : SmoothingMode.None;
            using var pen = new Pen(color, PenWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(color);

            foreach (var stroke in _strokes)
            {
                if (!screenClip.IntersectsWith(stroke.Bounds))
                {
                    continue;
                }

                if (stroke.Path.PointCount == 0)
                {
                    graphics.FillEllipse(brush, stroke.LastPoint.X - PenWidth / 2,
                        stroke.LastPoint.Y - PenWidth / 2, PenWidth, PenWidth);
                    continue;
                }

                graphics.DrawPath(pen, stroke.Path);
            }
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    public void Clear()
    {
        foreach (var stroke in _strokes)
        {
            MarkForPaint(stroke.Bounds);
            stroke.Path.Dispose();
        }

        _strokes.Clear();
    }

    public void Dispose() => Clear();

    private void MarkForPaint(Rectangle bounds) =>
        _pendingPaint = _pendingPaint.IsEmpty ? bounds : Rectangle.Union(_pendingPaint, bounds);

    private static Rectangle SegmentBounds(Point first, Point second) => Rectangle.FromLTRB(
        Math.Min(first.X, second.X) - PaintMargin, Math.Min(first.Y, second.Y) - PaintMargin,
        Math.Max(first.X, second.X) + PaintMargin, Math.Max(first.Y, second.Y) + PaintMargin);

    private sealed class Stroke(Point point, Rectangle bounds)
    {
        public Point LastPoint { get; set; } = point;
        public Rectangle Bounds { get; set; } = bounds;
        public GraphicsPath Path { get; } = new();
    }
}
