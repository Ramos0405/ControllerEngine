namespace Engine.Core.State;

/// <summary>Velocidad de giro en grados por segundo. Pitch: subir la punta (+). Yaw: girar a la izquierda (+).</summary>
public readonly record struct MotionState(float PitchDps, float YawDps, float RollDps);

public readonly record struct BatteryState(int Percent, bool Charging);

/// <summary>Marcas que pone el propio mando: contador de informes y reloj del sensor. Sirven para ver si repite o se pierde alguno.</summary>
public readonly record struct ReportStamp(byte Counter, uint SensorClock);

public readonly record struct ControllerState(
    float LeftX, float LeftY,
    float RightX, float RightY,
    float L2, float R2,
    ControllerButtons Buttons,
    long Timestamp) // Stopwatch.GetTimestamp() al recibir el informe
{
    /// <summary>null si el informe no trae sensores (modo Bluetooth reducido).</summary>
    public MotionState? Motion { get; init; }
    public BatteryState? Battery { get; init; }
    public ReportStamp? Stamp { get; init; }

    public bool IsPressed(ControllerButtons button) => (Buttons & button) == button;
}
