using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.Calibration;
using Engine.Core.Pipeline;
using Engine.Core.Pipeline.Curves;
using Engine.Core.Runtime;
using Engine.Core.State;

namespace Engine.Tests;

public sealed class ShooterTests
{
    private static long Ms(double ms) => (long)(ms * Stopwatch.Frequency / 1000);

    private static ControllerState State(float rx, double ms, bool l2 = false, float yaw = 0) =>
        new(0, 0, rx, 0, 0, 0, l2 ? ControllerButtons.L2 : 0, Ms(ms)) { Motion = new MotionState(0, yaw, 0) };

    private static readonly EngineConfig Plain = new()
    {
        RightStick = new() { Deadzone = 0, Curve = new() },
        Smoothing = new() { Enabled = false },
        Ads = new() { Enabled = true, Sensitivity = 0.5f, GyroFactor = 0.5f, TransitionMs = 100 },
    };

    private static float Last(EngineConfig c, params ControllerState[] states)
    {
        ProcessingPipeline p = PipelineFactory.Build(c);
        float x = 0;
        foreach (ControllerState s in states) x = p.Process(in s).RightX;
        return x;
    }

    [Theory]
    [InlineData(CurveKind.Dynamic)]
    [InlineData(CurveKind.Stepped)]
    public void Curvas_nuevas_van_de_0_a_1_sin_retroceder(CurveKind kind)
    {
        foreach (float strength in new[] { 0f, 0.5f, 1f })
        {
            IResponseCurve c = ResponseCurveFactory.Create(new CurveConfig { Kind = kind, Value = strength });
            Assert.Equal(0f, c.Apply(0f), 0.0001f);
            Assert.Equal(1f, c.Apply(1f), 0.0001f);
            for (int i = 1; i <= 127; i++) Assert.True(c.Apply(i / 127f) > c.Apply((i - 1) / 127f));
        }
    }

    [Fact]
    public void ADS_entra_de_forma_gradual_y_llega_a_su_factor()
    {
        Assert.Equal(0.8f, Last(Plain, State(0.8f, 1000)), 0.001f);
        Assert.Equal(0.6f, Last(Plain, State(0.8f, 1000), State(0.8f, 1050, l2: true)), 0.01f);
        Assert.Equal(0.4f, Last(Plain, State(0.8f, 1000), State(0.8f, 1200, l2: true)), 0.001f);
    }

    [Fact]
    public void ADS_no_mete_los_microajustes_en_la_zona_muerta_del_juego()
    {
        EngineConfig c = Plain with { RightStick = Plain.RightStick with { AntiDeadzone = 0.2f } };
        Assert.True(Last(c, State(0.05f, 1000), State(0.05f, 1200, l2: true)) > 0.2f);
    }

    [Fact]
    public void ADS_reduce_el_giroscopio_y_cero_lo_apaga()
    {
        EngineConfig c = Plain with { Gyro = new() { Enabled = true, DeadzoneDps = 0, AntiDeadzone = 0 } };
        Assert.Equal(0.25f, Last(c, State(0, 1000), State(0, 1200, l2: true, yaw: -90)), 0.001f);
        EngineConfig off = c with { Ads = c.Ads with { GyroFactor = 0 } };
        Assert.Equal(0f, Last(off, State(0, 1000), State(0, 1200, l2: true, yaw: -90)));
    }

    /// <summary>Stick simulado: reposa en (0.06, -0.03) ± un desvío hacia el lado del que vuelve, y llega a "reach".</summary>
    private static StickCalibrationResult Calibrate(float hysteresis, float reach)
    {
        var c = new StickCalibrator();
        double t = 0;
        void Add(double x, double y) => c.Add((float)x, (float)y, t += 1 / 60.0);

        for (int k = 0; k < StickCalibrator.ReleasesNeeded; k++)
        {
            double a = k * Math.Tau / StickCalibrator.ReleasesNeeded;
            for (int i = 0; i < 10; i++) Add(Math.Cos(a) * 0.9, Math.Sin(a) * 0.9);
            for (int i = 0; i < 60; i++) Add(0.06 + Math.Cos(a) * hysteresis, -0.03 + Math.Sin(a) * hysteresis);
        }
        for (int i = 0; i < 400 && c.Result is null; i++) Add(Math.Cos(i * 0.1) * reach, Math.Sin(i * 0.1) * reach);
        return c.Result!;
    }

