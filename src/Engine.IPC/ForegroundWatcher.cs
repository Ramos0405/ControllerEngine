using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Engine.IPC;

/// <summary>Mira una vez por segundo qué programa está en primer plano. Solo lee su nombre: no toca el proceso del juego.</summary>
internal static partial class ForegroundWatcher
{
    public static async Task RunAsync(Action<string> onForeground, CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows()) return;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
                if (CurrentProcessName() is { } name) onForeground(name);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>null si no se sabe o si es nuestro propio panel (abrirlo no debe sacarte del perfil del juego).</summary>
    private static string? CurrentProcessName()
    {
        nint window = GetForegroundWindow();
        if (window == 0) return null;
        GetWindowThreadProcessId(window, out uint pid);
        if (pid == 0 || pid == Environment.ProcessId) return null;

        try
        {
            using Process process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null; // se cerró justo ahora
        }
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
