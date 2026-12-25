using Engine.Core.Devices;
using Engine.Core.State;
using static Engine.Core.Parsing.SonyReportDecoding;

namespace Engine.Core.Parsing;

/// <summary>USB: informe 0x01 (datos desde el byte 1). Bluetooth completo: informe 0x11 (datos desde el byte 3, con CRC).</summary>
public sealed class DualShock4Parser(ConnectionKind connection) : IReportParser
{
    public ControllerKind Kind => ControllerKind.DualShock4;

    public bool TryParse(ReadOnlySpan<byte> r, long timestamp, out ControllerState state)
    {
        state = default;
        if (r.Length < 10) return false;

        if (connection == ConnectionKind.Bluetooth)
        {
            if (r[0] == 0x01) { state = ReducedBluetooth(r, timestamp); return true; }
            if (r[0] != 0x11 || r.Length < BluetoothReportLength || !HasValidCrc(r)) return false;
            state = Decode(r[3..], timestamp);
            return true;
        }

        if (r[0] != 0x01) return false;
        state = Decode(r[1..], timestamp);
        return true;
    }

    // [0]=LX [1]=LY [2]=RX [3]=RY [4]=cruceta+frontales [5]=hombros [6]=PS/touchpad [7]=L2 [8]=R2
    // [12..17]=giroscopio [29]=batería
    private static ControllerState Decode(ReadOnlySpan<byte> d, long timestamp) =>
        BasicState(d, timestamp) with
        {
            Motion = d.Length > 17 ? Gyro(d[12..]) : null,
            Battery = d.Length > 29 ? Battery(d[29]) : null,
        };

    // Bit 4 = cable conectado. Con cable, 0..9 es "cargando" y 10/11 "llena"; más alto es un error.
    private static BatteryState? Battery(byte b)
    {
        int level = b & 0x0F;
        bool cable = (b & 0x10) != 0;
        if (cable && level > 11) return null;
        return new BatteryState(level >= 10 ? 100 : level * 10 + 5, cable);
    }
}
