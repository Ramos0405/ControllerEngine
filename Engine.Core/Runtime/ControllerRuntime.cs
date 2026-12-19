using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.Input;
using Engine.Core.Output;
using Engine.Core.Pipeline;
using Engine.Core.State;

namespace Engine.Core.Runtime;

public delegate void FrameHandler(in ControllerState input, in ControllerState output);

/// <summary>Pipeline + salida virtual + configuración. Los mandos van y vienen en "sesiones".</summary>
public sealed class ControllerRuntime
{
    private readonly IVirtualController? _output;
    private volatile ProcessingPipeline _pipeline;
    private volatile EngineConfig _config;
    private volatile HidInputReader? _reader;

    public PipelineTelemetry Telemetry { get; } = new();
    public EngineConfig Config => _config;
    public long ReportsRejected => _reader?.ReportsRejected ?? 0;

    public event FrameHandler? FrameProcessed;
    public event Action<EngineConfig>? ConfigChanged;

    /// <summary>Lanza ArgumentException si la configuración inicial no es válida.</summary>
    public ControllerRuntime(EngineConfig config, IVirtualController? output)
    {
        _output = output;
        _config = config;
        _pipeline = PipelineFactory.Build(config);
    }

    /// <summary>Cambia la configuración en caliente. Si es inválida lanza ArgumentException y no cambia nada.</summary>
    public void ApplyConfig(EngineConfig config)
    {
        ProcessingPipeline next = PipelineFactory.Build(config);
        _pipeline = next;
        _config = config;
        ConfigChanged?.Invoke(config);
    }

    /// <summary>Lee un mando hasta que se desconecta o se cancela.</summary>
    public async Task RunSessionAsync(HidInputReader reader, CancellationToken cancellationToken)
    {
        Telemetry.BeginSession();
        reader.StateReceived += OnState;
        _reader = reader;
        try
        {
            await reader.RunAsync(cancellationToken);
        }
        finally
        {
            _reader = null;
            reader.StateReceived -= OnState;
        }
    }

    private void OnState(in ControllerState input)
    {
        long start = Stopwatch.GetTimestamp();
        ControllerState processed = _pipeline.Process(in input);
        _output?.Submit(in processed);
        Telemetry.Record(input.Timestamp, start, Stopwatch.GetTimestamp());

        FrameProcessed?.Invoke(in input, in processed);
    }
}