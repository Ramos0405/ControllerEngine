using System.Text.Json;
using Engine.Contracts;
using Engine.Core.Runtime;

namespace Engine.Core.Configuration;

/// <summary>Guarda los perfiles en %AppData%\ControllerEngine\profiles.json.</summary>
public static class ConfigStore
{
    private static readonly JsonSerializerOptions FileOptions = new(PipeProtocol.Json) { WriteIndented = true };

    /// <summary>La variable CONTROLLERENGINE_DATA permite usar otra carpeta (pruebas, versión portátil).</summary>
    public static string DefaultFolder =>
        Environment.GetEnvironmentVariable("CONTROLLERENGINE_DATA") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControllerEngine");

    public static ProfilesConfig Load(string? folder = null)
    {
        folder ??= DefaultFolder;
        string path = Path.Combine(folder, "profiles.json");

        if (File.Exists(path))
        {
            if (Read<ProfilesConfig>(path) is { } stored && Sanitize(stored) is { } valid) return valid;

            // No se puede usar: se aparta en vez de sobrescribirlo, por si se quiere rescatar a mano.
            try { File.Copy(path, path + ".bad", overwrite: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        // Versiones anteriores guardaban una sola configuración en config.json.
        if (Read<EngineConfig>(Path.Combine(folder, "config.json")) is { } old && IsValid(old))
            return new ProfilesConfig { Profiles = [new ProfileConfig { Config = old }] };

        return new ProfilesConfig();
    }

    public static bool Save(ProfilesConfig profiles, string? folder = null)
    {
        folder ??= DefaultFolder;
        string path = Path.Combine(folder, "profiles.json");
        try
        {
            Directory.CreateDirectory(folder);
            // Primero a un archivo temporal: un corte de luz a mitad de escritura no deja el original a medias.
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(profiles, FileOptions));
            File.Move(path + ".tmp", path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static T? Read<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), FileOptions) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>Quita perfiles dañados o repetidos. Devuelve null si no queda ninguno.</summary>
    private static ProfilesConfig? Sanitize(ProfilesConfig p)
    {
        List<ProfileConfig> good = (p.Profiles ?? [])
            .Where(x => x is { Config: not null } && !string.IsNullOrWhiteSpace(x.Name) && IsValid(x.Config))
            .Select(x => x with { Games = x.Games ?? [] })
            .DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (good.Count == 0) return null;

        string active = good.Any(x => x.Name == p.Active) ? p.Active : good[0].Name;
        return p with { Profiles = good, Active = active };
    }

    private static bool IsValid(EngineConfig config)
    {
        try { ControllerRuntime.Validate(config); return true; }
        catch (Exception ex) when (ex is ArgumentException or NullReferenceException) { return false; }
    }
}
