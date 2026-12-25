namespace Engine.Contracts;

public enum CurveKind { Linear, Power, SCurve, Dynamic, Stepped }

public sealed record CurveConfig
{
    public CurveKind Kind { get; init; } = CurveKind.Linear;

    /// <summary>Exponente (Power) o fuerza 0..1 (SCurve, Dynamic, Stepped). En Linear no se usa.</summary>
    public float Value { get; init; } = 1f;
}

public sealed record StickConfig
{
    /// <summary>Dónde reposa de verdad el stick (-0.3 a 0.3). Lo mide la calibración; se resta antes de la zona muerta.</summary>
    public float CenterX { get; init; }
    public float CenterY { get; init; }

    public float Deadzone { get; init; } = 0.08f;
    public float OuterLimit { get; init; } = 1f;

    /// <summary>Salida mínima en cuanto mueves el stick: compensa la zona muerta propia del juego (0 a 0.5).</summary>
    public float AntiDeadzone { get; init; }
    public CurveConfig Curve { get; init; } = new() { Kind = CurveKind.Power, Value = 1.4f };
}

public enum TriggerEffectKind { Off, Resistance, Weapon, Vibration }

/// <summary>Gatillos adaptativos del DualSense. En un DualShock 4 no tienen efecto.</summary>
public sealed record TriggerEffectConfig
{
    public TriggerEffectKind Kind { get; init; } = TriggerEffectKind.Off;
    public float Start { get; init; } = 0.3f;     // punto del recorrido donde empieza (0 a 1)
    public float Strength { get; init; } = 0.6f;  // 0 a 1
}

public sealed record TriggerConfig
{
    public float Min { get; init; } = 0.03f;
    public float Max { get; init; } = 0.97f;
    public CurveConfig Curve { get; init; } = new();
    public TriggerEffectConfig Effect { get; init; } = new();
}

public sealed record SmoothingConfig
{
    public bool Enabled { get; init; } = true;
    public float MinCutoff { get; init; } = 1.0f;
    public float Beta { get; init; } = 10f;
    public float DCutoff { get; init; } = 1.0f;
}

public sealed record ButtonMapConfig
{
    /// <summary>Nombre del botón físico (ver ButtonNames.All).</summary>
    public string Source { get; init; } = "";

    /// <summary>Nombre del botón destino, o "None" para desactivarlo.</summary>
    public string Target { get; init; } = "";
}

public sealed record TurboConfig
{
    public string Button { get; init; } = "";
    public float RateHz { get; init; } = 10f;   // veces por segundo (1 a 30)
}

public enum MacroMode { Once, WhileHeld, Toggle }

public sealed record MacroStepConfig
{
    public List<string> Buttons { get; init; } = [];   // vacío = pausa
    public int DurationMs { get; init; } = 50;
}

public sealed record MacroConfig
{
    public string Name { get; init; } = "Macro";
    public string Trigger { get; init; } = "";
    public MacroMode Mode { get; init; } = MacroMode.Once;
    public bool BlockTrigger { get; init; } = true;    // el juego no ve el botón disparador
    public List<MacroStepConfig> Steps { get; init; } = [];
}

/// <summary>Capa de apuntado: mientras mantienes el botón, el stick derecho (y el giro) pierden sensibilidad.</summary>
public sealed record AdsConfig
{
    public bool Enabled { get; init; }
    public string Button { get; init; } = "L2";      // botón físico, antes del remapeo
    public float Sensitivity { get; init; } = 0.65f; // 0.1 a 1: factor sobre el stick derecho
    public float GyroFactor { get; init; } = 0.5f;   // 0 a 1: factor sobre el giroscopio (0 = sin giro al apuntar)
    public int TransitionMs { get; init; } = 80;     // 0 a 500: evita el tirón al entrar y salir
}

/// <summary>Ayudas de puntería sobre tu propio movimiento del stick derecho. Cada una va de 0 (apagada) a 1.</summary>
public sealed record AimAssistConfig
{
    public bool Enabled { get; init; }
    public float Brake { get; init; } = 0.8f;     // detiene la mira en cuanto sueltas el stick
    public float Straight { get; init; } = 0.5f;  // quita el temblor del eje que no usas
    public float Settle { get; init; } = 0.5f;    // ralentiza la corrección cuando te pasas del blanco
}

public enum GyroActivation { Always, WhileHeld, WhileReleased }

/// <summary>Apuntar girando el mando: el giro se suma al stick derecho.</summary>
public sealed record GyroConfig
{
    public bool Enabled { get; init; }
    public GyroActivation Activation { get; init; } = GyroActivation.WhileHeld;
    public string Button { get; init; } = "L2";       // botón físico, antes del remapeo
    public float Sensitivity { get; init; } = 1f;     // 0.1 a 5
    public float DeadzoneDps { get; init; } = 1f;     // giros más lentos que esto se ignoran (0 a 20 °/s)
    public float AntiDeadzone { get; init; } = 0.1f;  // 0 a 0.5
    public bool InvertX { get; init; }
    public bool InvertY { get; init; }
}

public sealed record FeedbackConfig
{
    public bool RumbleEnabled { get; init; } = true;
    public float RumbleStrength { get; init; } = 1f;       // 0 a 1
    public string LightColor { get; init; } = "#1E50FF";   // #RRGGBB
    public bool LowBatteryWarning { get; init; } = true;   // luz roja con 15 % o menos
}

public sealed record EngineConfig
{
    public StickConfig LeftStick { get; init; } = new();
    public StickConfig RightStick { get; init; } = new();
    public TriggerConfig LeftTrigger { get; init; } = new();
    public TriggerConfig RightTrigger { get; init; } = new();
    public SmoothingConfig Smoothing { get; init; } = new();
    public AdsConfig Ads { get; init; } = new();
    public AimAssistConfig AimAssist { get; init; } = new();
    public GyroConfig Gyro { get; init; } = new();
    public FeedbackConfig Feedback { get; init; } = new();
    public List<ButtonMapConfig> ButtonMap { get; init; } = [];
    public List<TurboConfig> Turbo { get; init; } = [];
    public List<MacroConfig> Macros { get; init; } = [];
}

public static class ButtonNames
{
    public const string None = "None";

    public static readonly string[] All =
    [
        "Cross", "Circle", "Square", "Triangle", "L1", "R1", "L2", "R2",
        "Share", "Options", "L3", "R3", "PS", "Touchpad", "Mute",
        "DPadUp", "DPadDown", "DPadLeft", "DPadRight",
    ];
}