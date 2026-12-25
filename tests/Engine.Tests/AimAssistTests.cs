using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.Calibration;
using Engine.Core.Pipeline;
using Engine.Core.Runtime;
using Engine.Core.State;
using Xunit.Abstractions;

namespace Engine.Tests;

public sealed class AimAssistTests(ITestOutputHelper log)
{
    private static readonly AimAssistConfig None = new() { Enabled = true, Brake = 0, Straight = 0, Settle = 0 };

    private static EngineConfig With(AimAssistConfig a) => new()
    {
        RightStick = new() { Deadzone = 0, Curve = new() }, Smoothing = new() { Enabled = false }, AimAssist = a,
    };

    private static ControllerState At(double x, double y, double ms) =>
        new(0, 0, (float)x, (float)y, 0, 0, 0, (long)((ms + 1000) * Stopwatch.Frequency / 1000));

    /// <summary>Procesa un recorrido (función de ms) a 250 Hz y devuelve la salida.</summary>
    private static List<(double Ms, float X, float Y)> Run(AimAssistConfig a, double ms, Func<double, (double X, double Y)> path)
    {
        ProcessingPipeline p = PipelineFactory.Build(With(a));
        var o = new List<(double, float, float)>();
        for (double t = 0; t < ms; t += 4)
        {
            (double x, double y) = path(t);
            ControllerState s = At(Math.Round(x * 127) / 127, Math.Round(y * 127) / 127, t);
            ControllerState r = p.Process(in s);
            o.Add((t, r.RightX, r.RightY));
        }
        return o;
    }

    // A fondo, y al soltar vuelve en 40 ms y rebota un poco al otro lado.
    private static (double, double) Release(double t) =>
        (t < 200 ? 1 : t < 240 ? 1 - (t - 200) / 40 : t < 270 ? -0.15 * Math.Sin((t - 240) / 30 * Math.PI) : 0, 0);

    [Fact]
    public void Frenado_corta_el_arrastre_y_el_rebote_al_soltar()
    {
        double Travel(float brake) => Run(None with { Brake = brake }, 400, Release).Where(s => s.Ms > 200).Sum(s => Math.Abs(s.X));
        Assert.True(Travel(1) < Travel(0) * 0.45, $"{Travel(1):F2} de {Travel(0):F2}");
    }

    [Fact]
    public void Frenado_no_toca_un_movimiento_controlado()
    {
        (double, double) Slow(double t) => (0.5 + 0.5 * Math.Cos(t / 300 * Math.PI), 0); // baja a fondo en 300 ms
        Assert.Equal(Run(None, 300, Slow), Run(None with { Brake = 1 }, 300, Slow));
    }

    [Fact]
    public void Trazo_recto_quita_el_temblor_y_respeta_las_diagonales()
    {
        (double, double) Wobble(double t) => (0.6, 0.08 * Math.Sin(t / 40));
        double Rms(float s) => Math.Sqrt(Run(None with { Straight = s }, 1000, Wobble).Average(v => v.Y * v.Y));
        Assert.True(Rms(1) < Rms(0) * 0.6);
        Assert.Equal(Run(None, 100, _ => (0.5, 0.3)), Run(None with { Straight = 1 }, 100, _ => (0.5, 0.3)));
    }

    [Fact]
    public void Correccion_fina_actua_al_invertir_y_se_va_sola()
    {
        var o = Run(None with { Settle = 1 }, 900, t => (t < 200 ? 0.6 : -0.4, 0));
        Assert.Equal(0.6f, o.First(s => s.Ms == 100).X, 0.01f);
        Assert.InRange(o.First(s => s.Ms == 300).X, -0.2f, -0.1f);
        Assert.Equal(-0.4f, o[^1].X, 0.01f);
    }

    [Fact]
    public void Nunca_mueve_la_mira_sola_ni_aumenta_el_movimiento()
    {
        var random = new Random(7);
        ProcessingPipeline p = PipelineFactory.Build(With(new() { Enabled = true, Brake = 1, Straight = 1, Settle = 1 }));
        for (int i = 0; i < 20000; i++)
        {
            bool idle = random.Next(4) == 0;
            double a = random.NextDouble() * Math.Tau, m = idle ? 0 : random.NextDouble();
            ControllerState s = At(Math.Cos(a) * m, Math.Sin(a) * m, i * 4);
            ControllerState r = p.Process(in s);
            Assert.True(Math.Abs(r.RightX) <= Math.Abs(s.RightX) + 1e-5 && Math.Abs(r.RightY) <= Math.Abs(s.RightY) + 1e-5);
            Assert.True(r.RightX * s.RightX >= 0 && r.RightY * s.RightY >= 0);
        }
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    [InlineData(float.NaN)]
    public void Rechaza_valores_fuera_de_rango(float v) =>
        Assert.Throws<ArgumentException>(() => ControllerRuntime.Validate(With(new() { Brake = v })));

    /// <summary>
    /// Jugador simulado: ve con 120 ms de retraso, empuja hacia el blanco, tiembla y suelta de golpe al creer que llegó.
    /// El pulgar tarda en moverse, pero el muelle devuelve el stick deprisa.
    /// </summary>
    private static AimTestResult Play(AimAssistConfig a, double gain, int seed)
    {
        ProcessingPipeline p = PipelineFactory.Build(With(a));
        var random = new Random(seed);
        var test = new AimTest(0);
        var seen = new Queue<(double, double)>(Enumerable.Repeat((0.0, 0.0), 30));
        double x = 0, y = 0, shake = 0;
        for (int i = 0; i < 250 * 120 && test.Result is null; i++)
        {
            seen.Enqueue(test.TargetVisible ? (test.Target.X - test.X, test.Target.Y - test.Y) : (0, 0));
            (double ex, double ey) = seen.Dequeue();
            double d = Math.Sqrt(ex * ex + ey * ey), push = d < AimTest.Radius * 0.6 ? 0 : Math.Min(1, d * gain);
            shake = shake * 0.97 + (random.NextDouble() - 0.5) * 0.06;
            double tx = d > 0 ? (ex - ey * shake) / d * push : 0, ty = d > 0 ? (ey + ex * shake) / d * push : 0;
            double speed = push == 0 ? 0.12 : 0.06;
            x += (tx - x) * speed;
            y += (ty - y) * speed;
            ControllerState s = At(Math.Round(x * 127) / 127, Math.Round(y * 127) / 127, i * 4);
            ControllerState r = p.Process(in s);
            test.Update(0.004, r.RightX, r.RightY);
        }
        return test.Result!;
    }

    [Fact]
    public void Con_las_ayudas_el_jugador_simulado_se_pasa_menos_sin_tardar_mas()
    {
        (double Ms, double Dispersion, double Over, double Missed) Mean(AimAssistConfig a)
        {
            var r = (from gain in new[] { 3.0, 4.5, 6.0 } from seed in Enumerable.Range(1, 8) select Play(a, gain, seed)).ToList();
            var m = (r.Average(v => v.AcquisitionMs), r.Average(v => v.Dispersion), r.Average(v => v.Overshoots), r.Average(v => v.Missed));
            log.WriteLine($"{a}: {m}");
            return m;
        }
        var off = Mean(None);
        Mean(None with { Brake = 0.8f });
        Mean(None with { Straight = 0.5f });
        Mean(None with { Settle = 0.5f });
        var on = Mean(new AimAssistConfig { Enabled = true });
        Assert.True(on.Over < off.Over);
        Assert.True(on.Ms < off.Ms * 1.05);
        Assert.True(on.Missed <= off.Missed);
    }
}
