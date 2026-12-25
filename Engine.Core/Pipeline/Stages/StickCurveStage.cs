using Engine.Core.Pipeline.Curves;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

public sealed class StickCurveStage : IPipelineStage
{
    private readonly IResponseCurve _left, _right;
    private readonly float _leftAnti, _rightAnti;

    public StickCurveStage(IResponseCurve left, IResponseCurve right, float leftAnti = 0f, float rightAnti = 0f)
    {
        if (!(leftAnti is >= 0f and <= 0.5f) || !(rightAnti is >= 0f and <= 0.5f))
            throw new ArgumentException("La anti-zona muerta debe estar entre 0 y 0.5.");
        _leftAnti = leftAnti;
        _rightAnti = rightAnti;
        _left = left ?? throw new ArgumentNullException(nameof(left));
        _right = right ?? throw new ArgumentNullException(nameof(right));
    }

    public ControllerState Process(in ControllerState input)
    {
        (float lx, float ly) = RadialMath.Curve(input.LeftX, input.LeftY, _left, _leftAnti);
        (float rx, float ry) = RadialMath.Curve(input.RightX, input.RightY, _right, _rightAnti);
        return input with { LeftX = lx, LeftY = ly, RightX = rx, RightY = ry };
    }
}