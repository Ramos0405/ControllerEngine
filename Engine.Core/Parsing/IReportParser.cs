using Engine.Core.Devices;
using Engine.Core.State;

namespace Engine.Core.Parsing;

public interface IReportParser
{
    ControllerKind Kind { get; }
    bool TryParse(ReadOnlySpan<byte> report, long timestamp, out ControllerState state);
}

public static class ReportParserFactory
{
    public static IReportParser Create(ControllerKind kind) => kind switch
    {
        ControllerKind.DualShock4 => new DualShock4UsbParser(),
        ControllerKind.DualSense => new DualSenseUsbParser(),
        _ => throw new NotSupportedException($"No hay parser para {kind}."),
    };
}