namespace Engine.Contracts;

public sealed record ProfileConfig
{
    public string Name { get; init; } = ProfilesConfig.DefaultName;

    /// <summary>Ejecutables que activan este perfil, sin ".exe" (por ejemplo "FortniteClient-Win64-Shipping").</summary>
    public List<string> Games { get; init; } = [];
    public EngineConfig Config { get; init; } = new();
}

/// <summary>Contenido de profiles.json.</summary>
public sealed record ProfilesConfig
{
    public const string DefaultName = "Predeterminado";

    public string Active { get; init; } = DefaultName;
    public bool AutoSwitch { get; init; } = true;
    public List<ProfileConfig> Profiles { get; init; } = [new()];
}
