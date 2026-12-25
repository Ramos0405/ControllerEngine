using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Engine.Core.Calibration;

namespace Engine.UI;

/// <summary>Dibuja el campo de tiro: blanco, mira y un texto central cuando no hay prueba en marcha.</summary>
public sealed class AimField : Control
{
    private static readonly IBrush BackBrush = new SolidColorBrush(Color.Parse("#1A1B1E"));
    private static readonly IPen CenterPen = new Pen(new SolidColorBrush(Color.Parse("#3A3C40")), 1);
    private static readonly IBrush TargetBrush = new SolidColorBrush(Color.Parse("#F97316"));
    private static readonly IBrush HoldBrush = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IPen AimPen = new Pen(Brushes.White, 2);

    private AimTest? _test;
    private string _hint = "";

    public void Show(AimTest? test, string hint)
    {
        _test = test;
        _hint = hint;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        context.DrawRectangle(BackBrush, null, new Rect(0, 0, w, h), 8, 8);

        double scale = Math.Min(w / (2 * AimTest.HalfWidth), h / (2 * AimTest.HalfHeight));
        Point At(double x, double y) => new(w / 2 + x * scale, h / 2 - y * scale);
        double radius = AimTest.Radius * scale;

        context.DrawEllipse(null, CenterPen, At(0, 0), radius, radius);

        if (_test is { } test && test.Phase != AimTestPhase.Finished)
        {
            if (test.TargetVisible)
            {
                IBrush brush = test.Phase == AimTestPhase.Holding ? HoldBrush : TargetBrush;
                context.DrawEllipse(brush, null, At(test.Target.X, test.Target.Y), radius, radius);
            }
            Point aim = At(test.X, test.Y);
            context.DrawLine(AimPen, aim - new Point(10, 0), aim + new Point(10, 0));
            context.DrawLine(AimPen, aim - new Point(0, 10), aim + new Point(0, 10));
        }

        if (_hint.Length == 0) return;
        var text = new FormattedText(_hint, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 14, Brushes.Gray)
        {
            MaxTextWidth = Math.Max(1, w - 40),
            TextAlignment = TextAlignment.Center,
        };
        context.DrawText(text, new Point(20, h - text.Height - 14));
    }
}
