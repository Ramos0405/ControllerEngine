using Engine.Core.Pipeline.Curves;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

public sealed class StickCurveStage : IPipelineStage
{
    private readonly IResponseCurve _left, _right;

    public StickCurveStage(IResponseCurve left, IResponseCurve right)
    {
        _left = left ?? throw new ArgumentNullException(nameof(left));
        _right = right ?? throw new ArgumentNullException(nameof(right));
    }

    public ControllerState Process(in ControllerState input)
    {
        (float lx, float ly) = RadialMath.Curve(input.LeftX, input.LeftY, _left);
        (float rx, float ry) = RadialMath.Curve(input.RightX, input.RightY, _right);
        return input with { LeftX = lx, LeftY = ly, RightX = rx, RightY = ry };
    }
}