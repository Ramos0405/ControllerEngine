namespace Engine.Core.Pipeline.Curves;

public interface IResponseCurve
{
    float Apply(float x);
}

public sealed class LinearCurve : IResponseCurve
{
    public static readonly LinearCurve Instance = new();
    public float Apply(float x) => x;
}

/// <summary>exponente > 1: más precisión cerca del centro. exponente < 1: más sensible.</summary>
public sealed class PowerCurve : IResponseCurve
{
    private readonly float _exponent;

    public PowerCurve(float exponent)
    {
        if (exponent <= 0f) throw new ArgumentOutOfRangeException(nameof(exponent));
        _exponent = exponent;
    }

    public float Apply(float x) => MathF.Pow(Math.Clamp(x, 0f, 1f), _exponent);
}

/// <summary>Mezcla entre lineal (0) y "smoothstep" (1): suave en los extremos, rápida en el medio.</summary>
public sealed class SCurve : IResponseCurve
{
    private readonly float _strength;

    public SCurve(float strength) => _strength = Math.Clamp(strength, 0f, 1f);

    public float Apply(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        float smooth = x * x * (3f - 2f * x);
        return x + _strength * (smooth - x);
    }
}