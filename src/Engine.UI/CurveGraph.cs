using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Engine.UI;

public sealed class CurveGraph : Control
{
    private static readonly IBrush BackBrush = new SolidColorBrush(Color.Parse("#1A1B1E"));
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#2E3136")), 1);
    private static readonly IPen RefPen = new Pen(Brushes.Gray, 1);
    private static readonly IPen CurvePen = new Pen(Brushes.DodgerBlue, 2.5);
    private static readonly IPen MarkerPen = new Pen(Brushes.Gold, 1);

    private Func<double, double>? _response;
    private double? _marker;

    /// <summary>Función de 0..1 a 0..1. Al asignarla, el gráfico se redibuja.</summary>
    public Func<double, double>? Response
    {
        get => _response;
        set { _response = value; InvalidateVisual(); }
    }

    /// <summary>Posición actual de entrada (0..1) para marcar con un punto. null = sin punto.</summary>
    public double? Marker
    {
        get => _marker;
        set
        {
            if (_marker == value) return;
            _marker = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        context.DrawRectangle(BackBrush, null, new Rect(0, 0, w, h), 8, 8);

        for (int i = 1; i < 4; i++)
        {
            double x = w * i / 4, y = h * i / 4;
            context.DrawLine(GridPen, new Point(x, 0), new Point(x, h));
            context.DrawLine(GridPen, new Point(0, y), new Point(w, y));
        }

        // Línea recta de referencia: así se sentiría sin zona muerta ni curva.
        context.DrawLine(RefPen, new Point(0, h), new Point(w, 0));

        if (_response is null) return;

        const int steps = 120;
        Point previous = new(0, h - Math.Clamp(_response(0), 0, 1) * h);
        for (int i = 1; i <= steps; i++)
        {
            double t = (double)i / steps;
            Point p = new(t * w, h - Math.Clamp(_response(t), 0, 1) * h);
            context.DrawLine(CurvePen, previous, p);
            previous = p;
        }

        if (_marker is double m)
        {
            m = Math.Clamp(m, 0, 1);
            double mx = m * w;
            double my = h - Math.Clamp(_response(m), 0, 1) * h;
            context.DrawLine(MarkerPen, new Point(mx, h), new Point(mx, my));
            context.DrawEllipse(Brushes.Gold, null, new Point(mx, my), 5, 5);
        }
    }
}