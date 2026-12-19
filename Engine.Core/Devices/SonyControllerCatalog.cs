namespace Engine.Core.Devices;

public enum ControllerKind { Unknown = 0, DualShock4, DualSense }

public static class SonyControllerCatalog
{
    public const int VendorId = 0x054C;

    public static ControllerKind Identify(int productId) => productId switch
    {
        0x05C4 or 0x09CC => ControllerKind.DualShock4, // DS4 v1 / v2
        0x0CE6 or 0x0DF2 => ControllerKind.DualSense,  // DualSense / Edge
        _ => ControllerKind.Unknown,
    };
}