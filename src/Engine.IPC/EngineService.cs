using Engine.Contracts;
using Engine.Core.Configuration;
using Engine.Core.Devices;
using Engine.Core.Input;
using Engine.Core.Output;
using Engine.Core.Runtime;
using Engine.Core.State;

namespace Engine.IPC;

/// <summary>El motor completo: busca el mando, lo lee, procesa, emula y atiende al panel.</summary>
public sealed class EngineService
{
    private readonly CancellationTokenSource _cts = new();
    private IVirtualController? _pad;
    private ControllerRuntime? _runtime;
    private EngineIpcServer? _ipc;
    private Task _ipcTask = Task.CompletedTask;
    private Task _supervisorTask = Task.CompletedTask;
    private Task _watcherTask = Task.CompletedTask;

    private const string Disconnected = "Mando desconectado. Esperando…";

    public ControllerRuntime? Runtime => _runtime;

    /// <summary>Se dispara desde un hilo de fondo.</summary>
    public event Action<StatusMessage>? StatusChanged;

    public void Start()
    {
        ProfilesConfig profiles = ConfigStore.Load();

        try
        {
            _pad = new Xbox360VirtualController();
            _pad.Connect();
        }
        catch (Exception)
        {
            _pad?.Dispose(); // sin ViGEmBus seguimos igual, solo que sin mando virtual
            _pad = null;
        }

        _runtime = new ControllerRuntime(profiles.Profiles.First(p => p.Name == profiles.Active).Config, _pad);
        var manager = new ProfileManager(_runtime, profiles, data => ConfigStore.Save(data));

        _ipc = new EngineIpcServer(_runtime, manager, Status(null, "Buscando mando…"));
        _ipcTask = _ipc.RunAsync(_cts.Token);
        _supervisorTask = Task.Run(() => SuperviseAsync(_cts.Token));
        _watcherTask = Task.Run(() => ForegroundWatcher.RunAsync(manager.OnForegroundChanged, _cts.Token));
    }

    public async Task StopAsync()
    {
        _cts.Cancel();
        try { await Task.WhenAll(_supervisorTask, _ipcTask, _watcherTask); }
        catch (Exception) { /* al cerrar, ya no importa */ }
        _pad?.Dispose();
    }

    private async Task SuperviseAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            string detail = "Conecta un DualShock 4 o un DualSense por USB o Bluetooth.";
            try
            {
                // Puede haber varios (por ejemplo, emparejados pero apagados): usamos el primero que responda.
                foreach (DiscoveredController candidate in ControllerDiscovery.FindSonyControllers())
                {
                    if (await TryRunAsync(candidate, ct) is not { } problem) continue;
                    detail = problem;
                    if (problem == Disconnected) break; // volver a buscar desde el principio
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { detail = ex.Message; }

            if (ct.IsCancellationRequested) break;
            SetStatus(Status(null, detail));

            try { await Task.Delay(1000, ct); }
            catch (OperationCanceledException) { break; }
        }

        SubmitNeutral();
    }

    /// <summary>Usa un mando hasta que se vaya. Devuelve qué pasó, o null si nunca respondió.</summary>
    private async Task<string?> TryRunAsync(DiscoveredController controller, CancellationToken ct)
    {
        try
        {
            var reader = new HidInputReader(controller);
            reader.Connected += () => SetStatus(Status(controller, null));
            return await _runtime!.RunSessionAsync(reader, ct) ? Disconnected : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ex.Message; // por ejemplo: otra app (DS4Windows, Steam) o HidHide tiene tomado el mando
        }
        finally
        {
            SubmitNeutral();
        }
    }

    private void SetStatus(StatusMessage status)
    {
        _ipc!.SetStatus(status);
        StatusChanged?.Invoke(status);
    }

    /// <summary>Suelta todo en el mando virtual para que no quede un botón "pegado".</summary>
    private void SubmitNeutral()
    {
        ControllerState neutral = default;
        try { _pad?.Submit(in neutral); }
        catch (Exception) { }
    }

    private StatusMessage Status(DiscoveredController? controller, string? detail) =>
        new(controller?.Name ?? "", controller is null ? "" : $"{controller.Kind}, {(controller.Connection == ConnectionKind.Usb ? "USB" : "Bluetooth")}", _pad is not null, controller is not null, detail);
}