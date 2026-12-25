using System.Diagnostics;
using Engine.Core.Devices;
using Engine.Core.Feedback;
using Engine.Core.Parsing;
using Engine.Core.State;
using HidSharp;

namespace Engine.Core.Input;

public delegate void ControllerStateHandler(in ControllerState state);

public sealed class HidInputReader(DiscoveredController controller)
{
    // Un mando encendido informa cientos de veces por segundo. Windows sigue mostrando los mandos
    // Bluetooth emparejados aunque estén apagados, así que el silencio significa "no está".
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(3);

    private readonly IReportParser _parser = ReportParserFactory.Create(controller.Kind, controller.Connection);
    private long _reportsRejected;

    // Se invocan EN el hilo de lectura: los manejadores deben ser rápidos.
    public event ControllerStateHandler? StateReceived;

    /// <summary>Llegó el primer informe válido: el mando está realmente encendido.</summary>
    public event Action? Connected;

    public FeedbackChannel Feedback { get; } =
        new(FeedbackReportFactory.Create(controller.Kind, controller.Connection));

    public long ReportsRejected => Volatile.Read(ref _reportsRejected);

    /// <summary>Termina con true si el mando llegó a responder, o false si nunca envió nada.</summary>
    public Task<bool> RunAsync(CancellationToken cancellationToken) =>
        Task.Factory.StartNew(
            () => ReadLoop(cancellationToken),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

    private bool ReadLoop(CancellationToken ct)
    {
        HidDevice device = controller.Device;
        if (!device.TryOpen(out HidStream stream))
            throw new IOException(
                $"No se pudo abrir {controller.Name}. ¿Otra app (DS4Windows, Steam, HidHide) lo tiene tomado?");

        Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;
        bool connected = false;

        using (stream)
        {
            stream.ReadTimeout = 250; // para poder revisar la cancelación aunque el mando no envíe nada
            stream.WriteTimeout = 500;
            EnableFullReports(stream);

            byte[] buffer = new byte[Math.Max(device.GetMaxInputReportLength(), 78)];
            long lastReport = Stopwatch.GetTimestamp();

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    int length;
                    try
                    {
                        length = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch (TimeoutException)
                    {
                        if (Stopwatch.GetElapsedTime(lastReport) > SilenceLimit) return connected;
                        continue;
                    }
                    catch (Exception ex) when (ex is IOException or ObjectDisposedException)
                    {
                        return connected;
                    }

                    if (length <= 0) continue;
                    long timestamp = Stopwatch.GetTimestamp();
                    lastReport = timestamp;

                    if (!_parser.TryParse(buffer.AsSpan(0, length), timestamp, out ControllerState state))
                    {
                        Interlocked.Increment(ref _reportsRejected);
                        continue;
                    }

                    if (!connected)
                    {
                        connected = true;
                        Feedback.Start(report => stream.Write(report));
                        Connected?.Invoke();
                    }
                    StateReceived?.Invoke(in state);
                }
                return connected;
            }
            finally
            {
                if (connected) Feedback.Stop();
            }
        }
    }

    /// <summary>
    /// Por Bluetooth, el mando arranca con informes reducidos (sin giroscopio). Leer su informe de
    /// calibración (0x05) es lo que lo pasa al modo completo.
    /// </summary>
    private void EnableFullReports(HidStream stream)
    {
        if (controller.Connection != ConnectionKind.Bluetooth) return;
        try
        {
            var feature = new byte[Math.Max(controller.Device.GetMaxFeatureReportLength(), 41)];
            feature[0] = 0x05;
            stream.GetFeature(feature);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            // Sin esto seguimos con botones y sticks, solo que sin giroscopio.
        }
    }
}
