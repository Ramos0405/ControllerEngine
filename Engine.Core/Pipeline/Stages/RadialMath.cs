using Engine.Core.Pipeline.Curves;

namespace Engine.Core.Pipeline.Stages;

internal static class RadialMath
{
    public static (float X, float Y) Deadzone(float x, float y, float inner, float outer)
    {
        float m = MathF.Sqrt(x * x + y * y);
        if (m <= inner) return (0f, 0f);

        float scaled = Math.Clamp((m - inner) / (outer - inner), 0f, 1f);
        float k = scaled / m;
        return (x * k, y * k);
    }

    public static (float X, float Y) Curve(float x, float y, IResponseCurve curve, float antiDeadzone = 0f)
    {
        float m = MathF.Sqrt(x * x + y * y);
        if (m <= 0f) return (0f, 0f);

        float shaped = antiDeadzone + (1f - antiDeadzone) * curve.Apply(Math.Min(m, 1f));
        float k = shaped / m;
        return (x * k, y * k);
    }
}