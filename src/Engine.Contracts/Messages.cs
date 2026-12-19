using System.Text.Json;
using System.Text.Json.Serialization;

namespace Engine.Contracts;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(StatusMessage), "status")]
[JsonDerivedType(typeof(ConfigMessage), "config")]
[JsonDerivedType(typeof(SetConfigMessage), "setConfig")]
[JsonDerivedType(typeof(TelemetryMessage), "telemetry")]
[JsonDerivedType(typeof(ErrorMessage), "error")]
[JsonDerivedType(typeof(FrameMessage), "frame")]
public abstract record Message;

// Motor -> panel
public sealed record StatusMessage(
    string ControllerName, string ControllerKind, bool VirtualPadConnected,
    bool ControllerConnected = true, string? Detail = null) : Message;public sealed record ConfigMessage(EngineConfig Config) : Message;
public sealed record TelemetryMessage(
    long Frames,
    double AvgProcessingMicros, double MaxProcessingMicros,
    double AvgIntervalMs, double MaxIntervalMs,
    long ReportsRejected) : Message;
    /// <summary>Estado del mando. Buttons: un bit por botón, en el orden de ButtonNames.All.</summary>
public sealed record FrameState(
    float LeftX, float LeftY, float RightX, float RightY,
    float L2, float R2, uint Buttons);

public sealed record FrameMessage(FrameState Input, FrameState Output) : Message;
public sealed record ErrorMessage(string Text) : Message;

// Panel -> motor
public sealed record SetConfigMessage(EngineConfig Config) : Message;

public static class PipeProtocol
{
    public const string PipeName = "ControllerEngine";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}