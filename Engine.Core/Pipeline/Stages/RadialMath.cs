using Engine.Core.Pipeline.Curves;

namespace Engine.Core.Pipeline.Stages;

public static class RadialMath
{
    public static (float X, float Y) Deadzone(float x, float y, float inner, float outer)
    {
        float m = MathF.Sqrt(x * x + y * y);
        if (m <= inner) return (0f, 0f);

        float scaled = Math.Clamp((m - inner) / (outer - inner), 0f, 1f);
        float k = scaled / m;
        return (x * k, y * k);
    }

    /// <summary>
    /// Curva y anti-zona muerta sobre un recorrido 0..1. El mínimo de salida entra en rampa durante el primer
    /// tramo en vez de aparecer de golpe: así un toque leve da un movimiento leve y el ruido no hace saltar la mira.
    /// </summary>
    public static float Shape(float m, IResponseCurve curve, float antiDeadzone)
    {
        const float rampWidth = 0.04f; // unos 5 pasos del sensor
        m = Math.Clamp(m, 0f, 1f);
        float t = Math.Min(m / rampWidth, 1f);
        float floor = antiDeadzone * t * t * (3f - 2f * t);
        return floor + (1f - antiDeadzone) * curve.Apply(m);
    }

    /// <summary>Corrige el centro sin perder recorrido: el tope físico sigue valiendo 1 a ambos lados.</summary>
    public static float Recenter(float v, float center) =>
        center == 0f ? v : v >= center ? (v - center) / (1f - center) : (v - center) / (1f + center);

    public static (float X, float Y) Curve(float x, float y, IResponseCurve curve, float antiDeadzone = 0f)
    {
        float m = MathF.Sqrt(x * x + y * y);
        if (m <= 0f) return (0f, 0f);

        float k = Shape(m, curve, antiDeadzone) / m;
        return (x * k, y * k);
    }
}