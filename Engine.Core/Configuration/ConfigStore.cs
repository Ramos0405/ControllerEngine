using System.Text.Json;
using Engine.Contracts;
using Engine.Core.Pipeline;

namespace Engine.Core.Configuration;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions FileOptions = new(PipeProtocol.Json) { WriteIndented = true };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ControllerEngine", "config.json");

    public static EngineConfig Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (File.Exists(path))
            {
                EngineConfig? config = JsonSerializer.Deserialize<EngineConfig>(File.ReadAllText(path), FileOptions);
                if (config is not null)
                {
                    PipelineFactory.Build(config); // si es inválida, lanza y usamos la de fábrica
                    return config;
                }
            }
        }
        catch (Exception)
        {
            // Archivo ilegible o inválido: seguimos con la configuración por defecto.
        }
        return new EngineConfig();
    }

    public static bool Save(EngineConfig config, string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(config, FileOptions));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}