namespace Engine.Contracts;

public enum CurveKind { Linear, Power, SCurve }

public sealed record CurveConfig
{
    public CurveKind Kind { get; init; } = CurveKind.Linear;

    /// <summary>Exponente (Power) o fuerza 0..1 (SCurve). En Linear no se usa.</summary>
    public float Value { get; init; } = 1f;
}

public sealed record StickConfig
{
    public float Deadzone { get; init; } = 0.08f;
    public float OuterLimit { get; init; } = 1f;
    public CurveConfig Curve { get; init; } = new() { Kind = CurveKind.Power, Value = 1.4f };
}

public sealed record TriggerConfig
{
    public float Min { get; init; } = 0.03f;
    public float Max { get; init; } = 0.97f;
    public CurveConfig Curve { get; init; } = new();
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

public sealed record EngineConfig
{
    public StickConfig LeftStick { get; init; } = new();
    public StickConfig RightStick { get; init; } = new();
    public TriggerConfig LeftTrigger { get; init; } = new();
    public TriggerConfig RightTrigger { get; init; } = new();
    public SmoothingConfig Smoothing { get; init; } = new();
    public List<ButtonMapConfig> ButtonMap { get; init; } = [];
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