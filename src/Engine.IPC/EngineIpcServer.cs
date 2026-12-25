using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Engine.Contracts;
using Engine.Core.Configuration;
using Engine.Core.Pipeline;
using Engine.Core.Runtime;
using Engine.Core.State;

namespace Engine.IPC;

public sealed class EngineIpcServer
{
    private readonly ControllerRuntime _runtime;
    private readonly ProfileManager _profiles;
    private readonly object _frameGate = new();
    private ControllerState _lastInput, _lastOutput;
    private volatile StatusMessage _status;
    private int _statusVersion, _profilesVersion;

    public EngineIpcServer(ControllerRuntime runtime, ProfileManager profiles, StatusMessage status)
    {
        _profiles = profiles;
        _profiles.Changed += () => Interlocked.Increment(ref _profilesVersion);
        _runtime = runtime;
        _status = status;
        _runtime.FrameProcessed += OnFrame;
    }

    /// <summary>Cambia el estado que ven los paneles. Si es igual al anterior, no hace nada.</summary>
    public void SetStatus(StatusMessage status)
    {
        if (status == _status) return;
        _status = status;
        Interlocked.Increment(ref _statusVersion);
    }

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                PipeProtocol.PipeName, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            try
            {
                await pipe.WaitForConnectionAsync(ct);
                await ServeClientAsync(pipe, ct);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception) { /* el panel se cerró de golpe o algo falló con él: esperamos al siguiente */ }
        }
    }

    private async Task ServeClientAsync(Stream pipe, CancellationToken ct)
    {
        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true };
        using var writeLock = new SemaphoreSlim(1, 1);
        using var clientCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        CancellationToken token = clientCts.Token;

        async Task SendAsync(Message message)
        {
            string line = JsonSerializer.Serialize(message, PipeProtocol.Json);
            await writeLock.WaitAsync(token);
            try { await writer.WriteLineAsync(line.AsMemory(), token); }
            finally { writeLock.Release(); }
        }

        int sentVersion = Volatile.Read(ref _statusVersion);
        int sentProfiles = Volatile.Read(ref _profilesVersion);
        await SendAsync(_status);
        await SendAsync(_profiles.Describe());
        await SendAsync(new ConfigMessage(_runtime.Config));

        int measuring = 0;
        Task pollingTask = Task.CompletedTask;
        async Task MeasureAsync()
        {
            try { await SendAsync(new PollingResultMessage(await _runtime.MeasurePollingAsync(token))); }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException) { }
            finally { Volatile.Write(ref measuring, 0); }
        }

        Task streamTask = Task.Run(async () =>
        {
            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(16));
                int tick = 0;
                while (await timer.WaitForNextTickAsync(token))
                {
                    int version = Volatile.Read(ref _statusVersion);
                    if (version != sentVersion)
                    {
                        sentVersion = version;
                        await SendAsync(_status);
                    }

                    version = Volatile.Read(ref _profilesVersion);
                    if (version != sentProfiles)
                    {
                        sentProfiles = version;
                        await SendAsync(_profiles.Describe());
                        await SendAsync(new ConfigMessage(_runtime.Config));
                    }

                    await SendAsync(MakeFrame());                          // ~60 veces por segundo
                    if (++tick % 6 == 0) await SendAsync(MakeTelemetry()); // ~10 veces por segundo
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException) { }
        }, CancellationToken.None);

        try
        {
            while (await reader.ReadLineAsync(token) is { } line)
            {
                Message? message;
                try { message = JsonSerializer.Deserialize<Message>(line, PipeProtocol.Json); }
                catch (JsonException ex)
                {
                    await SendAsync(new ErrorMessage($"Mensaje inválido: {ex.Message}"));
                    continue;
                }

                if (message is ProfileCommandMessage command)
                {
                    try { _profiles.Execute(command); } // la confirmación sale del bucle de envío
                    catch (Exception ex) when (ex is not OperationCanceledException and not IOException)
                    {
                        await SendAsync(new ErrorMessage(ex.Message));
                    }
                }
                else if (message is TestRumbleMessage)
                {
                    _ = TestRumbleAsync();
                }
                else if (message is StartPollingTestMessage)
                {
                    if (Interlocked.Exchange(ref measuring, 1) == 0) pollingTask = MeasureAsync();
                }
                else if (message is SetConfigMessage { Config: { } newConfig } set)
                {
                    try
                    {
                        _profiles.SaveConfig(newConfig, set.Profile);
                        await SendAsync(new ConfigMessage(_runtime.Config)); // confirmación
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException and not IOException)
                    {
                        await SendAsync(new ErrorMessage($"Configuración rechazada: {ex.Message}"));
                    }
                }
                else if (message is SetConfigMessage)
                {
                    await SendAsync(new ErrorMessage("Falta el campo 'config'."));
                }
            }
        }
        finally
        {
            clientCts.Cancel();
            await streamTask;
            await pollingTask; // usa el canal: no puede sobrevivirle
        }
    }

    private async Task TestRumbleAsync()
    {
        _runtime.SetRumble(200, 200);
        await Task.Delay(500);
        _runtime.SetRumble(0, 0);
    }

    private void OnFrame(in ControllerState input, in ControllerState output)
    {
        lock (_frameGate) { _lastInput = input; _lastOutput = output; }
    }

    private FrameMessage MakeFrame()
    {
        ControllerState input, output;
        lock (_frameGate) { input = _lastInput; output = _lastOutput; }
        return new FrameMessage(ToDto(input), ToDto(output));
    }

    private static FrameState ToDto(ControllerState s) =>
        new(s.LeftX, s.LeftY, s.RightX, s.RightY, s.L2, s.R2, (uint)s.Buttons);

    private TelemetryMessage MakeTelemetry()
    {
        TelemetrySnapshot t = _runtime.Telemetry.Snapshot();
        return new TelemetryMessage(
            t.Frames,
            t.AvgProcessingMicros, t.MaxProcessingMicros,
            t.AvgIntervalMs, t.MaxIntervalMs,
            _runtime.ReportsRejected,
            _runtime.Battery?.Percent, _runtime.Battery?.Charging ?? false);
    }
}