using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <summary>Cuánto se está "apuntando" (0 a 1), con una transición suave. La comparten el stick y el giroscopio.</summary>
public sealed class AdsBlend
{
    private readonly bool _enabled;
    private readonly ControllerButtons _button;
    private readonly float _transitionTicks;
    private float _amount;
    private long _last;

    public float GyroFactor { get; }

    public AdsBlend(AdsConfig c)
    {
        if (!(c.Sensitivity is >= 0.1f and <= 1f)) throw new ArgumentException("La sensibilidad al apuntar debe estar entre 0.1 y 1.");
        if (!(c.GyroFactor is >= 0f and <= 1f)) throw new ArgumentException("El factor de giro al apuntar debe estar entre 0 y 1.");
        if (c.TransitionMs is < 0 or > 500) throw new ArgumentException("La transición al apuntar debe estar entre 0 y 500 ms.");

        _enabled = c.Enabled;
        _button = ButtonParsing.Single(c.Button, "la capa de apuntado");
        _transitionTicks = c.TransitionMs * Stopwatch.Frequency / 1000f;
        GyroFactor = c.GyroFactor;
    }

    /// <summary>1 sin apuntar; el factor indicado al apuntar del todo. Se puede llamar varias veces por lectura.</summary>
    public float Factor(in ControllerState s, float whenAiming)
    {
        if (!_enabled) return 1f;

        bool aiming = (s.Buttons & _button) != 0;
        if (_last == 0 || _transitionTicks <= 0f) _amount = aiming ? 1f : 0f;
        else
        {
            float step = (s.Timestamp - _last) / _transitionTicks;
            _amount = Math.Clamp(_amount + (aiming ? step : -step), 0f, 1f);
        }
        _last = s.Timestamp;
        return 1f + (whenAiming - 1f) * _amount;
    }
}

/// <summary>
/// Reduce el stick derecho al apuntar. Solo escala lo que hay por encima de la anti-zona muerta: si se redujera
/// todo, los toques leves caerían dentro de la zona muerta del juego y se perderían los microajustes.
/// </summary>
public sealed class AdsStage(AdsBlend blend, float sensitivity, float antiDeadzone) : IPipelineStage
{
    public ControllerState Process(in ControllerState input)
    {
        float factor = blend.Factor(in input, sensitivity);
        float m = MathF.Sqrt(input.RightX * input.RightX + input.RightY * input.RightY);
        if (factor >= 1f || m <= antiDeadzone) return input;

        float k = (antiDeadzone + (m - antiDeadzone) * factor) / m;
        return input with { RightX = input.RightX * k, RightY = input.RightY * k };
    }
}
