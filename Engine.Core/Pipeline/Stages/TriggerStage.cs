using Engine.Core.Pipeline.Curves;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <param name="Min">Por debajo de este valor el gatillo cuenta como 0.</param>
/// <param name="Max">Por encima de este valor el gatillo cuenta como 1.</param>
public readonly record struct TriggerSettings(float Min, float Max, IResponseCurve Curve);

public sealed class TriggerStage : IPipelineStage
{
    private readonly TriggerSettings _left, _right;

    public TriggerStage(TriggerSettings left, TriggerSettings right)
    {
        Validate(left);
        Validate(right);
        _left = left;
        _right = right;
    }

    public ControllerState Process(in ControllerState input) =>
        input with { L2 = Map(input.L2, _left), R2 = Map(input.R2, _right) };

    private static float Map(float v, TriggerSettings t) =>
        t.Curve.Apply(Math.Clamp((v - t.Min) / (t.Max - t.Min), 0f, 1f));

    private static void Validate(TriggerSettings t)
    {
        if (t.Curve is null || t.Min < 0f || t.Max <= t.Min || t.Max > 1f)
            throw new ArgumentException("Se requiere 0 <= Min < Max <= 1 y una curva.");
    }
}