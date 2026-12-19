using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Engine.UI;

public sealed class Sparkline : Control
{
    private const int Capacity = 120;

    private static readonly IBrush BackBrush = new SolidColorBrush(Color.Parse("#1A1B1E"));
    private static readonly IPen LinePen = new Pen(Brushes.DodgerBlue, 2);

    private readonly List<double> _values = [];

    public void Add(double value)
    {
        _values.Add(value);
        if (_values.Count > Capacity) _values.RemoveAt(0);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        context.DrawRectangle(BackBrush, null, new Rect(0, 0, w, h), 8, 8);
        if (_values.Count < 2) return;

        double max = Math.Max(_values.Max() * 1.2, 0.001);
        double step = w / (Capacity - 1);

        Point previous = default;
        for (int i = 0; i < _values.Count; i++)
        {
            double x = w - (_values.Count - 1 - i) * step;           // lo más nuevo, a la derecha
            double y = h - 6 - (_values[i] / max) * (h - 12);
            var p = new Point(x, y);
            if (i > 0) context.DrawLine(LinePen, previous, p);
            previous = p;
        }
    }
}