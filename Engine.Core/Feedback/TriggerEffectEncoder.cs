using System.Buffers.Binary;
using Engine.Contracts;

namespace Engine.Core.Feedback;

/// <summary>Traduce un efecto a los 11 bytes por gatillo que entiende el DualSense (el recorrido se divide en 10 zonas).</summary>
public static class TriggerEffectEncoder
{
    public const int Length = 11;
    private const byte VibrationHz = 25;

    public static void Write(Span<byte> target, TriggerEffect effect)
    {
        target = target[..Length];
        target.Clear();

        float start = Math.Clamp(effect.Start, 0f, 1f);
        int force = (int)MathF.Round(Math.Clamp(effect.Strength, 0f, 1f) * 7f); // 0..7 = fuerza 1..8

        switch (effect.Kind)
        {
            case TriggerEffectKind.Resistance:
                target[0] = 0x21;
                WriteZones(target, start, force);
                break;

            case TriggerEffectKind.Weapon: // un "clic" con resistencia entre dos zonas, como un gatillo real
                int first = 2 + (int)MathF.Round(start * 5f);  // 2..7
                int last = Math.Min(first + 2, 8);
                target[0] = 0x25;
                BinaryPrimitives.WriteUInt16LittleEndian(target[1..], (ushort)((1 << first) | (1 << last)));
                target[3] = (byte)force;
                break;

            case TriggerEffectKind.Vibration:
                target[0] = 0x26;
                WriteZones(target, start, force);
                target[9] = VibrationHz;
                break;

            default:
                target[0] = 0x05; // sin efecto
                break;
        }
    }

    private static void WriteZones(Span<byte> target, float start, int force)
    {
        ushort active = 0;
        uint forces = 0;
        for (int zone = (int)MathF.Round(start * 9f); zone < 10; zone++)
        {
            active |= (ushort)(1 << zone);
            forces |= (uint)force << (3 * zone);
        }
        BinaryPrimitives.WriteUInt16LittleEndian(target[1..], active);
        BinaryPrimitives.WriteUInt32LittleEndian(target[3..], forces);
    }
}
