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
[JsonDerivedType(typeof(ProfilesMessage), "profiles")]
[JsonDerivedType(typeof(ProfileCommandMessage), "profileCommand")]
[JsonDerivedType(typeof(TestRumbleMessage), "testRumble")]
public abstract record Message;

// Motor -> panel
public sealed record StatusMessage(
    string ControllerName, string ControllerKind, bool VirtualPadConnected,
    bool ControllerConnected = true, string? Detail = null) : Message;
public sealed record ConfigMessage(EngineConfig Config) : Message;
public sealed record TelemetryMessage(
    long Frames,
    double AvgProcessingMicros, double MaxProcessingMicros,
    double AvgIntervalMs, double MaxIntervalMs,
    long ReportsRejected,
    int? BatteryPercent = null, bool Charging = false) : Message;

/// <summary>Estado del mando. Buttons: un bit por botón, en el orden de ButtonNames.All.</summary>
public sealed record FrameState(
    float LeftX, float LeftY, float RightX, float RightY,
    float L2, float R2, uint Buttons);

public sealed record FrameMessage(FrameState Input, FrameState Output) : Message;
public sealed record ErrorMessage(string Text) : Message;

public sealed record ProfileSummary(string Name, List<string> Games);

/// <summary>Current: el que se está aplicando. Base: el elegido a mano, al que se vuelve al salir de un juego.</summary>
public sealed record ProfilesMessage(
    List<ProfileSummary> Profiles, string Current, string Base, bool AutoSwitch) : Message;

// Panel -> motor
/// <summary>Profile: perfil que se estaba editando. Evita guardar en otro si el motor acaba de cambiar de perfil.</summary>
public sealed record SetConfigMessage(EngineConfig Config, string? Profile = null) : Message;
public sealed record TestRumbleMessage : Message;

public enum ProfileAction { Select, Create, Rename, Delete, SetGames, SetAutoSwitch, Import }

public sealed record ProfileCommandMessage(
    ProfileAction Action, string Name,
    string? NewName = null, List<string>? Games = null, bool Enabled = false, EngineConfig? Config = null) : Message;

public static class PipeProtocol
{
    public const string PipeName = "ControllerEngine";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}