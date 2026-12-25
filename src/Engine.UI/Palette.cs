using Avalonia.Media;

namespace Engine.UI;

/// <summary>Colores de la aplicación. Los del XAML están en App.axaml y deben coincidir.</summary>
public static class Palette
{
    public static readonly IBrush Well = Brush("#191D26");
    public static readonly IBrush Raised = Brush("#363D4D");
    public static readonly IBrush Line = Brush("#3D4556");
    public static readonly IBrush Muted = Brush("#A5AEBF");
    public static readonly IBrush Accent = Brush("#6EA8FF");
    public static readonly IBrush Ok = Brush("#5AD6A0");
    public static readonly IBrush Warn = Brush("#FFC857");
    public static readonly IBrush Target = Brush("#FF8A5B");

    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex)).ToImmutable();
}
