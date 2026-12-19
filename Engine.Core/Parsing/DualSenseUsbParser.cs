using Engine.Core.Devices;
using Engine.Core.State;
using static Engine.Core.Parsing.SonyReportDecoding;

namespace Engine.Core.Parsing;

public sealed class DualSenseUsbParser : IReportParser
{
    public ControllerKind Kind => ControllerKind.DualSense;

    public bool TryParse(ReadOnlySpan<byte> r, long timestamp, out ControllerState state)
    {
        if (r.Length < 11 || r[0] != 0x01) { state = default; return false; }

        // [1]=LX [2]=LY [3]=RX [4]=RY [5]=L2 [6]=R2 [7]=contador [8]=cruceta+frontales [9]=hombros [10]=PS/touchpad/mute
        ControllerButtons buttons = FaceAndDPad(r[8]) | Shoulders(r[9]);
        buttons |= Flag(r[10], 0x01, ControllerButtons.PS)
                 | Flag(r[10], 0x02, ControllerButtons.Touchpad)
                 | Flag(r[10], 0x04, ControllerButtons.Mute);

        state = new ControllerState(
            Stick(r[1]), StickInverted(r[2]),
            Stick(r[3]), StickInverted(r[4]),
            Trigger(r[5]), Trigger(r[6]),
            buttons, timestamp);
        return true;
    }
}