using System.Diagnostics;
using Engine.Core.Parsing;
using Engine.Core.State;
using HidSharp;

namespace Engine.Core.Input;

public delegate void ControllerStateHandler(in ControllerState state);
public delegate void RawReportHandler(ReadOnlySpan<byte> report);

public sealed class HidInputReader(HidDevice device, IReportParser parser)
{
    private long _reportsRead;
    private long _reportsRejected;

    // Se invocan EN el hilo de lectura: los manejadores deben ser rápidos.
    public event ControllerStateHandler? StateReceived;
    public event RawReportHandler? RawReportReceived;
    public event Action? Disconnected;

    public long ReportsRead => Volatile.Read(ref _reportsRead);
    public long ReportsRejected => Volatile.Read(ref _reportsRejected);

    public Task RunAsync(CancellationToken cancellationToken) =>
        Task.Factory.StartNew(
            () => ReadLoop(cancellationToken),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

    private void ReadLoop(CancellationToken ct)
    {
        if (!device.TryOpen(out HidStream stream))
            throw new IOException(
                $"No se pudo abrir {device.DevicePath}. ¿Otra app (DS4Windows, Steam, HidHide) lo tiene tomado?");

        Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;

        using (stream)
        {
            stream.ReadTimeout = 250; // para poder revisar la cancelación aunque el mando no envíe nada
            byte[] buffer = new byte[Math.Max(device.GetMaxInputReportLength(), 64)];

            while (!ct.IsCancellationRequested)
            {
                int length;
                try
                {
                    length = stream.Read(buffer, 0, buffer.Length);
                }
                catch (TimeoutException)
                {
                    continue;
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException)
                {
                    Disconnected?.Invoke();
                    return;
                }

                if (length <= 0) continue;
                long timestamp = Stopwatch.GetTimestamp();
                ReadOnlySpan<byte> report = buffer.AsSpan(0, length);

                RawReportReceived?.Invoke(report);

                if (parser.TryParse(report, timestamp, out ControllerState state))
                {
                    Interlocked.Increment(ref _reportsRead);
                    StateReceived?.Invoke(in state);
                }
                else
                {
                    Interlocked.Increment(ref _reportsRejected);
                }
            }
        }
    }
}