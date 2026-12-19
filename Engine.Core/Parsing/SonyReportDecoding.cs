using System.Runtime.CompilerServices;
using Engine.Core.State;

namespace Engine.Core.Parsing;

internal static class SonyReportDecoding
{
    // Byte 0..255 -> -1..1, con el 128 exactamente en 0.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Stick(byte v) => v >= 128 ? (v - 128) / 127f : (v - 128) / 128f;

    // En HID el eje Y crece hacia abajo; lo invertimos para que arriba = +1.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float StickInverted(byte v) => 0f - Stick(v);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Trigger(byte v) => v / 255f;

    // Nibble bajo = cruceta (0..7 = direcciones, 8 = suelta). Bits altos = Square/Cross/Circle/Triangle.
    public static ControllerButtons FaceAndDPad(byte b)
    {
        ControllerButtons r = (b & 0x0F) switch
        {
            0 => ControllerButtons.DPadUp,
            1 => ControllerButtons.DPadUp | ControllerButtons.DPadRight,
            2 => ControllerButtons.DPadRight,
            3 => ControllerButtons.DPadRight | ControllerButtons.DPadDown,
            4 => ControllerButtons.DPadDown,
            5 => ControllerButtons.DPadDown | ControllerButtons.DPadLeft,
            6 => ControllerButtons.DPadLeft,
            7 => ControllerButtons.DPadLeft | ControllerButtons.DPadUp,
            _ => ControllerButtons.None,
        };
        return r
            | Flag(b, 0x10, ControllerButtons.Square)
            | Flag(b, 0x20, ControllerButtons.Cross)
            | Flag(b, 0x40, ControllerButtons.Circle)
            | Flag(b, 0x80, ControllerButtons.Triangle);
    }

    public static ControllerButtons Shoulders(byte b) =>
        Flag(b, 0x01, ControllerButtons.L1)
        | Flag(b, 0x02, ControllerButtons.R1)
        | Flag(b, 0x04, ControllerButtons.L2)
        | Flag(b, 0x08, ControllerButtons.R2)
        | Flag(b, 0x10, ControllerButtons.Share)
        | Flag(b, 0x20, ControllerButtons.Options)
        | Flag(b, 0x40, ControllerButtons.L3)
        | Flag(b, 0x80, ControllerButtons.R3);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ControllerButtons Flag(byte b, int mask, ControllerButtons flag) =>
        (b & mask) != 0 ? flag : ControllerButtons.None;
}