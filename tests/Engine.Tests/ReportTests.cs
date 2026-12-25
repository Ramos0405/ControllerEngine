using System.Buffers.Binary;
using System.Text;
using Engine.Contracts;
using Engine.Core.Devices;
using Engine.Core.Feedback;
using Engine.Core.Parsing;
using Engine.Core.State;

namespace Engine.Tests;

public class ReportTests
{
    private static void Seal(byte[] r, byte seed) =>
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(74), Crc32.Compute(seed, r.AsSpan(0, 74)));

    [Fact]
    public void Crc32_coincide_con_el_vector_estandar() =>
        Assert.Equal(0xCBF43926u, Crc32.Compute((byte)'1', Encoding.ASCII.GetBytes("23456789")));

    private static void FillDualSense(Span<byte> d)
    {
        d[..4].Fill(128);
        d[0] = 255;                 // LX a la derecha
        d[1] = 0;                   // LY arriba
        d[4] = 255;                 // L2 a fondo
        d[7] = 0x20 | 0x08;         // Cross, cruceta suelta
        d[8] = 0x04;                // L2 digital
        BinaryPrimitives.WriteInt16LittleEndian(d[15..], 1638);  // pitch ~100 °/s
        BinaryPrimitives.WriteInt16LittleEndian(d[17..], -1638); // yaw ~-100 °/s
        d[52] = 0x17;               // cargando, 75 %
    }

    [Theory]
    [InlineData(ConnectionKind.Usb)]
    [InlineData(ConnectionKind.Bluetooth)]
    public void DualSense_lee_lo_mismo_por_usb_y_bluetooth(ConnectionKind connection)
    {
        bool usb = connection == ConnectionKind.Usb;
        var r = new byte[usb ? 64 : 78];
        r[0] = (byte)(usb ? 0x01 : 0x31);
        FillDualSense(r.AsSpan(usb ? 1 : 2));
        if (!usb) Seal(r, Crc32.InputSeed);

        Assert.True(new DualSenseParser(connection).TryParse(r, 7, out ControllerState s));
        Assert.Equal((1f, 1f, 0f, 0f), (s.LeftX, s.LeftY, s.RightX, s.RightY));
        Assert.Equal(1f, s.L2);
        Assert.Equal(ControllerButtons.Cross | ControllerButtons.L2, s.Buttons);
        Assert.Equal(100f, s.Motion!.Value.PitchDps, 0.1f);
        Assert.Equal(-100f, s.Motion!.Value.YawDps, 0.1f);
        Assert.Equal(new BatteryState(75, true), s.Battery);
    }

    [Fact]
    public void Bluetooth_descarta_informes_danados()
    {
        var r = new byte[78];
        r[0] = 0x31;
        FillDualSense(r.AsSpan(2));
        Seal(r, Crc32.InputSeed);
        r[5] ^= 1;
        Assert.False(new DualSenseParser(ConnectionKind.Bluetooth).TryParse(r, 0, out _));
    }

    [Fact]
    public void Bluetooth_reducido_usa_el_orden_de_ds4()
    {
        byte[] r = [0x01, 128, 128, 128, 128, 0x28, 0x01, 0, 0, 255];
        Assert.True(new DualSenseParser(ConnectionKind.Bluetooth).TryParse(r, 0, out ControllerState s));
        Assert.Equal(ControllerButtons.Cross | ControllerButtons.L1, s.Buttons);
        Assert.Equal((0f, 1f), (s.L2, s.R2));
        Assert.Null(s.Motion);
    }

    [Theory]
    [InlineData(ConnectionKind.Usb)]
    [InlineData(ConnectionKind.Bluetooth)]
    public void DualShock4_lee_giro_y_bateria(ConnectionKind connection)
    {
        bool usb = connection == ConnectionKind.Usb;
        var r = new byte[usb ? 64 : 78];
        r[0] = (byte)(usb ? 0x01 : 0x11);
        Span<byte> d = r.AsSpan(usb ? 1 : 3);
        d[..4].Fill(128);
        d[4] = 0x08;
        d[8] = 255; // R2
        BinaryPrimitives.WriteInt16LittleEndian(d[14..], 1638);
        d[29] = 0x05;
        if (!usb) Seal(r, Crc32.InputSeed);

        Assert.True(new DualShock4Parser(connection).TryParse(r, 0, out ControllerState s));
        Assert.Equal(1f, s.R2);
        Assert.Equal(100f, s.Motion!.Value.YawDps, 0.1f);
        Assert.Equal(new BatteryState(55, false), s.Battery);
    }

    private static readonly FeedbackState Sample = new(200, 100, 1, 2, 3,
        new TriggerEffect(TriggerEffectKind.Weapon, 0f, 1f), new TriggerEffect(TriggerEffectKind.Resistance, 1f, 1f));

    [Fact]
    public void DualSense_usb_coloca_motores_luz_y_gatillos()
    {
        byte[] r = new DualSenseFeedbackReport(ConnectionKind.Usb).Build(in Sample);
        Assert.Equal(0x02, r[0]);
        Assert.Equal((100, 200), (r[3], r[4]));
        Assert.Equal(new byte[] { 0x21, 0x00, 0x02, 0, 0, 0, 0x38 }, r[11..18]); // derecho: solo la zona 9
        Assert.Equal(new byte[] { 0x25, 0x14, 0x00, 7 }, r[22..26]);             // izquierdo: zonas 2 y 4
        Assert.Equal(new byte[] { 1, 2, 3 }, r[45..48]);
    }

    [Theory]
    [InlineData(ControllerKind.DualSense, 0x31)]
    [InlineData(ControllerKind.DualShock4, 0x11)]
    public void Salida_bluetooth_lleva_crc_valido(ControllerKind kind, byte id)
    {
        byte[] r = FeedbackReportFactory.Create(kind, ConnectionKind.Bluetooth).Build(in Sample);
        Assert.Equal((78, id), (r.Length, r[0]));
        Assert.Equal(Crc32.Compute(Crc32.OutputSeed, r.AsSpan(0, 74)), BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(74)));
    }

    [Fact]
    public void Detecta_la_conexion_por_la_ruta()
    {
        Assert.Equal(ConnectionKind.Bluetooth, ControllerDiscovery.DetectConnection(
            @"\\?\hid#{00001124-0000-1000-8000-00805F9B34FB}_vid&0002054c_pid&0ce6#x"));
        Assert.Equal(ConnectionKind.Usb, ControllerDiscovery.DetectConnection(@"\\?\hid#vid_054c&pid_0ce6&mi_03#x"));
    }
}
