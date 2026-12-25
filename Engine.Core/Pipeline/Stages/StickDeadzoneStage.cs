using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <param name="CenterX">Posición real de reposo, medida al calibrar.</param>
/// <param name="Inner">Zona muerta (0 a 1). Típico: 0.05 a 0.10.</param>
/// <param name="Outer">Dónde se considera el stick "al máximo" (útil si un stick gastado no llega a 1).</param>
public readonly record struct StickDeadzone(float Inner, float Outer = 1f, float CenterX = 0f, float CenterY = 0f);

public sealed class StickDeadzoneStage : IPipelineStage
{
    private readonly StickDeadzone _left, _right;

    public StickDeadzoneStage(StickDeadzone left, StickDeadzone right)
    {
        Validate(left);
        Validate(right);
        _left = left;
        _right = right;
    }

    public ControllerState Process(in ControllerState input)
    {
        (float lx, float ly) = Apply(input.LeftX, input.LeftY, _left);
        (float rx, float ry) = Apply(input.RightX, input.RightY, _right);
        return input with { LeftX = lx, LeftY = ly, RightX = rx, RightY = ry };
    }

    private static (float X, float Y) Apply(float x, float y, StickDeadzone d) => RadialMath.Deadzone(
        RadialMath.Recenter(x, d.CenterX), RadialMath.Recenter(y, d.CenterY), d.Inner, d.Outer);

    private static void Validate(StickDeadzone d)
    {
        if (!(MathF.Abs(d.CenterX) <= 0.3f) || !(MathF.Abs(d.CenterY) <= 0.3f))
            throw new ArgumentException("El centro del stick debe estar entre -0.3 y 0.3.");
        if (d.Inner < 0f || d.Outer <= d.Inner || d.Outer > 1f)
            throw new ArgumentOutOfRangeException(nameof(d), "Se requiere 0 <= Inner < Outer <= 1.");
    }
}