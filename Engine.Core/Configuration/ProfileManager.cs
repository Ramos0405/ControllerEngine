using Engine.Contracts;
using Engine.Core.Runtime;

namespace Engine.Core.Configuration;

/// <summary>
/// Dueño de los perfiles. "Base" es el que elige el usuario; "Current" es el que se aplica, que puede
/// ser otro mientras haya un juego asociado en primer plano.
/// </summary>
public sealed class ProfileManager
{
    private const int MaxNameLength = 40;
    private const string SaveFailed = "Se aplicó, pero no se pudo guardar en el disco.";

    private readonly object _gate = new();
    private readonly ControllerRuntime _runtime;
    private readonly Func<ProfilesConfig, bool> _save;
    private ProfilesConfig _data;
    private string _current;
    private string? _foreground;

    /// <summary>Cambió la lista, el perfil aplicado o el elegido (no se dispara al editar valores).</summary>
    public event Action? Changed;

    public ProfileManager(ControllerRuntime runtime, ProfilesConfig data, Func<ProfilesConfig, bool> save)
    {
        _runtime = runtime;
        _data = data;
        _save = save;
        _current = data.Active;
    }

    public ProfilesMessage Describe()
    {
        lock (_gate)
            return new ProfilesMessage(
                _data.Profiles.Select(p => new ProfileSummary(p.Name, p.Games)).ToList(),
                _current, _data.Active, _data.AutoSwitch);
    }

    /// <summary>Guarda los ajustes en un perfil (por defecto, el que se está aplicando). Lanza ArgumentException si no sirven.</summary>
    public void SaveConfig(EngineConfig config, string? profile)
    {
        ControllerRuntime.Validate(config);
        lock (_gate)
        {
            string name = profile ?? _current;
            Replace(name, Find(name) with { Config = config });
            if (name == _current) _runtime.ApplyConfig(config);
            if (!_save(_data)) throw new ArgumentException(SaveFailed);
        }
    }

    public void Execute(ProfileCommandMessage c)
    {
        bool saved;
        lock (_gate)
        {
            switch (c.Action)
            {
                case ProfileAction.Select:
                    _data = _data with { Active = Find(c.Name).Name };
                    // Elegir a mano manda sobre el juego abierto, hasta que cambies de ventana a otro juego.
                    Activate(_data.Active);
                    break;

                case ProfileAction.Create:
                case ProfileAction.Import:
                    EngineConfig config = c.Config ?? Find(_current).Config;
                    ControllerRuntime.Validate(config);
                    string name = c.Action == ProfileAction.Import ? FreeName(CleanName(c.Name)) : NewName(c.Name);
                    _data = _data with
                    {
                        Active = name,
                        Profiles = [.. _data.Profiles, new ProfileConfig { Name = name, Config = config }],
                    };
                    Activate(name);
                    break;

                case ProfileAction.Rename:
                    ProfileConfig old = Find(c.Name);
                    string renamed = NewName(c.NewName, except: old.Name);
                    Replace(old.Name, old with { Name = renamed });
                    if (_data.Active == old.Name) _data = _data with { Active = renamed };
                    if (_current == old.Name) _current = renamed;
                    break;

                case ProfileAction.Delete:
                    if (_data.Profiles.Count == 1) throw new ArgumentException("Debe quedar al menos un perfil.");
                    string gone = Find(c.Name).Name;
                    _data = _data with { Profiles = _data.Profiles.Where(p => p.Name != gone).ToList() };
                    if (_data.Active == gone) _data = _data with { Active = _data.Profiles[0].Name };
                    if (_current == gone) Activate(_data.Active);
                    break;

                case ProfileAction.SetGames:
                    List<string> games = (c.Games ?? [])
                        .Select(NormalizeGame).Where(g => g.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    // Un juego pertenece a un solo perfil: se quita de los demás.
                    string owner = Find(c.Name).Name;
                    _data = _data with
                    {
                        Profiles = _data.Profiles.Select(p => p with
                        {
                            Games = p.Name == owner ? games : p.Games.Except(games, StringComparer.OrdinalIgnoreCase).ToList(),
                        }).ToList(),
                    };
                    break;

                case ProfileAction.SetAutoSwitch:
                    _data = _data with { AutoSwitch = c.Enabled };
                    if (!c.Enabled) Activate(_data.Active);
                    _foreground = null; // para volver a evaluar la ventana actual
                    break;

                default:
                    throw new ArgumentException("Acción de perfil desconocida.");
            }
            saved = _save(_data);
        }
        Changed?.Invoke(); // el panel debe enterarse aunque el disco falle
        if (!saved) throw new ArgumentException(SaveFailed);
    }

    /// <summary>Avisa qué programa está en primer plano (nombre del proceso).</summary>
    public void OnForegroundChanged(string process)
    {
        lock (_gate)
        {
            process = NormalizeGame(process);
            if (!_data.AutoSwitch || process.Equals(_foreground, StringComparison.OrdinalIgnoreCase)) return;
            _foreground = process;

            string wanted = _data.Profiles
                .FirstOrDefault(p => p.Games.Contains(process, StringComparer.OrdinalIgnoreCase))?.Name ?? _data.Active;
            if (wanted == _current) return;
            Activate(wanted);
        }
        Changed?.Invoke();
    }

    private void Activate(string name)
    {
        _runtime.ApplyConfig(Find(name).Config);
        _current = name;
    }

    private ProfileConfig Find(string? name) =>
        _data.Profiles.FirstOrDefault(p => p.Name == name)
        ?? throw new ArgumentException($"No existe el perfil «{name}».");

    private void Replace(string name, ProfileConfig value) =>
        _data = _data with { Profiles = _data.Profiles.Select(p => p.Name == name ? value : p).ToList() };

    private bool Exists(string name) =>
        _data.Profiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static string CleanName(string? name)
    {
        name = name?.Trim() ?? "";
        if (name.Length == 0) throw new ArgumentException("Escribe un nombre para el perfil.");
        return name.Length > MaxNameLength ? name[..MaxNameLength].TrimEnd() : name;
    }

    private string NewName(string? name, string? except = null)
    {
        name = CleanName(name);
        if (Exists(name) && !name.Equals(except, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Ya existe un perfil llamado «{name}».");
        return name;
    }

    private string FreeName(string name)
    {
        string candidate = name;
        for (int i = 2; Exists(candidate); i++) candidate = $"{name} ({i})";
        return candidate;
    }

    private static string NormalizeGame(string? game)
    {
        game = game?.Trim() ?? "";
        return game.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? game[..^4] : game;
    }
}
