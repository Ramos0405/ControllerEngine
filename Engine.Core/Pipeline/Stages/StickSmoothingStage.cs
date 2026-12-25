using System.Diagnostics;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <param name="MinCutoff">Más bajo = más suavizado en reposo/lento (Hz).</param>
/// <param name="Beta">Más alto = menos lag cuando te mueves rápido.</param>
/// <param name="DCutoff">Suavizado de la velocidad estimada (Hz). Normalmente 1.</param>
public readonly record struct OneEuroSettings(float MinCutoff = 1.0f, float Beta = 10f, float DCutoff = 1.0f);

internal struct OneEuroFilter
{
    private float _rawPrev, _xHat, _dxHat;
    private long _timestampPrev;
    private bool _initialized;

    public float Filter(float value, long timestamp, in OneEuroSettings s)
    {
        if (!_initialized)
        {
            _initialized = true;
            _rawPrev = _xHat = value;
            _dxHat = 0f;
            _timestampPrev = timestamp;
            return value;
        }

        float dt = (float)((timestamp - _timestampPrev) / (double)Stopwatch.Frequency);
        if (dt < 1e-4f) dt = 1e-4f;
        _timestampPrev = timestamp;

        float dxRaw = (value - _rawPrev) / dt;
        _rawPrev = value;
        _dxHat += Alpha(dt, s.DCutoff) * (dxRaw - _dxHat);

        float cutoff = s.MinCutoff + s.Beta * MathF.Abs(_dxHat);
        _xHat += Alpha(dt, cutoff) * (value - _xHat);
        return _xHat;
    }

    public void Reset() => _initialized = false;

    private static float Alpha(float dt, float cutoff)
    {
        float tau = 1f / (2f * MathF.PI * cutoff);
        return 1f / (1f + tau / dt);
    }
}

public sealed class StickSmoothingStage : IPipelineStage
{
    private readonly OneEuroSettings _settings;
    private OneEuroFilter _lx, _ly, _rx, _ry; // sin readonly: el filtro guarda su estado

    public StickSmoothingStage(OneEuroSettings settings)
    {
        if (settings.MinCutoff <= 0f || settings.DCutoff <= 0f || settings.Beta < 0f)
            throw new ArgumentOutOfRangeException(nameof(settings));
        _settings = settings;
    }

    public ControllerState Process(in ControllerState input)
    {
        long t = input.Timestamp;

        // Al soltar el stick, vuelve a cero en el acto en vez de "arrastrarse" hasta el centro.
        if (input.LeftX == 0f && input.LeftY == 0f) { _lx.Reset(); _ly.Reset(); }
        if (input.RightX == 0f && input.RightY == 0f) { _rx.Reset(); _ry.Reset(); }

        return input with
        {
            LeftX = _lx.Filter(input.LeftX, t, in _settings),
            LeftY = _ly.Filter(input.LeftY, t, in _settings),
            RightX = _rx.Filter(input.RightX, t, in _settings),
            RightY = _ry.Filter(input.RightY, t, in _settings),
        };
    }
}