using Engine.Contracts;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <summary>Suma el giro del mando al stick derecho: el stick para giros grandes, la muñeca para afinar.</summary>
public sealed class GyroAimStage : IPipelineStage
{
    /// <summary>Con sensibilidad 1, girar a esta velocidad equivale al stick a fondo.</summary>
    private const float FullStickDps = 180f;

    private readonly GyroActivation _activation;
    private readonly ControllerButtons _button;
    private readonly float _scaleX, _scaleY, _deadzone, _anti;
    private readonly AdsBlend _ads;

    public GyroAimStage(GyroConfig c, AdsBlend ads)
    {
        _ads = ads;
        if (!Enum.IsDefined(c.Activation)) throw new ArgumentException("Modo de activación del giroscopio inválido.");
        if (!(c.Sensitivity is >= 0.1f and <= 5f)) throw new ArgumentException("La sensibilidad del giroscopio debe estar entre 0.1 y 5.");
        if (!(c.DeadzoneDps is >= 0f and <= 20f)) throw new ArgumentException("La zona muerta del giroscopio debe estar entre 0 y 20 °/s.");
        if (!(c.AntiDeadzone is >= 0f and <= 0.5f)) throw new ArgumentException("La anti-zona muerta del giroscopio debe estar entre 0 y 0.5.");

        _activation = c.Activation;
        _button = c.Activation == GyroActivation.Always
            ? ControllerButtons.None
            : ButtonParsing.Single(c.Button, "el giroscopio");
        float scale = c.Sensitivity / FullStickDps;
        _scaleX = c.InvertX ? scale : -scale; // yaw positivo = girar a la izquierda
        _scaleY = c.InvertY ? -scale : scale;
        _deadzone = c.DeadzoneDps;
        _anti = c.AntiDeadzone;
    }

    public ControllerState Process(in ControllerState input)
    {
        if (input.Motion is not { } motion || !IsActive(input.Buttons)) return input;

        float speed = MathF.Sqrt(motion.YawDps * motion.YawDps + motion.PitchDps * motion.PitchDps);
        if (speed <= _deadzone) return input;

        // Se resta la zona muerta (en vez de cortar) para que el movimiento empiece desde cero, sin salto.
        float keep = (speed - _deadzone) / speed * _ads.Factor(in input, _ads.GyroFactor);
        if (keep <= 0f) return input;
        float gx = motion.YawDps * keep * _scaleX;
        float gy = motion.PitchDps * keep * _scaleY;

        // Solo hace falta saltar la zona muerta del juego si el stick no la está superando ya.
        bool stickIdle = input.RightX == 0f && input.RightY == 0f;
        float m = MathF.Sqrt(gx * gx + gy * gy);
        if (stickIdle && _anti > 0f && m > 0f)
        {
            float k = (_anti + (1f - _anti) * Math.Min(m, 1f)) / m;
            gx *= k;
            gy *= k;
        }

        float x = input.RightX + gx, y = input.RightY + gy;
        float total = MathF.Sqrt(x * x + y * y);
        if (total > 1f) { x /= total; y /= total; }
        return input with { RightX = x, RightY = y };
    }

    private bool IsActive(ControllerButtons buttons) => _activation switch
    {
        GyroActivation.WhileHeld => (buttons & _button) != 0,
        GyroActivation.WhileReleased => (buttons & _button) == 0,
        _ => true,
    };
}
