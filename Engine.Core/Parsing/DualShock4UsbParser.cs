using Engine.Core.Devices;
using Engine.Core.State;
using static Engine.Core.Parsing.SonyReportDecoding;

namespace Engine.Core.Parsing;

public sealed class DualShock4UsbParser : IReportParser
{
    public ControllerKind Kind => ControllerKind.DualShock4;

    public bool TryParse(ReadOnlySpan<byte> r, long timestamp, out ControllerState state)
    {
        if (r.Length < 10 || r[0] != 0x01) { state = default; return false; }

        // [1]=LX [2]=LY [3]=RX [4]=RY [5]=cruceta+frontales [6]=hombros [7]=PS/touchpad [8]=L2 [9]=R2
        ControllerButtons buttons = FaceAndDPad(r[5]) | Shoulders(r[6]);
        buttons |= Flag(r[7], 0x01, ControllerButtons.PS) | Flag(r[7], 0x02, ControllerButtons.Touchpad);

        state = new ControllerState(
            Stick(r[1]), StickInverted(r[2]),
            Stick(r[3]), StickInverted(r[4]),
            Trigger(r[8]), Trigger(r[9]),
            buttons, timestamp);
        return true;
    }
}