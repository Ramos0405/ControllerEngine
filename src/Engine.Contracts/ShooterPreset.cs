namespace Engine.Contracts;

public enum ShooterLayout { Unchanged, Tactical, TacticalJump }

/// <summary>Punto de partida reproducible para shooters. El porqué de cada valor está en docs/calibracion-shooter.md.</summary>
public static class ShooterPreset
{
    public const string ProfileName = "Shooter";

    /// <summary>Conserva lo que pertenece a tu mando (calibración, luz, vibración, macros) y cambia lo que afecta a la puntería.</summary>
    public static EngineConfig Apply(EngineConfig current, ShooterLayout layout, bool gyro) => current with
    {
        LeftStick = Stick(current.LeftStick) with { AntiDeadzone = 0f, Curve = new CurveConfig() },
        RightStick = Stick(current.RightStick) with
        {
            AntiDeadzone = 0.08f,
            Curve = new CurveConfig { Kind = CurveKind.Stepped, Value = 0.35f },
        },
        // Recorrido corto: el disparo sale al 35 % y el apuntado al 50 %.
        LeftTrigger = current.LeftTrigger with { Min = 0.05f, Max = 0.5f, Curve = new CurveConfig() },
        RightTrigger = current.RightTrigger with { Min = 0.05f, Max = 0.35f, Curve = new CurveConfig() },
        // El filtro de fábrica prioriza la suavidad; aquí se cambia parte de ella por menos retraso.
        Smoothing = new SmoothingConfig { Enabled = true, MinCutoff = 4f, Beta = 20f },
        Ads = new AdsConfig { Enabled = true },
        AimAssist = new AimAssistConfig { Enabled = true },
        Gyro = current.Gyro with
        {
            Enabled = gyro, Activation = GyroActivation.WhileHeld, Button = "L2",
            Sensitivity = 1f, DeadzoneDps = 0.5f, AntiDeadzone = 0.08f,
        },
        ButtonMap = layout == ShooterLayout.Unchanged ? current.ButtonMap : Layout(layout),
    };

    public static List<ButtonMapConfig> Layout(ShooterLayout layout) => layout switch
    {
        ShooterLayout.Tactical => [.. Swap("Circle", "R3")],
        ShooterLayout.TacticalJump => [.. Swap("Circle", "R3"), .. Swap("Cross", "L1")],
        _ => [],
    };

    private static ButtonMapConfig[] Swap(string a, string b) =>
        [new() { Source = a, Target = b }, new() { Source = b, Target = a }];

    // La calibración nunca da menos de 0.02: por debajo de eso nadie lo midió, y se usa un valor seguro.
    private static StickConfig Stick(StickConfig s) => s.Deadzone < 0.02f ? s with { Deadzone = 0.05f } : s;
}
