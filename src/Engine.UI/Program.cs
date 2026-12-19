using Avalonia;
using Avalonia.Threading;

namespace Engine.UI;

internal static class Program
{
    private const string ShowEventName = @"Local\ControllerEngine.ShowWindow";
    private static EventWaitHandle? _showEvent;

    [STAThread]
    public static int Main(string[] args)
    {
        using var mutex = new Mutex(true, @"Local\ControllerEngine.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            // Ya hay una copia en marcha: le pedimos que muestre su ventana y salimos.
            try { using var existing = EventWaitHandle.OpenExisting(ShowEventName); existing.Set(); }
            catch (Exception) { }
            return 0;
        }

        App.StartMinimized = args.Contains("--minimized");

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        new Thread(WaitForShowRequests) { IsBackground = true }.Start();

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static void WaitForShowRequests()
    {
        try
        {
            while (_showEvent!.WaitOne())
                Dispatcher.UIThread.Post(() => (Application.Current as App)?.ShowMainWindow());
        }
        catch (ObjectDisposedException) { }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}