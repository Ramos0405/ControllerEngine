using System.Diagnostics;
using Engine.Core.State;

namespace Engine.Core.Pipeline;

/// <summary>
/// Todo giroscopio marca un pequeño giro aunque esté quieto. Cuando el mando reposa cerca de un segundo,
/// se aprende ese error y se resta, así la mira no se va sola. Vive fuera del pipeline para no perder
/// la calibración cada vez que cambias un ajuste.
/// </summary>
public sealed class GyroCalibrator
{
    private const float MaxBiasDps = 6f;   // más que esto es movimiento, no error del sensor
    private const float StillnessDps = 0.8f;
    private static readonly long StillTicks = Stopwatch.Frequency * 8 / 10;

    private MotionState _bias, _min, _max, _sum;
    private int _count;
    private long _windowStart;

    public MotionState Bias => _bias;

    public ControllerState Process(in ControllerState input)
    {
        if (input.Motion is not { } raw) return input;
        Learn(raw, input.Timestamp);
        return input with
        {
            Motion = new MotionState(raw.PitchDps - _bias.PitchDps, raw.YawDps - _bias.YawDps, raw.RollDps - _bias.RollDps),
        };
    }

    private void Learn(MotionState m, long now)
    {
        if (_count == 0) Restart(m, now);
        else
        {
            _min = new(MathF.Min(_min.PitchDps, m.PitchDps), MathF.Min(_min.YawDps, m.YawDps), MathF.Min(_min.RollDps, m.RollDps));
            _max = new(MathF.Max(_max.PitchDps, m.PitchDps), MathF.Max(_max.YawDps, m.YawDps), MathF.Max(_max.RollDps, m.RollDps));
            _sum = new(_sum.PitchDps + m.PitchDps, _sum.YawDps + m.YawDps, _sum.RollDps + m.RollDps);
            _count++;
        }

        bool still = _max.PitchDps - _min.PitchDps < StillnessDps
            && _max.YawDps - _min.YawDps < StillnessDps
            && _max.RollDps - _min.RollDps < StillnessDps
            && MathF.Abs(m.PitchDps) < MaxBiasDps && MathF.Abs(m.YawDps) < MaxBiasDps && MathF.Abs(m.RollDps) < MaxBiasDps;

        if (!still) { Restart(m, now); return; }
        if (now - _windowStart < StillTicks) return;

        _bias = new(_sum.PitchDps / _count, _sum.YawDps / _count, _sum.RollDps / _count);
        Restart(m, now);
    }

    private void Restart(MotionState m, long now)
    {
        _min = _max = _sum = m;
        _count = 1;
        _windowStart = now;
    }
}
