using System.Text;
using Engine.Core.Pipeline;
using Engine.Core.State;
using Engine.IPC;

// El mismo motor que usa la aplicación, pero mostrando los datos en la consola. Sirve para depurar.
Console.OutputEncoding = Encoding.UTF8;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

var service = new EngineService();
service.StatusChanged += s => Console.WriteLine(s.ControllerConnected
    ? $"\nConectado: {s.ControllerName} ({s.ControllerKind}). Mando virtual: {(s.VirtualPadConnected ? "sí" : "no")}"
    : $"\n{s.Detail}");
service.Start();

var gate = new object();
ControllerState lastIn = default, lastOut = default;
service.Runtime!.FrameProcessed += (in ControllerState input, in ControllerState output) =>
{
    lock (gate) { lastIn = input; lastOut = output; }
};

Console.WriteLine("Motor en marcha (Ctrl+C para salir).");
try
{
    while (true)
    {
        await Task.Delay(250, cts.Token);

        ControllerState i, o;
        lock (gate) { i = lastIn; o = lastOut; }
        if (i.Timestamp == 0) continue; // todavía no hay mando

        TelemetrySnapshot t = service.Runtime.Telemetry.Snapshot();
        string gyro = i.Motion is { } m ? $"giro({m.PitchDps,6:F1},{m.YawDps,6:F1})" : "sin giro";
        string battery = service.Runtime.Battery is { } b ? $"{b.Percent}%{(b.Charging ? "+" : "")}" : "?";
        Console.WriteLine(
            $"LS({i.LeftX,5:F2},{i.LeftY,5:F2})→({o.LeftX,5:F2},{o.LeftY,5:F2}) " +
            $"RS({i.RightX,5:F2},{i.RightY,5:F2})→({o.RightX,5:F2},{o.RightY,5:F2}) " +
            $"{gyro} bat {battery} | {t.AvgProcessingMicros:F0} µs, {t.AvgIntervalMs:F2} ms, " +
            $"rech {service.Runtime.ReportsRejected} | {o.Buttons}");
    }
}
catch (OperationCanceledException) { }

await service.StopAsync();
Console.WriteLine("Listo.");
