using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Engine.Contracts;

namespace Engine.UI;

/// <summary>
/// El mando, dibujado y en vivo. Al pulsar una parte se avisa con su nombre: un botón de ButtonNames,
/// o LeftStick, RightStick, Light o Body.
/// </summary>
public sealed class ControllerView : Control
{
    public const string LeftStick = "LeftStick", RightStick = "RightStick", Light = "Light", Body = "Body";

    private const double W = 600, H = 372;
    private const double StickRadius = 40, CapRadius = 27, CapTravel = 12;
    private static readonly Point LeftCenter = new(207, 232), RightCenter = new(393, 232);

    private static readonly IBrush Shell = Brush("#E8ECF3"), ShellEdge = Brush("#B9C2D0"), Key = Brush("#FAFBFD");
    private static readonly IBrush Ink = Brush("#5B6577"), Dark = Brush("#12151C"), Cap = Brush("#2B313E"), CapEdge = Brush("#4A5366");
    private static readonly Typeface Face = new("Bahnschrift, Segoe UI", FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface Symbols = new("Segoe UI Symbol");

    private static readonly Geometry ShellShape = Geometry.Parse(
        "M300,58 L188,58 C146,54 116,60 98,84 C76,114 50,192 38,264 C30,314 36,356 68,364 C98,370 118,342 136,310 " +
        "C146,292 158,284 178,284 L422,284 C442,284 454,292 464,310 C482,342 502,370 532,364 C564,356 570,314 562,264 " +
        "C550,192 524,114 502,84 C484,60 454,54 412,58 Z");
    private static readonly Geometry InsetShape = Geometry.Parse(
        "M216,176 L384,176 C420,176 446,200 446,234 C446,262 434,276 440,296 C420,284 400,300 372,300 L228,300 " +
        "C200,300 180,284 160,296 C166,276 154,262 154,234 C154,200 180,176 216,176 Z");
    private static readonly Geometry PadShape = Geometry.Parse(
        "M206,62 L394,62 L386,152 C385,162 379,168 368,168 L232,168 C221,168 215,162 214,152 Z");
    private static readonly Geometry LightLeft = Geometry.Parse("M200,64 L208,154 C209,164 215,172 226,173");
    private static readonly Geometry LightRight = Geometry.Parse("M400,64 L392,154 C391,164 385,172 374,173");

    private sealed record Part(string Name, Rect Area, double Corner, string Glyph);

    private static readonly Part[] Keys =
    [
        new("L2", new(104, 2, 78, 34), 12, "L2"), new("R2", new(418, 2, 78, 34), 12, "R2"),
        new("L1", new(100, 40, 88, 15), 7, "L1"), new("R1", new(412, 40, 88, 15), 7, "R1"),
        Round("Triangle", 470, 98, "△"), Round("Circle", 508, 136, "○"), Round("Cross", 470, 174, "✕"), Round("Square", 432, 136, "□"),
        new("DPadUp", new(117, 92, 26, 32), 7, "▲"), new("DPadDown", new(117, 148, 26, 32), 7, "▼"),
        new("DPadLeft", new(86, 123, 32, 26), 7, "◀"), new("DPadRight", new(142, 123, 32, 26), 7, "▶"),
        new("Share", new(178, 80, 11, 25), 5.5, ""), new("Options", new(411, 80, 11, 25), 5.5, ""),
        new("PS", new(286, 192, 28, 22), 8, "PS"), new("Mute", new(284, 224, 32, 9), 4.5, ""),
    ];

    private static Part Round(string name, double x, double y, string glyph) => new(name, new(x - 17, y - 17, 34, 34), 17, glyph);

    private double _lx, _ly, _rx, _ry, _l2, _r2;
    private uint _buttons;
    private Color _light = Color.Parse("#1E50FF");
    private string? _selected, _hover;
    private Dictionary<string, string> _remaps = [];
    private bool _connected;

    public event Action<string>? PartPressed;

    public void SetState(FrameState i)
    {
        if (_connected && (_lx, _ly, _rx, _ry, _l2, _r2, _buttons) == (i.LeftX, i.LeftY, i.RightX, i.RightY, i.L2, i.R2, i.Buttons)) return;
        _connected = true;
        (_lx, _ly, _rx, _ry, _l2, _r2, _buttons) = (i.LeftX, i.LeftY, i.RightX, i.RightY, i.L2, i.R2, i.Buttons);
        InvalidateVisual();
    }

    public void SetDisconnected()
    {
        SetState(new FrameState(0, 0, 0, 0, 0, 0, 0));
        _connected = false;
        InvalidateVisual();
    }

    public void SetLight(Color color) { _light = color; InvalidateVisual(); }
    public void Select(string? part) { _selected = part; InvalidateVisual(); }

    public void SetRemaps(IEnumerable<ButtonMapConfig> map)
    {
        _remaps = [];
        foreach (ButtonMapConfig m in map) _remaps.TryAdd(m.Source, m.Target); // el motor rechaza los repetidos; aquí no deben cerrar el panel
        InvalidateVisual();
    }

    // ---------- Ratón ----------

    private double Scale => Math.Min(Bounds.Width / W, Bounds.Height / H);
    private Point Origin => new((Bounds.Width - W * Scale) / 2, (Bounds.Height - H * Scale) / 2);

    private string? PartAt(Point position)
    {
        if (Scale <= 0) return null;
        Point p = new((position.X - Origin.X) / Scale, (position.Y - Origin.Y) / Scale);

        foreach (Part key in Keys) if (key.Area.Inflate(3).Contains(p)) return key.Name;
        if (Point.Distance(p, LeftCenter) <= StickRadius) return LeftStick;
        if (Point.Distance(p, RightCenter) <= StickRadius) return RightStick;
        if (PadShape.FillContains(p)) return "Touchpad";
        if (p.Y < 180 && p.X is > 192 and < 408) return Light;
        return ShellShape.FillContains(p) ? Body : null;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetHover(PartAt(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHover(null);
    }

    private void SetHover(string? part)
    {
        if (part == _hover) return;
        _hover = part;
        Cursor = part is null ? Cursor.Default : new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(this, part switch
        {
            null => null,
            LeftStick => "Stick izquierdo",
            RightStick => "Stick derecho",
            Light => "Barra de luz",
            Body => "Giroscopio",
            _ => ButtonLook.Labels[Array.IndexOf(ButtonNames.All, part)],
        });
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (PartAt(e.GetPosition(this)) is { } part) PartPressed?.Invoke(part);
    }

    // ---------- Dibujo ----------

    public override void Render(DrawingContext context)
    {
        // Un control sin fondo no recibe el ratón en sus zonas vacías.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        if (Scale <= 0) return;

        using var _ = context.PushTransform(Matrix.CreateScale(Scale, Scale) * Matrix.CreateTranslation(Origin.X, Origin.Y));

        foreach (Part key in Keys.Take(4)) DrawKey(context, key);
        context.DrawGeometry(Shell, Outline(Body, ShellEdge, 1.5), ShellShape);
        context.DrawGeometry(Dark, null, InsetShape);

        foreach (Geometry strip in new[] { LightLeft, LightRight })
        {
            bool off = _light is { R: < 8, G: < 8, B: < 8 };
            if (!off)
            {
                context.DrawGeometry(null, Stroke(_light, 0.18, 13), strip);
                context.DrawGeometry(null, Stroke(_light, 0.35, 8), strip);
            }
            context.DrawGeometry(null, Stroke(off ? Color.Parse("#8D97A8") : _light, 1, 4), strip);
            if (_selected == Light || _hover == Light) context.DrawGeometry(null, new Pen(Palette.Accent, 1.5), strip);
        }

        bool touch = Pressed("Touchpad");
        context.DrawGeometry(touch ? Palette.Accent : Key, Outline("Touchpad", ShellEdge, 1), PadShape);

        foreach (Part key in Keys.Skip(4)) DrawKey(context, key);
        DrawStick(context, LeftCenter, _lx, _ly, LeftStick, "L3");
        DrawStick(context, RightCenter, _rx, _ry, RightStick, "R3");

        foreach (Part key in Keys) if (_remaps.ContainsKey(key.Name)) DrawBadge(context, key.Name, key.Area);
        DrawBadge(context, "L3", new Rect(LeftCenter.X - 16, LeftCenter.Y + 14, 32, 32));
        DrawBadge(context, "R3", new Rect(RightCenter.X - 16, RightCenter.Y + 14, 32, 32));
        DrawBadge(context, "Touchpad", new Rect(284, 130, 32, 32));
    }

    private bool Pressed(string name) => (_buttons & (1u << Array.IndexOf(ButtonNames.All, name))) != 0;

    private void DrawKey(DrawingContext context, Part key)
    {
        double level = key.Name switch { "L2" => _l2, "R2" => _r2, _ => Pressed(key.Name) ? 1 : 0 };
        bool shoulder = key.Area.Y < 60;
        var shape = new RoundedRect(key.Area, key.Corner);
        context.DrawRectangle(shoulder ? Cap : key.Name is "PS" or "Mute" ? CapEdge : Key, null, shape);

        if (level > 0)
        {
            using var clip = context.PushClip(shape);
            double height = key.Area.Height * Math.Clamp(level, 0, 1);
            context.DrawRectangle(Palette.Accent, null, new Rect(key.Area.X, key.Area.Bottom - height, key.Area.Width, height));
        }
        context.DrawRectangle(null, Outline(key.Name, shoulder ? CapEdge : ShellEdge, 1), shape);

        if (key.Glyph.Length == 0) return;
        bool letters = char.IsAsciiLetter(key.Glyph[0]);
        IBrush color = level > 0.6 ? Dark : shoulder || key.Name == "PS" ? Shell : Ink;
        double size = letters ? key.Name is "L1" or "R1" or "PS" ? 11 : 14 : key.Name.StartsWith("DPad") ? 9 : 16;
        DrawText(context, key.Glyph, key.Area.Center, size, color, letters ? Face : Symbols);
    }

    private void DrawStick(DrawingContext context, Point center, double x, double y, string part, string click)
    {
        context.DrawEllipse(Dark, Outline(part, CapEdge, 2), center, StickRadius, StickRadius);
        double m = Math.Max(1, Math.Sqrt(x * x + y * y));
        var cap = new Point(center.X + x / m * CapTravel, center.Y - y / m * CapTravel);
        context.DrawEllipse(Pressed(click) ? Palette.Accent : Cap, new Pen(CapEdge, 2), cap, CapRadius, CapRadius);
        context.DrawEllipse(null, new Pen(CapEdge, 1), cap, CapRadius - 7, CapRadius - 7);
    }

    // Lo que recibe el juego en lugar del botón que aprietas.
    private void DrawBadge(DrawingContext context, string name, Rect area)
    {
        if (!_remaps.TryGetValue(name, out string? target)) return;
        int index = Array.IndexOf(ButtonNames.All, target);
        string label = index < 0 ? "nada" : ButtonLook.Glyphs[index];
        var text = Text(label, 11, Dark, label.All(char.IsAscii) ? Face : Symbols);
        double width = Math.Max(18, text.Width + 10);
        var pill = new Rect(Math.Min(area.Right - 8, W - width), area.Bottom - 10, width, 16);
        context.DrawRectangle(Palette.Warn, new Pen(Dark, 1), pill, 8, 8);
        context.DrawText(text, new Point(pill.Center.X - text.Width / 2, pill.Center.Y - text.Height / 2));
    }

    private IPen Outline(string part, IBrush normal, double width) =>
        part == _selected ? new Pen(Palette.Accent, 3.5) : part == _hover ? new Pen(Palette.Accent, 2) : new Pen(normal, width);

    private static Pen Stroke(Color c, double opacity, double width) =>
        new(new SolidColorBrush(c, opacity), width, lineCap: PenLineCap.Round);

    private static FormattedText Text(string text, double size, IBrush color, Typeface face) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, color);

    private static void DrawText(DrawingContext context, string s, Point center, double size, IBrush color, Typeface face)
    {
        FormattedText text = Text(s, size, color, face);
        context.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2));
    }

    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex)).ToImmutable();
}
