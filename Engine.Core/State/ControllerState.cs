namespace Engine.Core.State;

public readonly record struct ControllerState(
    float LeftX, float LeftY,
    float RightX, float RightY,
    float L2, float R2,
    ControllerButtons Buttons,
    long Timestamp) // Stopwatch.GetTimestamp() al recibir el informe
{
    public bool IsPressed(ControllerButtons button) => (Buttons & button) == button;
}