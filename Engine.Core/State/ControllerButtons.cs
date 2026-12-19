namespace Engine.Core.State;

[Flags]
public enum ControllerButtons : uint
{
    None = 0,
    Cross = 1 << 0, Circle = 1 << 1, Square = 1 << 2, Triangle = 1 << 3,
    L1 = 1 << 4, R1 = 1 << 5,
    L2 = 1 << 6, R2 = 1 << 7,          // click digital del gatillo
    Share = 1 << 8,                    // Share (DS4) / Create (DualSense)
    Options = 1 << 9, L3 = 1 << 10, R3 = 1 << 11,
    PS = 1 << 12, Touchpad = 1 << 13, Mute = 1 << 14, // Mute solo DualSense
    DPadUp = 1 << 15, DPadDown = 1 << 16, DPadLeft = 1 << 17, DPadRight = 1 << 18,
}