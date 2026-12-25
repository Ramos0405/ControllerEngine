using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Engine.Core.State;

namespace Engine.Core.Parsing;

internal static class SonyReportDecoding
{
    /// <summary>Tamaño de los informes completos por Bluetooth; los últimos 4 bytes son el CRC.</summary>
    public const int BluetoothReportLength = 78;

    private const float GyroUnitsPerDps = 16.384f; // sensor de ±2000 °/s en 16 bits

    public static bool HasValidCrc(ReadOnlySpan<byte> r) =>
        BinaryPrimitives.ReadUInt32LittleEndian(r[(BluetoothReportLength - 4)..])
        == Crc32.Compute(Crc32.InputSeed, r[..(BluetoothReportLength - 4)]);

    public static MotionState Gyro(ReadOnlySpan<byte> d) => new(
        BinaryPrimitives.ReadInt16LittleEndian(d) / GyroUnitsPerDps,
        BinaryPrimitives.ReadInt16LittleEndian(d[2..]) / GyroUnitsPerDps,
        BinaryPrimitives.ReadInt16LittleEndian(d[4..]) / GyroUnitsPerDps);

    /// <summary>Informe 0x01 por Bluetooth: DS4 y DualSense usan el mismo orden, sin sensores ni batería.</summary>
    public static ControllerState ReducedBluetooth(ReadOnlySpan<byte> r, long timestamp) => BasicState(r[1..], timestamp);

    public static ControllerState BasicState(ReadOnlySpan<byte> d, long timestamp) => new(
        Stick(d[0]), StickInverted(d[1]),
        Stick(d[2]), StickInverted(d[3]),
        Trigger(d[7]), Trigger(d[8]),
        FaceAndDPad(d[4]) | Shoulders(d[5])
            | Flag(d[6], 0x01, ControllerButtons.PS)
            | Flag(d[6], 0x02, ControllerButtons.Touchpad),
        timestamp);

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