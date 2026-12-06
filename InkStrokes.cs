using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CursorCrosshair;

internal sealed class InkStrokes : IDisposable
{
    private const int PenWidth = 4;
    private const int EraserWidth = 24;
    private readonly List<Stroke> _strokes = [];
    private Stroke? _activeStroke;
    private int _penCount;
    private Rectangle _pendingPaint;

    public bool HasStrokes => _penCount != 0;
    public bool CanUndo => _strokes.Count != 0;

    public void Start(Point point, bool erase)
    {
        Finish();
        if (erase && !HasStrokes)
        {
            return;
        }

        var bounds = SegmentBounds(point, point, erase);
        _activeStroke = new Stroke(point, bounds, erase);
        _strokes.Add(_activeStroke);
        if (!erase)
        {
            _penCount++;
        }

        MarkForPaint(bounds);
    }

    public void Extend(Point point)
    {
        if (_activeStroke is not { } stroke || stroke.LastPoint == point)
        {
            return;
        }

        var bounds = SegmentBounds(stroke.LastPoint, point, stroke.IsEraser);
        stroke.Path.AddLine(stroke.LastPoint, point);
        stroke.LastPoint = point;
        stroke.Bounds = Rectangle.Union(stroke.Bounds, bounds);
        MarkForPaint(bounds);
    }

    public void End(Point point)
    {
        Extend(point);
        Finish();
    }

    public void Finish() => _activeStroke = null;

    public void Undo()
    {
        Finish();
        if (!CanUndo)
        {
            return;
        }

        var stroke = _strokes[^1];
        _strokes.RemoveAt(_strokes.Count - 1);
        if (!stroke.IsEraser)
        {
            _penCount--;
        }

        MarkForPaint(stroke.Bounds);
        stroke.Path.Dispose();
    }

    public Rectangle TakePaintBounds()
    {
        var bounds = _pendingPaint;
        _pendingPaint = Rectangle.Empty;
        return bounds;
    }

    public void DrawOverlay(Graphics graphics, Point origin, Rectangle screenClip, Color color, Color background) =>
        Draw(graphics, origin, screenClip, color, background, antialias: false);

    public void DrawOnScreenshot(Graphics graphics, Rectangle desktopBounds, Color color)
    {
        if (!HasStrokes)
        {
            return;
        }

        var inkBounds = _strokes.Where(stroke => !stroke.IsEraser)
            .Select(stroke => stroke.Bounds).Aggregate(Rectangle.Union);
        var area = Rectangle.Intersect(desktopBounds, inkBounds);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        // Erase into a separate alpha layer so the desktop pixels are preserved.
        using var layer = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
        using (var layerGraphics = Graphics.FromImage(layer))
        {
            layerGraphics.Clear(Color.Transparent);
            Draw(layerGraphics, area.Location, area, color, Color.Transparent, antialias: true);
        }

        graphics.DrawImageUnscaled(layer, area.X - desktopBounds.X, area.Y - desktopBounds.Y);
    }

    private void Draw(Graphics graphics, Point origin, Rectangle screenClip, Color color, Color eraseColor, bool antialias)
    {
        if (!HasStrokes)
        {
            return;
        }

        var state = graphics.Save();
        try
        {
            graphics.TranslateTransform(-origin.X, -origin.Y);
            using var pen = CreatePen(color, PenWidth);
            using var eraserPen = CreatePen(eraseColor, EraserWidth);
            using var brush = new SolidBrush(color);
            using var eraserBrush = new SolidBrush(eraseColor);

            foreach (var stroke in _strokes)
            {
                if (!screenClip.IntersectsWith(stroke.Bounds))
                {
                    continue;
                }

                graphics.CompositingMode = stroke.IsEraser ? CompositingMode.SourceCopy : CompositingMode.SourceOver;
                graphics.SmoothingMode = antialias && !stroke.IsEraser ? SmoothingMode.AntiAlias : SmoothingMode.None;
                var width = stroke.IsEraser ? EraserWidth : PenWidth;
                if (stroke.Path.PointCount == 0)
                {
                    graphics.FillEllipse(stroke.IsEraser ? eraserBrush : brush,
                        stroke.LastPoint.X - width / 2, stroke.LastPoint.Y - width / 2, width, width);
                    continue;
                }

                graphics.DrawPath(stroke.IsEraser ? eraserPen : pen, stroke.Path);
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
        _penCount = 0;
        Finish();
    }

    public void Dispose() => Clear();

    private void MarkForPaint(Rectangle bounds) =>
        _pendingPaint = _pendingPaint.IsEmpty ? bounds : Rectangle.Union(_pendingPaint, bounds);

    private static Rectangle SegmentBounds(Point first, Point second, bool erase)
    {
        var margin = (erase ? EraserWidth : PenWidth) / 2 + 2;
        return Rectangle.FromLTRB(
            Math.Min(first.X, second.X) - margin, Math.Min(first.Y, second.Y) - margin,
            Math.Max(first.X, second.X) + margin + 1, Math.Max(first.Y, second.Y) + margin + 1);
    }

    private static Pen CreatePen(Color color, int width) => new(color, width)
    {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
        LineJoin = LineJoin.Round
    };

    private sealed class Stroke(Point point, Rectangle bounds, bool erase)
    {
        public Point LastPoint { get; set; } = point;
        public Rectangle Bounds { get; set; } = bounds;
        public GraphicsPath Path { get; } = new();
        public bool IsEraser { get; } = erase;
    }
}
