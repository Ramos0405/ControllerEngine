using System.Diagnostics;
using System.Globalization;
using Engine.Contracts;
using Engine.Core.Calibration;
using Engine.Core.Feedback;
using Engine.Core.Input;
using Engine.Core.Output;
using Engine.Core.Pipeline;
using Engine.Core.State;

namespace Engine.Core.Runtime;

public delegate void FrameHandler(in ControllerState input, in ControllerState output);

/// <summary>Pipeline + salida virtual + configuración. Los mandos van y vienen en "sesiones".</summary>
public sealed class ControllerRuntime
{
    private const int LowBatteryPercent = 15;

    private readonly IVirtualController? _output;
    private readonly GyroCalibrator _calibrator = new();
    private readonly object _feedbackGate = new();
    private volatile ProcessingPipeline _pipeline;
    private volatile EngineConfig _config;
    private volatile HidInputReader? _reader;
    private PollingTest? _pollingTest;
    private byte _largeMotor, _smallMotor;
    private bool _batteryLow;
    private int _battery = -1; // porcentaje, +1000 si está cargando, -1 si no se sabe

    public PipelineTelemetry Telemetry { get; } = new();
    public EngineConfig Config => _config;
    public long ReportsRejected => _reader?.ReportsRejected ?? 0;

    public BatteryState? Battery =>
        Volatile.Read(ref _battery) is var b && b < 0 ? null : new BatteryState(b % 1000, b >= 1000);

    public event FrameHandler? FrameProcessed;

    /// <summary>Lanza ArgumentException si la configuración inicial no es válida.</summary>
    public ControllerRuntime(EngineConfig config, IVirtualController? output)
    {
        Validate(config);
        _pipeline = PipelineFactory.Build(config);
        _config = config;
        _output = output;
        if (output is not null) output.RumbleRequested += SetRumble;
    }

    /// <summary>Lanza ArgumentException si la configuración no se puede usar.</summary>
    public static void Validate(EngineConfig config)
    {
        try { ValidateValues(config); }
        catch (NullReferenceException)
        {
            // El JSON puede traer "null" en cualquier sección, aunque los tipos digan que no.
            throw new ArgumentException("La configuración está incompleta o dañada.");
        }
    }

    private static void ValidateValues(EngineConfig config)
    {
        PipelineFactory.Build(config);
        if (!TryParseColor(config.Feedback.LightColor, out _))
            throw new ArgumentException($"Color inválido: '{config.Feedback.LightColor}'. Usa el formato #RRGGBB.");
        if (!(config.Feedback.RumbleStrength is >= 0f and <= 1f))
            throw new ArgumentException("La fuerza de la vibración debe estar entre 0 y 1.");
        foreach (TriggerEffectConfig e in new[] { config.LeftTrigger.Effect, config.RightTrigger.Effect })
            if (!Enum.IsDefined(e.Kind) || !(e.Start is >= 0f and <= 1f) || !(e.Strength is >= 0f and <= 1f))
                throw new ArgumentException("Efecto de gatillo inválido.");
    }

    /// <summary>Cambia la configuración en caliente. Si es inválida lanza ArgumentException y no cambia nada.</summary>
    public void ApplyConfig(EngineConfig config)
    {
        Validate(config);
        _pipeline = PipelineFactory.Build(config);
        _config = config;
        PushFeedback();
    }

    /// <summary>Lee un mando hasta que se desconecta o se cancela. Devuelve false si nunca respondió.</summary>
    public async Task<bool> RunSessionAsync(HidInputReader reader, CancellationToken cancellationToken)
    {
        Telemetry.BeginSession();
        reader.StateReceived += OnState;
        _reader = reader;
        PushFeedback();
        try
        {
            return await reader.RunAsync(cancellationToken);
        }
        finally
        {
            _reader = null;
            _batteryLow = false;
            Volatile.Write(ref _battery, -1);
            reader.StateReceived -= OnState;
        }
    }

    public void SetRumble(byte large, byte small)
    {
        lock (_feedbackGate) { _largeMotor = large; _smallMotor = small; }
        PushFeedback();
    }

    /// <summary>Mide la frecuencia del mando conectado. Devuelve null si no llegan datos a tiempo.</summary>
    public async Task<PollingResult?> MeasurePollingAsync(CancellationToken ct, double seconds = PollingTest.DefaultSeconds)
    {
        var test = new PollingTest(seconds);
        _pollingTest = test;
        try { return await test.Completed.WaitAsync(TimeSpan.FromSeconds(seconds + 3), ct); }
        catch (TimeoutException) { return null; }
        finally { Interlocked.CompareExchange(ref _pollingTest, null, test); }
    }

    private void OnState(in ControllerState input)
    {
        Volatile.Read(ref _pollingTest)?.Add(in input);
        long start = Stopwatch.GetTimestamp();
        ControllerState calibrated = _calibrator.Process(in input);
        ControllerState processed = _pipeline.Process(in calibrated);
        _output?.Submit(in processed);
        Telemetry.Record(input.Timestamp, start, Stopwatch.GetTimestamp());

        TrackBattery(input.Battery);
        FrameProcessed?.Invoke(in input, in processed);
    }

    private void TrackBattery(BatteryState? battery)
    {
        if (battery is not { } b) return;
        Volatile.Write(ref _battery, b.Percent + (b.Charging ? 1000 : 0));

        bool low = !b.Charging && b.Percent <= LowBatteryPercent;
        if (low == _batteryLow) return;
        _batteryLow = low;
        PushFeedback();
    }

    private void PushFeedback()
    {
        // Todo dentro del candado: si no, un cambio viejo podría pisar a uno nuevo (motores que no paran).
        lock (_feedbackGate)
        {
            if (_reader is { } reader)
                reader.Feedback.Update(BuildFeedback(_config, _largeMotor, _smallMotor, _batteryLow));
        }
    }

    public static FeedbackState BuildFeedback(EngineConfig config, byte large, byte small, bool batteryLow)
    {
        FeedbackConfig f = config.Feedback;
        float strength = f.RumbleEnabled ? f.RumbleStrength : 0f;
        TryParseColor(f.LightColor, out (byte R, byte G, byte B) color);
        if (batteryLow && f.LowBatteryWarning) color = (255, 0, 0);

        return new FeedbackState(
            (byte)MathF.Round(large * strength), (byte)MathF.Round(small * strength),
            color.R, color.G, color.B,
            Effect(config.LeftTrigger.Effect), Effect(config.RightTrigger.Effect));
    }

    private static TriggerEffect Effect(TriggerEffectConfig e) => new(e.Kind, e.Start, e.Strength);

    private static bool TryParseColor(string? text, out (byte R, byte G, byte B) color)
    {
        color = default;
        if (text is not { Length: 7 } || text[0] != '#'
            || !uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
            return false;
        color = ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }
}
