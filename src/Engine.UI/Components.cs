using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32;

namespace Engine.UI;

/// <summary>Controlador externo que CT3 necesita. La versión es fija: es la que está probada.</summary>
public sealed record Component(string Name, string Version, string Purpose, string Service, long Size, string Sha256, string Url, string PageUrl)
{
    public bool IsInstalled
    {
        get
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{Service}");
            return key is not null;
        }
    }
}

public static class Components
{
    private const string Publisher = "Nefarius Software Solutions e.U.";
    private const int UserCancelled = 1223;

    // Las huellas SHA-256 son las del catálogo de winget (microsoft/winget-pkgs) para estas mismas direcciones.
    public static readonly Component[] All =
    [
        new("ViGEmBus", "1.22.0", "Crea el mando virtual Xbox 360 que ve el juego. Sin él, la aplicación no funciona.", "ViGEmBus", 6_278_576,
            "89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A",
            "https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe",
            "https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0"),
        new("HidHide", "1.5.230", "Oculta tu mando físico al juego para que no reciba cada botón dos veces.", "HidHide", 8_078_016,
            "F4BBBCB82E6258641B887C74BC81C4C5F66E4AA811808DFC304347687B7605F6",
            "https://github.com/nefarius/HidHide/releases/download/v1.5.230.0/HidHide_1.5.230_x64.exe",
            "https://github.com/nefarius/HidHide/releases/tag/v1.5.230.0"),
    ];

    /// <summary>
    /// Descarga el instalador oficial, comprueba su huella y quién lo firma, y lo abre. Llamar solo después de que la persona acepte.
    /// Devuelve false si se canceló el permiso de administrador.
    /// </summary>
    public static async Task<bool> InstallAsync(Component c, IProgress<double> progress, CancellationToken ct = default)
    {
        string folder = Directory.CreateTempSubdirectory("CT3-").FullName;
        try
        {
            string file = Path.Combine(folder, Path.GetFileName(new Uri(c.Url).LocalPath));
            await Updater.DownloadAsync(c.Url, file, progress, ct);

            // Abierto mientras se comprueba y se ejecuta: así nadie puede cambiarlo entre medias.
            using FileStream guard = new(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            string hash = Convert.ToHexString(await SHA256.HashDataAsync(guard, ct));
            if (hash != c.Sha256 || !IsSignedBy(file, Publisher))
                throw new InvalidOperationException("La descarga no es la original del fabricante. No se instalará.");

            using Process? installer = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            if (installer is not null) await installer.WaitForExitAsync(ct);
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == UserCancelled) { return false; }
        finally
        {
            try { Directory.Delete(folder, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* Windows limpia Temp */ }
        }
    }

    public static void OpenPage(Component c) => Process.Start(new ProcessStartInfo(c.PageUrl) { UseShellExecute = true });

    // ---------- HidHide: permitir que este programa vea el mando oculto ----------

    private static string? HidHideCli
    {
        get
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                @"Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe");
            return File.Exists(path) ? path : null;
        }
    }

    /// <summary>null si HidHide no está o no responde.</summary>
    public static async Task<bool?> IsAllowedInHidHideAsync() =>
        Environment.ProcessPath is { } self && await RunCliAsync("--app-list") is { } list
            ? list.Contains($"\"{self}\"", StringComparison.OrdinalIgnoreCase) : null;

    public static async Task<bool> AllowInHidHideAsync()
    {
        if (Environment.ProcessPath is not { } self) return false;
        await RunCliAsync("--app-reg", self);
        return await IsAllowedInHidHideAsync() == true;
    }

    /// <summary>
    /// El ejecutable se llamaba ControllerEngine.exe. Si la persona ya lo había autorizado en esta misma carpeta,
    /// el permiso pasa a CT3.exe; si no, tras actualizar saldría «Sin mando».
    /// </summary>
    public static async Task InheritHidHidePermissionAsync()
    {
        if (Environment.ProcessPath is not { } self || await RunCliAsync("--app-list") is not { } list) return;
        string old = Path.Combine(Path.GetDirectoryName(self)!, "ControllerEngine.exe");
        bool Allowed(string path) => list.Contains($"\"{path}\"", StringComparison.OrdinalIgnoreCase);
        if (Allowed(old) && !Allowed(self)) await RunCliAsync("--app-reg", self);
    }

    public static bool OpenHidHide()
    {
        if (HidHideCli is not { } cli) return false;
        Process.Start(new ProcessStartInfo(Path.Combine(Path.GetDirectoryName(cli)!, "HidHideClient.exe")) { UseShellExecute = true });
        return true;
    }

    private static async Task<string?> RunCliAsync(params string[] args)
    {
        if (HidHideCli is not { } cli) return null;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        Process? p = null;
        try
        {
            p = Process.Start(new ProcessStartInfo(cli, args)
            {
                RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true,
            });
            if (p is null) return null;
            p.StandardInput.Close(); // para que nunca se quede esperando al teclado
            string output = await p.StandardOutput.ReadToEndAsync(timeout.Token);
            await p.WaitForExitAsync(timeout.Token);
            return p.ExitCode == 0 ? output : null;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or OperationCanceledException) { return null; }
        finally
        {
            // Si se cuelga y sigue abierto, HidHide rechaza a cualquier otro programa.
            try { if (p is { HasExited: false }) p.Kill(); }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { }
            p?.Dispose();
        }
    }

    // ---------- Firma digital ----------

    public static bool IsSignedBy(string file, string publisher)
    {
        if (!HasValidSignature(file)) return false;
#pragma warning disable SYSLIB0057 // no hay otra forma en .NET de leer el firmante de un .exe
        using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
#pragma warning restore SYSLIB0057
        return certificate.GetNameInfo(X509NameType.SimpleName, false) == publisher;
    }

    private static bool HasValidSignature(string file)
    {
        var info = new WintrustFileInfo { Size = Marshal.SizeOf<WintrustFileInfo>(), Path = file };
        IntPtr pointer = Marshal.AllocHGlobal(info.Size);
        try
        {
            Marshal.StructureToPtr(info, pointer, false);
            var data = new WintrustData
            {
                Size = Marshal.SizeOf<WintrustData>(),
                UiChoice = 2,        // sin ventanas
                RevocationChecks = 1, // también si el certificado fue anulado
                ProviderFlags = 0x40, // en toda la cadena
                UnionChoice = 1,     // es un archivo
                File = pointer,
                StateAction = 1,     // comprobar
            };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            int result = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
            data.StateAction = 2;    // liberar
            WinVerifyTrust(new IntPtr(-1), ref action, ref data);
            return result == 0;
        }
        finally
        {
            Marshal.DestroyStructure<WintrustFileInfo>(pointer);
            Marshal.FreeHGlobal(pointer);
        }
    }

    [DllImport("wintrust.dll")]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref WintrustData data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WintrustFileInfo
    {
        public int Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Path;
        public IntPtr Handle, KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WintrustData
    {
        public int Size;
        public IntPtr PolicyCallback, SipClient;
        public int UiChoice, RevocationChecks, UnionChoice;
        public IntPtr File;
        public int StateAction;
        public IntPtr StateData, UrlReference;
        public int ProviderFlags, UiContext;
        public IntPtr SignatureSettings;
    }
}
