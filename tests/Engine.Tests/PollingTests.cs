using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.Calibration;
using Engine.Core.Devices;
using Engine.Core.Parsing;
using Engine.Core.Pipeline;
using Engine.Core.State;

namespace Engine.Tests;

public sealed class PollingTests
{
    private static PollingResult Measure(double ms, Func<int, ReportStamp?> stamp)
    {
        var test = new PollingTest(2);
        for (int i = 1; !test.Completed.IsCompleted; i++)
            test.Add(new ControllerState(0, 0, 0, 0, 0, 0, 0, (long)(i * ms * Stopwatch.Frequency / 1000)) { Stamp = stamp(i) });
        return test.Completed.Result;
    }

    [Theory]
    [InlineData(4, 250)]
    [InlineData(1, 1000)]
    public void Mide_la_frecuencia_sin_inventar_fallos(double ms, double hz)
    {
        PollingResult r = Measure(ms, i => new((byte)i, (uint)i * 3000)); // el contador da la vuelta en 256
        Assert.Equal(hz, r.Hz, 1.0);
        Assert.Equal(ms, r.MedianMs, 0.01);
        Assert.Equal((0.0, 0.0), (r.RepeatedPercent, r.LostPercent));
    }

    [Fact]
    public void Detecta_lecturas_repetidas_y_perdidas()
    {
        Assert.Equal(75.0, Measure(1, i => new((byte)i, (uint)(i / 4))).RepeatedPercent!.Value, 1.0);
        Assert.Equal(50.0, Measure(1, i => new((byte)(i * 2), (uint)i)).LostPercent!.Value, 1.0);
        Assert.Null(Measure(1, _ => null).RepeatedPercent);
    }

    [Fact]
    public void Lee_las_marcas_del_DualSense_por_USB()
    {
        var r = new byte[64];
        (r[0], r[7], r[28], r[29], r[30], r[31]) = (1, 0xB6, 0x0D, 0x04, 0x02, 0x01);
        Assert.True(new DualSenseParser(ConnectionKind.Usb).TryParse(r, 1, out ControllerState s));
        Assert.Equal(new ReportStamp(0xB6, 0x0102040D), s.Stamp);
    }

    /// <summary>A 1000 Hz el sensor avanza a saltos más bruscos por lectura; las ayudas no deben confundirlos con una suelta.</summary>
    [Fact]
    public void Las_ayudas_no_frenan_un_movimiento_controlado_a_1000_Hz()
    {
        var c = new EngineConfig
        {
            RightStick = new() { Deadzone = 0, Curve = new() }, Smoothing = new() { Enabled = false },
            AimAssist = new() { Enabled = true, Brake = 1, Straight = 0, Settle = 0 },
        };
        ProcessingPipeline p = PipelineFactory.Build(c);
        for (int t = 0; t < 300; t++)
        {
            float x = (float)(Math.Round((0.5 + 0.5 * Math.Cos(t / 300.0 * Math.PI)) * 127) / 127);
            var s = new ControllerState(0, 0, x, 0, 0, 0, 0, (t + 1000) * Stopwatch.Frequency / 1000);
            Assert.Equal(x, p.Process(in s).RightX, 0.0001f);
        }
    }
}
