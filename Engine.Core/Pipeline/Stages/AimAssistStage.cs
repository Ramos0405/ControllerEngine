using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <summary>
/// Ayudas de puntería sobre el stick derecho. Solo moldean lo que hace tu pulgar: nunca mueven la mira por su cuenta
/// ni saben qué hay en pantalla. La ayuda del propio juego sigue actuando encima.
/// </summary>
public sealed class AimAssistStage : IPipelineStage
{
    private const float WindowSeconds = 0.008f;     // la velocidad se mide en tramos así: el sensor avanza a saltos
    private const float ReleaseSpeed = 8f;          // recorridos por segundo; frenar a propósito es más lento
    private const float ReboundSeconds = 0.06f, ReboundLimit = 0.35f;
    private const float StraightRatio = 0.35f;      // unos 19° respecto del eje
    private const float SettleHold = 0.25f, SettleFade = 0.15f, ReverseWindow = 0.3f;

    private readonly float _brake, _straight, _settle, _anti;

    private long _refTime;
    private float _refM;
    private bool _braking;
    private long _brakeEnd;                         // hasta cuándo se ignora el rebote
    private float _brakeX, _brakeY;                 // dirección que llevaba al soltar
    private float _dirX, _dirY;
    private long _dirTime, _settleStart;

    public AimAssistStage(AimAssistConfig c, float antiDeadzone)
    {
        foreach (float v in new[] { c.Brake, c.Straight, c.Settle })
            if (!(v is >= 0f and <= 1f)) throw new ArgumentException("Las ayudas de puntería deben estar entre 0 y 1.");
        (_brake, _straight, _settle, _anti) = (c.Brake, c.Straight, c.Settle, antiDeadzone);
    }

    public ControllerState Process(in ControllerState input)
    {
        float x = input.RightX, y = input.RightY, m = MathF.Sqrt(x * x + y * y);
        long now = input.Timestamp;

        float k = Brake(x, y, m, now);
        if (k > 0f) k *= SettleFactor(x, y, m, now);
        if (m <= 0f) return input;

        (x, y) = Straighten(x * k, y * k);
        return input with { RightX = x, RightY = y };
    }

    // Al soltar el stick, el muelle tarda unos milisegundos en volver y la mira sigue moviéndose; a veces hasta rebota al otro lado.
    private float Brake(float x, float y, float m, long now)
    {
        if (_brake <= 0f) return 1f;
        float dt = Seconds(_refTime, now);
        if (_refTime == 0 || dt > 0.1f) { (_refTime, _refM, _braking) = (now, m, false); return 1f; }

        if (dt >= WindowSeconds)
        {
            float speed = (_refM - m) / dt;
            if (speed > ReleaseSpeed)
            {
                if (!_braking && m > 0f) (_brakeX, _brakeY) = (x / m, y / m);
                _braking = true;
                _brakeEnd = now + (long)(ReboundSeconds * Stopwatch.Frequency);
            }
            else _braking = false;
            (_refTime, _refM) = (now, m);
        }

        bool rebound = now < _brakeEnd && m < ReboundLimit && x * _brakeX + y * _brakeY < 0f;
        return _braking || rebound ? 1f - _brake : 1f;
    }

    // Cambiar de sentido significa que te pasaste del blanco: la corrección sale más lenta para no pasarse otra vez.
    private float SettleFactor(float x, float y, float m, long now)
    {
        if (_settle <= 0f) return 1f;
        if (m > _anti + 0.05f)
        {
            float dx = x / m, dy = y / m;
            if (_dirTime != 0 && dx * _dirX + dy * _dirY < -0.3f && Seconds(_dirTime, now) < ReverseWindow) _settleStart = now;
            (_dirX, _dirY, _dirTime) = (dx, dy, now);
        }
        if (_settleStart == 0 || m <= _anti) return 1f;
        if (m > 0.85f) { _settleStart = 0; return 1f; } // un giro a fondo no es una corrección

        float t = Seconds(_settleStart, now);
        if (t > SettleHold + SettleFade) { _settleStart = 0; return 1f; }
        float amount = Math.Clamp((SettleHold + SettleFade - t) / SettleFade, 0f, 1f);
        float factor = 1f - 0.6f * _settle * amount;
        return (_anti + (m - _anti) * factor) / m;
    }

    // Quita el temblor del eje que no usas. Se desvanece hacia los 19°, así que las diagonales no cambian ni hay escalones.
    private (float, float) Straighten(float x, float y)
    {
        if (_straight <= 0f) return (x, y);
        float ax = MathF.Abs(x), ay = MathF.Abs(y);
        float major = MathF.Max(ax, ay), minor = MathF.Min(ax, ay);
        if (major <= 0f || minor >= major * StraightRatio) return (x, y);

        float keep = 1f - _straight * (1f - minor / (major * StraightRatio));
        return ax >= ay ? (x, y * keep) : (x * keep, y);
    }

    private static float Seconds(long from, long to) => (to - from) / (float)Stopwatch.Frequency;
}
