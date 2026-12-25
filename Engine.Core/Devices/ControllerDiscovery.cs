using HidSharp;

namespace Engine.Core.Devices;

public enum ConnectionKind { Usb, Bluetooth }

public sealed record DiscoveredController(HidDevice Device, ControllerKind Kind, ConnectionKind Connection, string Name)
{
    public override string ToString() =>
        $"{Name} [{Kind}, {Connection}] VID:{Device.VendorID:X4} PID:{Device.ProductID:X4}";
}

public static class ControllerDiscovery
{
    // Identificador del servicio HID de Bluetooth: Windows lo incluye en la ruta del dispositivo.
    private const string BluetoothHidService = "00001124-0000-1000-8000-00805f9b34fb";

    /// <summary>Mandos Sony visibles; primero los de USB (menos latencia y sin gastar batería).</summary>
    public static IReadOnlyList<DiscoveredController> FindSonyControllers()
    {
        var found = new List<DiscoveredController>();

        foreach (HidDevice device in DeviceList.Local.GetHidDevices(SonyControllerCatalog.VendorId))
        {
            ControllerKind kind = SonyControllerCatalog.Identify(device.ProductID);
            if (kind == ControllerKind.Unknown) continue;

            found.Add(new DiscoveredController(device, kind, DetectConnection(device.DevicePath), SafeName(device, kind)));
        }
        return found.OrderBy(c => c.Connection).ToList();
    }

    public static ConnectionKind DetectConnection(string devicePath) =>
        devicePath.Contains(BluetoothHidService, StringComparison.OrdinalIgnoreCase)
            ? ConnectionKind.Bluetooth
            : ConnectionKind.Usb;

    private static string SafeName(HidDevice device, ControllerKind kind)
    {
        try { return device.GetProductName(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return kind.ToString(); }
    }
}
