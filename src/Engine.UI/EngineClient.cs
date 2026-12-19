using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Engine.Contracts;

namespace Engine.UI;

public sealed class EngineClient
{
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile StreamWriter? _writer;

    /// <summary>Se dispara en un hilo de fondo: la ventana debe pasar al hilo de la interfaz.</summary>
    public event Action<bool>? ConnectionChanged;
    public event Action<Message>? MessageReceived;

    public void Start() => _ = Task.Run(() => RunAsync(_cts.Token));

    public void Stop() => _cts.Cancel();

    public async Task SendAsync(Message message)
    {
        StreamWriter? writer = _writer;
        if (writer is null) return;

        string line = JsonSerializer.Serialize(message, PipeProtocol.Json);
        await _writeLock.WaitAsync();
        try { await writer.WriteLineAsync(line); }
        catch (IOException) { /* se reconectará solo */ }
        finally { _writeLock.Release(); }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            bool connected = false;
            try
            {
                using var pipe = new NamedPipeClientStream(
                    ".", PipeProtocol.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                await pipe.ConnectAsync(1000, ct);

                using var reader = new StreamReader(pipe, Encoding.UTF8);
                _writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                connected = true;
                ConnectionChanged?.Invoke(true);

                while (await reader.ReadLineAsync(ct) is { } line)
                {
                    Message? message = TryParse(line);
                    if (message is not null) MessageReceived?.Invoke(message);
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) when (ex is IOException or TimeoutException) { }
            finally
            {
                _writer = null;
                if (connected) ConnectionChanged?.Invoke(false);
            }

            try { await Task.Delay(1000, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private static Message? TryParse(string line)
    {
        try { return JsonSerializer.Deserialize<Message>(line, PipeProtocol.Json); }
        catch (JsonException) { return null; }
    }
}