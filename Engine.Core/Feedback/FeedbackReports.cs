using System.Buffers.Binary;
using Engine.Core.Devices;
using Engine.Core.Parsing;

namespace Engine.Core.Feedback;

public interface IFeedbackReportBuilder
{
    /// <summary>Informe que hay que mandar una vez al conectar, o null si no hace falta.</summary>
    byte[]? BuildSetup();
    byte[] Build(in FeedbackState state);
}

public static class FeedbackReportFactory
{
    public static IFeedbackReportBuilder Create(ControllerKind kind, ConnectionKind connection) => kind switch
    {
        ControllerKind.DualShock4 => new DualShock4FeedbackReport(connection),
        ControllerKind.DualSense => new DualSenseFeedbackReport(connection),
        _ => throw new NotSupportedException($"No hay salida para {kind}."),
    };

    internal static void AppendCrc(byte[] report) =>
        BinaryPrimitives.WriteUInt32LittleEndian(
            report.AsSpan(report.Length - 4),
            Crc32.Compute(Crc32.OutputSeed, report.AsSpan(0, report.Length - 4)));
}

public sealed class DualSenseFeedbackReport(ConnectionKind connection) : IFeedbackReportBuilder
{
    private byte _sequence;

    /// <summary>Apaga la animación azul de conexión; sin esto, por Bluetooth se ignora el color.</summary>
    public byte[] BuildSetup() => Wrap(d =>
    {
        d[38] = 0x02; // permitir configurar la barra de luz
        d[41] = 0x02; // terminar la animación
    });

    public byte[] Build(in FeedbackState s)
    {
        FeedbackState state = s;
        return Wrap(d =>
        {
            d[0] = 0x01 | 0x02 | 0x04 | 0x08; // vibración compatible + gatillos derecho e izquierdo
            d[1] = 0x04;                      // barra de luz
            d[2] = state.SmallMotor;          // motor derecho
            d[3] = state.LargeMotor;          // motor izquierdo
            TriggerEffectEncoder.Write(d[10..], state.RightTrigger);
            TriggerEffectEncoder.Write(d[21..], state.LeftTrigger);
            d[44] = state.Red;
            d[45] = state.Green;
            d[46] = state.Blue;
        });
    }

    private delegate void Fill(Span<byte> data);

    private byte[] Wrap(Fill fill)
    {
        if (connection == ConnectionKind.Usb)
        {
            var usb = new byte[48];
            usb[0] = 0x02;
            fill(usb.AsSpan(1));
            return usb;
        }

        var bt = new byte[78];
        bt[0] = 0x31;
        bt[1] = (byte)(_sequence << 4);
        _sequence = (byte)((_sequence + 1) & 0x0F);
        bt[2] = 0x10;
        fill(bt.AsSpan(3));
        FeedbackReportFactory.AppendCrc(bt);
        return bt;
    }
}

public sealed class DualShock4FeedbackReport(ConnectionKind connection) : IFeedbackReportBuilder
{
    public byte[]? BuildSetup() => null;

    public byte[] Build(in FeedbackState s)
    {
        bool usb = connection == ConnectionKind.Usb;
        var report = new byte[usb ? 32 : 78];
        report[0] = (byte)(usb ? 0x05 : 0x11);
        if (!usb) report[1] = 0xC0 | 0x04; // datos HID + CRC, y el mando informa cada 4 ms

        Span<byte> d = report.AsSpan(usb ? 1 : 3);
        d[0] = 0x01 | 0x02; // motores + luz
        d[3] = s.SmallMotor;
        d[4] = s.LargeMotor;
        d[5] = s.Red;
        d[6] = s.Green;
        d[7] = s.Blue;

        if (!usb) FeedbackReportFactory.AppendCrc(report);
        return report;
    }
}
