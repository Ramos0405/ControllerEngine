using Engine.Contracts;

namespace Engine.Core.Pipeline.Curves;

public interface IResponseCurve
{
    float Apply(float x);
}

public static class ResponseCurveFactory
{
    public static IResponseCurve Create(CurveConfig c) => c.Kind switch
    {
        CurveKind.Linear => LinearCurve.Instance,
        CurveKind.Power => new PowerCurve(c.Value),
        CurveKind.SCurve => new SCurve(c.Value),
        CurveKind.Dynamic => new DynamicCurve(c.Value),
        CurveKind.Stepped => new SteppedCurve(c.Value),
        _ => throw new ArgumentOutOfRangeException(nameof(c), $"Curva desconocida: {c.Kind}"),
    };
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

/// <summary>S invertida: responde pronto al salir del centro, se calma en el medio (seguimiento) y acelera al final.</summary>
public sealed class DynamicCurve : IResponseCurve
{
    private readonly float _strength;

    public DynamicCurve(float strength) => _strength = Math.Clamp(strength, 0f, 1f);

    public float Apply(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        float smooth = x * x * (3f - 2f * x);
        return x + _strength * (x - smooth);
    }
}

/// <summary>
/// Dos tramos rectos: uno de precisión con ganancia constante hasta el 70 % del recorrido, y otro rápido
/// para girar. Al ser recto, cada milímetro del pulgar vale lo mismo y es más fácil de memorizar.
/// </summary>
public sealed class SteppedCurve : IResponseCurve
{
    private const float Knee = 0.7f;
    private readonly float _kneeOutput;

    public SteppedCurve(float strength) => _kneeOutput = Knee * (1f - 0.6f * Math.Clamp(strength, 0f, 1f));

    public float Apply(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x <= Knee
            ? x / Knee * _kneeOutput
            : _kneeOutput + (x - Knee) / (1f - Knee) * (1f - _kneeOutput);
    }
}