    [Fact]
    public void Calibracion_encuentra_el_centro_y_elimina_la_deriva()
    {
        StickCalibrationResult r = Calibrate(hysteresis: 0.03f, reach: 0.95f);
        Assert.Equal(0.06f, r.CenterX, 0.005f);
        Assert.Equal(-0.03f, r.CenterY, 0.005f);
        Assert.InRange(r.Deadzone, 0.03f, 0.06f); // sin corregir el centro haría falta ~0.1
        Assert.InRange(r.OuterLimit, 0.8f, 0.95f);
        Assert.False(r.IsWorn);

        var c = Plain with
        {
            RightStick = new() { CenterX = r.CenterX, CenterY = r.CenterY, Deadzone = r.Deadzone, OuterLimit = r.OuterLimit },
        };
        for (double a = 0; a < Math.Tau; a += 0.5)
        {
            var s = new ControllerState(0, 0, 0.06f + (float)Math.Cos(a) * 0.03f, -0.03f + (float)Math.Sin(a) * 0.03f, 0, 0, 0, 1);
            ControllerState o = PipelineFactory.Build(c).Process(in s);
            Assert.Equal((0f, 0f), (o.RightX, o.RightY));
        }
    }

    [Fact]
    public void Calibracion_avisa_de_un_stick_gastado() => Assert.True(Calibrate(0.15f, 1f).IsWorn);

    /// <summary>Jugador simulado: corrige en proporción al error, con un tiempo de reacción fijo.</summary>
    private static AimTestResult Play(double gain, double limit = 1)
    {
        var t = new AimTest(0);
        var delay = new Queue<(double, double)>(Enumerable.Repeat((0.0, 0.0), 9));
        for (int i = 0; i < 60 * 200 && t.Result is null; i++)
        {
            double ex = t.TargetVisible ? (t.Target.X - t.X) * gain : 0, ey = t.TargetVisible ? (t.Target.Y - t.Y) * gain : 0;
            double m = Math.Max(1, Math.Sqrt(ex * ex + ey * ey) / limit);
            delay.Enqueue((ex / m, ey / m));
            (double x, double y) = delay.Dequeue();
            t.Update(1 / 60.0, x, y);
        }
        return t.Result!;
    }

    [Fact]
    public void Campo_de_tiro_es_repetible_y_distingue_control_de_exceso()
    {
        AimTestResult steady = Play(gain: 2.5);
        Assert.Equal(steady, Play(gain: 2.5));
        Assert.Equal(0, steady.Missed);
        Assert.InRange(steady.AcquisitionMs, 200, 2000);

        Assert.InRange(steady.Variation, 0, 25); // un jugador idéntico no puede salir inconsistente

        AimTestResult nervous = Play(gain: 9);
        Assert.True(nervous.Overshoots > steady.Overshoots);
    }

    [Fact]
    public void Campo_de_tiro_sin_moverse_cuenta_todo_como_fallado()
    {
        AimTestResult r = Play(gain: 0);
        Assert.Equal((AimTest.TargetCount, 0.0), (r.Missed, r.AcquisitionMs));
    }

    [Theory]
    [InlineData(ShooterLayout.Unchanged)]
    [InlineData(ShooterLayout.Tactical)]
    [InlineData(ShooterLayout.TacticalJump)]
    public void El_perfil_shooter_es_valido_y_respeta_la_calibracion(ShooterLayout layout)
    {
        var mine = new EngineConfig { RightStick = new() { CenterX = 0.04f, Deadzone = 0.03f, OuterLimit = 0.93f } };
        EngineConfig c = ShooterPreset.Apply(mine, layout, gyro: true);
        ControllerRuntime.Validate(c);
        Assert.Equal((0.04f, 0.03f, 0.93f), (c.RightStick.CenterX, c.RightStick.Deadzone, c.RightStick.OuterLimit));
        Assert.Equal(0.05f, ShooterPreset.Apply(new() { RightStick = new() { Deadzone = 0 } }, layout, false).RightStick.Deadzone);
    }

    [Fact]
    public void Historial_resume_la_mediana_de_las_ultimas_sesiones()
    {
        string folder = Directory.CreateTempSubdirectory("ce-aim-").FullName;
        try
        {
            var history = new List<AimSession>();
            foreach (int ms in new[] { 9000, 500, 700, 600 })
                AimHistory.Add(history, new(DateTime.Now.AddMinutes(history.Count), "A", 0.1, new(ms, 50, 20, 0, 0, 20)), folder);
            AimSummary s = Assert.Single(AimHistory.Summarize(AimHistory.Load(folder)));
            Assert.Equal((4, 600.0), (s.Sessions, s.Median.AcquisitionMs));
        }
        finally { Directory.Delete(folder, true); }
    }
}
