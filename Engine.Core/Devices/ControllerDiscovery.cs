using HidSharp;

namespace Engine.Core.Devices;

public sealed record DiscoveredController(HidDevice Device, ControllerKind Kind, string Name)
{
    public override string ToString() =>
        $"{Name} [{Kind}] VID:{Device.VendorID:X4} PID:{Device.ProductID:X4}";
}

public static class ControllerDiscovery
{
    public static IReadOnlyList<DiscoveredController> FindSonyControllers()
    {
        var found = new List<DiscoveredController>();

        foreach (HidDevice device in DeviceList.Local.GetHidDevices(SonyControllerCatalog.VendorId))
        {
            ControllerKind kind = SonyControllerCatalog.Identify(device.ProductID);
            if (kind == ControllerKind.Unknown) continue;

            found.Add(new DiscoveredController(device, kind, SafeName(device)));
        }
        return found;
    }

    private static string SafeName(HidDevice device)
    {
        try { return device.GetProductName(); }
        catch (IOException) { return "Sony controller"; }
    }
}