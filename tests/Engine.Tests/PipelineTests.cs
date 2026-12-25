using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.Pipeline;
using Engine.Core.State;

namespace Engine.Tests;

public class PipelineTests
{
    private static readonly StickConfig Raw = new() { Deadzone = 0f, Curve = new() };
    private static readonly EngineConfig Plain = new()
    {
        LeftStick = Raw, RightStick = Raw,
        LeftTrigger = new() { Min = 0, Max = 1 }, RightTrigger = new() { Min = 0, Max = 1 },
        Smoothing = new() { Enabled = false },
    };

    private static long Ms(double ms) => (long)(ms * Stopwatch.Frequency / 1000);

    private static ControllerState State(
        float rx = 0, float ry = 0, float l2 = 0, float r2 = 0,
        ControllerButtons buttons = 0, long t = 0, MotionState? motion = null) =>
        new(0, 0, rx, ry, l2, r2, buttons, t) { Motion = motion };

    private static ControllerState Run(EngineConfig c, ControllerState s) => PipelineFactory.Build(c).Process(in s);

    private static EngineConfig Map(string from, string to) =>
        Plain with { ButtonMap = [new ButtonMapConfig { Source = from, Target = to }] };

    [Fact]
    public void Remapear_un_boton_a_L2_aprieta_el_gatillo_analogico()
    {
        ControllerState o = Run(Map("Cross", "L2"), State(buttons: ControllerButtons.Cross));
        Assert.Equal((1f, ControllerButtons.L2), (o.L2, o.Buttons));
    }

    [Fact]
    public void Remapear_L2_a_un_boton_suelta_el_gatillo_analogico()
    {
        ControllerState o = Run(Map("L2", "Cross"), State(l2: 0.8f, buttons: ControllerButtons.L2));
        Assert.Equal((0f, ControllerButtons.Cross), (o.L2, o.Buttons));
    }

    [Fact]
    public void Intercambiar_gatillos_conserva_el_recorrido()
    {
        EngineConfig c = Plain with
        {
            ButtonMap = [new() { Source = "L2", Target = "R2" }, new() { Source = "R2", Target = "L2" }],
        };
        ControllerState o = Run(c, State(l2: 0.25f, r2: 0.5f));
        Assert.Equal((0.5f, 0.25f), (o.L2, o.R2));
    }

    [Fact]
    public void Turbo_en_R2_suelta_el_analogico()
    {
        ProcessingPipeline p = PipelineFactory.Build(Plain with { Turbo = [new() { Button = "R2", RateHz = 10 }] });
        ControllerState on = State(r2: 1, buttons: ControllerButtons.R2, t: Ms(1000));
        ControllerState off = State(r2: 1, buttons: ControllerButtons.R2, t: Ms(1070));
        Assert.Equal(1f, p.Process(in on).R2);
        Assert.Equal(0f, p.Process(in off).R2);
    }

    [Fact]
    public void Macro_puede_apretar_R2()
    {
        EngineConfig c = Plain with
        {
            Macros = [new() { Trigger = "L1", Steps = [new() { Buttons = ["R2"], DurationMs = 50 }] }],
        };
        ControllerState o = Run(c, State(buttons: ControllerButtons.L1, t: Ms(1000)));
        Assert.Equal((1f, ControllerButtons.R2), (o.R2, o.Buttons));
    }

    [Fact]
    public void Anti_zona_muerta_salta_al_minimo_pero_el_centro_sigue_en_cero()
    {
        EngineConfig c = Plain with { RightStick = Raw with { AntiDeadzone = 0.2f } };
        Assert.Equal(0f, Run(c, State()).RightX);
        Assert.InRange(Run(c, State(rx: 0.01f)).RightX, 0.01f, 0.1f); // entra en rampa, sin salto
        Assert.InRange(Run(c, State(rx: 0.05f)).RightX, 0.2f, 0.27f);
        Assert.Equal(1f, Run(c, State(rx: 1f)).RightX, 0.001f);
    }

    [Fact]
    public void Al_soltar_el_stick_el_suavizado_no_deja_arrastre()
    {
        ProcessingPipeline p = PipelineFactory.Build(Plain with { Smoothing = new() });
        ControllerState held = State(rx: 1f, t: Ms(1000)), released = State(t: Ms(1004));
        p.Process(in held);
        Assert.Equal(0f, p.Process(in released).RightX);
    }

    private static readonly EngineConfig Gyro = Plain with
    {
        Gyro = new() { Enabled = true, AntiDeadzone = 0, DeadzoneDps = 0 },
    };

    [Fact]
    public void Giro_solo_actua_con_el_boton_apretado()
    {
        var right = new MotionState(0, -90, 0);
        Assert.Equal(0f, Run(Gyro, State(motion: right)).RightX);
        Assert.Equal(0.5f, Run(Gyro, State(motion: right, buttons: ControllerButtons.L2)).RightX, 0.001f);
    }

    [Fact]
    public void Giro_mas_stick_nunca_pasa_del_maximo()
    {
        ControllerState o = Run(Gyro, State(rx: 1, motion: new(500, -500, 0), buttons: ControllerButtons.L2));
        Assert.InRange(MathF.Sqrt(o.RightX * o.RightX + o.RightY * o.RightY), 0.99f, 1.001f);
    }

    [Fact]
    public void Calibrador_aprende_la_deriva_en_reposo_y_no_un_giro_real()
    {
        var c = new GyroCalibrator();
        ControllerState o = default;
        for (int i = 0; i < 300; i++)
        {
            ControllerState s = State(t: Ms(1000 + i * 4), motion: new(0, 1.5f + (i % 2) * 0.2f, 0));
            o = c.Process(in s);
        }
        Assert.Equal(0f, o.Motion!.Value.YawDps, 0.2f);

        for (int i = 0; i < 300; i++)
        {
            ControllerState s = State(t: Ms(3000 + i * 4), motion: new(0, 40f, 0));
            o = c.Process(in s);
        }
        Assert.Equal(40f, o.Motion!.Value.YawDps, 2f);
    }
}
