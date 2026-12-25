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
    public static IReportParser Create(ControllerKind kind, ConnectionKind connection) => kind switch
    {
        ControllerKind.DualShock4 => new DualShock4Parser(connection),
        ControllerKind.DualSense => new DualSenseParser(connection),
        _ => throw new NotSupportedException($"No hay parser para {kind}."),
    };
}