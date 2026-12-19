using Engine.Contracts;
using Engine.Core.Configuration;
using Engine.Core.Devices;
using Engine.Core.Input;
using Engine.Core.Output;
using Engine.Core.Parsing;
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

    public void Start()
    {
        EngineConfig config = ConfigStore.Load();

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

        _runtime = new ControllerRuntime(config, _pad);
        _runtime.ConfigChanged += cfg => ConfigStore.Save(cfg);

        _ipc = new EngineIpcServer(_runtime, Status(null, "Buscando mando…"));
        _ipcTask = _ipc.RunAsync(_cts.Token);
        _supervisorTask = Task.Run(() => SuperviseAsync(_cts.Token));
    }

    public async Task StopAsync()
    {
        _cts.Cancel();
        try { await Task.WhenAll(_supervisorTask, _ipcTask); }
        catch (Exception) { /* al cerrar, ya no importa */ }
        _pad?.Dispose();
    }

    private async Task SuperviseAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                DiscoveredController? chosen = ControllerDiscovery.FindSonyControllers().FirstOrDefault();
                if (chosen is null)
                {
                    _ipc!.SetStatus(Status(null, "Conecta un DualShock 4 o un DualSense por USB."));
                }
                else
                {
                    _ipc!.SetStatus(Status(chosen, null));
                    var reader = new HidInputReader(chosen.Device, ReportParserFactory.Create(chosen.Kind));
                    await _runtime!.RunSessionAsync(reader, ct); // vuelve cuando el mando se desconecta

                    if (ct.IsCancellationRequested) break;
                    SubmitNeutral();
                    _ipc.SetStatus(Status(null, "Mando desconectado. Esperando…"));
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                // Por ejemplo: otra app (DS4Windows, Steam) o HidHide tiene tomado el mando.
                SubmitNeutral();
                _ipc!.SetStatus(Status(null, ex.Message));
            }

            try { await Task.Delay(1000, ct); }
            catch (OperationCanceledException) { break; }
        }

        SubmitNeutral();
    }

    /// <summary>Suelta todo en el mando virtual para que no quede un botón "pegado".</summary>
    private void SubmitNeutral()
    {
        ControllerState neutral = default;
        try { _pad?.Submit(in neutral); }
        catch (Exception) { }
    }

    private StatusMessage Status(DiscoveredController? controller, string? detail) =>
        new(controller?.Name ?? "", controller?.Kind.ToString() ?? "", _pad is not null, controller is not null, detail);
}