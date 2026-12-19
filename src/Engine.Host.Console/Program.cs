using System.Text;
using Engine.Contracts;
using Engine.Core.Configuration;
using Engine.Core.Devices;
using Engine.Core.Input;
using Engine.Core.Output;
using Engine.Core.Parsing;
using Engine.Core.Pipeline;
using Engine.Core.Runtime;
using Engine.Core.State;
using Engine.IPC;

Console.OutputEncoding = Encoding.UTF8;

bool swapTest = args.Contains("--swap");
int index = 0;
foreach (string arg in args) if (int.TryParse(arg, out int n)) index = n;

var controllers = ControllerDiscovery.FindSonyControllers();
if (controllers.Count == 0)
{
    Console.WriteLine("No se encontró ningún mando Sony por USB.");
    return 1;
}
for (int i = 0; i < controllers.Count; i++) Console.WriteLine($"[{i}] {controllers[i]}");
if (index < 0 || index >= controllers.Count) { Console.WriteLine("Índice inválido."); return 1; }

DiscoveredController chosen = controllers[index];
var reader = new HidInputReader(chosen.Device, ReportParserFactory.Create(chosen.Kind));

// ---- Configuración (se guarda en %AppData%\ControllerEngine\config.json) ----
EngineConfig config = ConfigStore.Load();
if (swapTest)
{
    config = config with
    {
        ButtonMap =
        [
            new ButtonMapConfig { Source = "Cross", Target = "Circle" },
            new ButtonMapConfig { Source = "Circle", Target = "Cross" },
        ],
    };
}

// ---- Mando virtual ----
IVirtualController? pad = null;
try
{
    pad = new Xbox360VirtualController();
    pad.Connect();
    Console.WriteLine("\nMando virtual Xbox 360 conectado.");
}
catch (Exception ex)
{
    pad?.Dispose();
    pad = null;
    Console.WriteLine($"\nAVISO: no se pudo crear el mando virtual ({ex.Message}).");
    Console.WriteLine("¿Está instalado ViGEmBus? Sigo solo con la lectura.");
}

// ---- Runtime + IPC ----
var runtime = new ControllerRuntime(reader, config, pad);
runtime.ConfigChanged += cfg => ConfigStore.Save(cfg);

var ipc = new EngineIpcServer(runtime, new StatusMessage(chosen.Name, chosen.Kind.ToString(), pad is not null));
Console.WriteLine($"Canal para el panel listo: pipe '{PipeProtocol.PipeName}'.");

var gate = new object();
ControllerState lastIn = default, lastOut = default;
runtime.FrameProcessed += (in ControllerState rawIn, in ControllerState processedOut) =>
{
    lock (gate) { lastIn = rawIn; lastOut = processedOut; }
};
reader.Disconnected += () => Console.WriteLine("\nMando desconectado.");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

Console.WriteLine($"\nProcesando {chosen.Name}... (Ctrl+C para salir)\n");
for (int i = 0; i < 4; i++) Console.WriteLine();
int top = Console.CursorTop - 4;

Task readTask = runtime.RunAsync(cts.Token);
Task ipcTask = ipc.RunAsync(cts.Token);
int exitCode = 0;

try
{
    while (!readTask.IsCompleted)
    {
        await Task.Delay(100);

        ControllerState input, output;
        lock (gate) { input = lastIn; output = lastOut; }
        TelemetrySnapshot t = runtime.Telemetry.Snapshot();
        int width = Math.Max(20, Console.WindowWidth - 1);

        Console.SetCursorPosition(0, top);
        Console.WriteLine(Fit(Sticks("Entrada", input), width));
        Console.WriteLine(Fit(Sticks("Salida ", output), width));
        Console.WriteLine(Fit($"Botones: {output.Buttons}", width));
        Console.Write(Fit(
            $"Tiempos: proceso {t.AvgProcessingMicros,5:F1} µs (máx {t.MaxProcessingMicros,6:F1}) | " +
            $"intervalo {t.AvgIntervalMs,5:F2} ms (máx {t.MaxIntervalMs,6:F2}) | rech {runtime.ReportsRejected}", width));
    }

    await readTask;
}
catch (IOException ex)
{
    Console.Error.WriteLine($"\n{ex.Message}");
    exitCode = 1;
}
finally
{
    cts.Cancel();      // detiene también el canal del panel
    await ipcTask;
    pad?.Dispose();    // desconecta el mando virtual
}

Console.WriteLine("\nListo.");
return exitCode;

static string Sticks(string label, ControllerState s) =>
    $"{label}: LS({s.LeftX,5:F2},{s.LeftY,5:F2}) RS({s.RightX,5:F2},{s.RightY,5:F2}) L2 {s.L2:F2} R2 {s.R2:F2}";

static string Fit(string text, int width) =>
    text.Length > width ? text[..width] : text.PadRight(width);