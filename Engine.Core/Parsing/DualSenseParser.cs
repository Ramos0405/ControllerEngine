using System.Buffers.Binary;
using Engine.Core.Devices;
using Engine.Core.State;
using static Engine.Core.Parsing.SonyReportDecoding;

namespace Engine.Core.Parsing;

/// <summary>
/// USB: informe 0x01 con los datos desde el byte 1. Bluetooth: informe 0x31 con los mismos datos desde
/// el byte 2 y un CRC al final. Antes de activar el modo completo, Bluetooth manda un 0x01 reducido.
/// </summary>
public sealed class DualSenseParser(ConnectionKind connection) : IReportParser
{
    public ControllerKind Kind => ControllerKind.DualSense;

    public bool TryParse(ReadOnlySpan<byte> r, long timestamp, out ControllerState state)
    {
        state = default;
        if (r.Length < 10) return false;

        if (connection == ConnectionKind.Bluetooth)
        {
            if (r[0] == 0x01) { state = ReducedBluetooth(r, timestamp); return true; }
            if (r[0] != 0x31 || r.Length < BluetoothReportLength || !HasValidCrc(r)) return false;
            state = Decode(r[2..], timestamp);
            return true;
        }

        if (r[0] != 0x01 || r.Length < 11) return false;
        state = Decode(r[1..], timestamp);
        return true;
    }

    // [0]=LX [1]=LY [2]=RX [3]=RY [4]=L2 [5]=R2 [6]=contador [7]=cruceta+frontales [8]=hombros
    // [9]=PS/touchpad/mute [15..20]=giroscopio [27..30]=reloj del sensor [52]=batería
    private ControllerState Decode(ReadOnlySpan<byte> d, long timestamp)
    {
        ControllerButtons buttons = FaceAndDPad(d[7]) | Shoulders(d[8])
            | Flag(d[9], 0x01, ControllerButtons.PS)
            | Flag(d[9], 0x02, ControllerButtons.Touchpad)
            | Flag(d[9], 0x04, ControllerButtons.Mute);

        return new ControllerState(
            Stick(d[0]), StickInverted(d[1]),
            Stick(d[2]), StickInverted(d[3]),
            Trigger(d[4]), Trigger(d[5]),
            buttons, timestamp)
        {
            Motion = d.Length > 20 ? Gyro(d[15..]) : null,
            Battery = d.Length > 52 ? Battery(d[52]) : null,
            // El contador de [6] solo es fiable por USB; por Bluetooth la numeración va en la cabecera.
            Stamp = connection == ConnectionKind.Usb && d.Length > 30
                ? new ReportStamp(d[6], BinaryPrimitives.ReadUInt32LittleEndian(d[27..])) : null,
        };
    }

    // Nibble bajo = carga de 0 a 10. Nibble alto = 0 en uso, 1 cargando, 2 llena; el resto son errores.
    private static BatteryState? Battery(byte b)
    {
        int percent = Math.Min((b & 0x0F) * 10 + 5, 100);
        return (b >> 4) switch
        {
            0 => new BatteryState(percent, false),
            1 => new BatteryState(percent, true),
            2 => new BatteryState(100, true),
            _ => null,
        };
    }
}
