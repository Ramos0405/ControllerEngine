using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <param name="Inner">Zona muerta (0 a 1). Típico: 0.05 a 0.10.</param>
/// <param name="Outer">Dónde se considera el stick "al máximo" (útil si un stick gastado no llega a 1).</param>
public readonly record struct StickDeadzone(float Inner, float Outer = 1f);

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
        (float lx, float ly) = RadialMath.Deadzone(input.LeftX, input.LeftY, _left.Inner, _left.Outer);
        (float rx, float ry) = RadialMath.Deadzone(input.RightX, input.RightY, _right.Inner, _right.Outer);
        return input with { LeftX = lx, LeftY = ly, RightX = rx, RightY = ry };
    }

    private static void Validate(StickDeadzone d)
    {
        if (d.Inner < 0f || d.Outer <= d.Inner || d.Outer > 1f)
            throw new ArgumentOutOfRangeException(nameof(d), "Se requiere 0 <= Inner < Outer <= 1.");
    }
}