using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Engine.UI;

public sealed class StickPad : Control
{
    private static readonly IBrush BackBrush = new SolidColorBrush(Color.Parse("#1A1B1E"));
    private static readonly IBrush DeadBrush = new SolidColorBrush(Color.Parse("#33FFFFFF"));
    private static readonly IPen RingPen = new Pen(Brushes.DimGray, 2);
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#3A3C40")), 1);
    private static readonly IPen LinePen = new Pen(Brushes.DodgerBlue, 2);

    private double _deadzone, _inX, _inY, _outX, _outY;

    public void SetDeadzone(double deadzone)
    {
        _deadzone = deadzone;
        InvalidateVisual();
    }

    /// <summary>Entrada cruda y salida procesada, ambas de -1 a 1 (arriba = +1).</summary>
    public void SetState(double inX, double inY, double outX, double outY)
    {
        _inX = inX; _inY = inY; _outX = outX; _outY = outY;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        double r = Math.Min(Bounds.Width, Bounds.Height) / 2 - 8;
        if (r <= 0) return;

        context.DrawEllipse(BackBrush, RingPen, center, r, r);
        context.DrawEllipse(null, GridPen, center, r / 2, r / 2);
        context.DrawLine(GridPen, new Point(center.X - r, center.Y), new Point(center.X + r, center.Y));
        context.DrawLine(GridPen, new Point(center.X, center.Y - r), new Point(center.X, center.Y + r));

        if (_deadzone > 0)
            context.DrawEllipse(DeadBrush, null, center, r * _deadzone, r * _deadzone);

        Point raw = ToPoint(center, r, _inX, _inY);
        Point processed = ToPoint(center, r, _outX, _outY);

        context.DrawEllipse(Brushes.Gray, null, raw, 6, 6);
        context.DrawLine(LinePen, center, processed);
        context.DrawEllipse(Brushes.DodgerBlue, null, processed, 9, 9);
    }

    private static Point ToPoint(Point center, double r, double x, double y)
    {
        double m = Math.Sqrt(x * x + y * y);
        if (m > 1) { x /= m; y /= m; }
        return new Point(center.X + x * r, center.Y - y * r);
    }
}