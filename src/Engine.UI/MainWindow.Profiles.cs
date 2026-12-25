using System.Diagnostics;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Engine.Contracts;

namespace Engine.UI;

// Selector de perfil y página "Perfiles y juegos".
public partial class MainWindow
{
    private const int MaxImportBytes = 1024 * 1024;
    private static readonly FilePickerFileType ProfileFile = new("Perfil de ControllerEngine") { Patterns = ["*.json"] };

    private string? _currentProfile;
    private ProfilesMessage? _profiles;
    private bool _loadingProfiles;
    private bool _confirmDelete;

    private void InitProfilePage()
    {
        ProfileCombo.SelectionChanged += (_, _) =>
        {
            if (!_loadingProfiles && ProfileCombo.SelectedItem is string name) Command(ProfileAction.Select, name);
        };
        ProfileCreateButton.Click += (_, _) =>
        {
            Command(ProfileAction.Create, ProfileNameBox.Text ?? "");
            ProfileNameBox.Text = "";
        };
        ProfileRenameButton.Click += (_, _) =>
        {
            if (_currentProfile is null) return;
            Command(ProfileAction.Rename, _currentProfile, newName: ProfileNameBox.Text);
            ProfileNameBox.Text = "";
        };
        ProfileDeleteButton.Click += (_, _) =>
        {
            if (_currentProfile is null) return;
            if (!_confirmDelete)
            {
                SetDeleteConfirmation(true);
                return;
            }
            SetDeleteConfirmation(false);
            Command(ProfileAction.Delete, _currentProfile);
        };
        ProfileExportButton.Click += async (_, _) => await ExportProfileAsync();
        ProfileImportButton.Click += async (_, _) => await ImportProfileAsync();

        AutoSwitchCheck.IsCheckedChanged += (_, _) =>
        {
            if (!_loadingProfiles) Command(ProfileAction.SetAutoSwitch, "", enabled: AutoSwitchCheck.IsChecked == true);
        };
        GameCombo.DropDownOpened += (_, _) => RefreshOpenPrograms();
        GameAddButton.Click += (_, _) =>
        {
            if (GameCombo.SelectedItem is OpenProgram program) SetGames([.. CurrentGames(), program.Process]);
        };
    }

    private void SetDeleteConfirmation(bool asking)
    {
        _confirmDelete = asking;
        ProfileDeleteButton.Content = asking ? "¿Seguro? Pulsa otra vez" : "Eliminar el actual";
    }

    private void OnProfiles(ProfilesMessage p)
    {
        if (p.Current != _currentProfile)
        {
            // Si había un cambio a punto de enviarse, se guarda en el perfil donde se hizo.
            if (_sendTimer.IsEnabled)
            {
                _sendTimer.Stop();
                if (p.Profiles.Any(x => x.Name == _currentProfile)) SendConfig();
            }
            StopMeasuring(); // el resultado mezclaría dos perfiles
            _loadOnNextConfig = true;
            _currentProfile = p.Current;
        }
        _profiles = p;
        SetDeleteConfirmation(false);

        _loadingProfiles = true;
        ProfileCombo.ItemsSource = p.Profiles.Select(x => x.Name).ToList();
        ProfileCombo.SelectedItem = p.Current;
        AutoSwitchCheck.IsChecked = p.AutoSwitch;
        _loadingProfiles = false;

        ProfileDeleteButton.IsEnabled = p.Profiles.Count > 1;
        ProfileTitle.Text = p.Current == p.Base
            ? $"Perfil actual: {p.Current}"
            : $"Perfil actual: {p.Current} (por el juego abierto; al salir vuelve «{p.Base}»)";
        ShowGames();
    }

    private void Command(
        ProfileAction action, string name, string? newName = null, List<string>? games = null,
        bool enabled = false, EngineConfig? config = null)
    {
        // Lo último que se tocó debe quedar guardado antes de copiar o cambiar de perfil.
        if (_sendTimer.IsEnabled) { _sendTimer.Stop(); SendConfig(); }
        MessageText.Text = "";
        _ = _client.SendAsync(new ProfileCommandMessage(action, name, newName, games, enabled, config));
    }

    // ---------- Juegos ----------

    private sealed record OpenProgram(string Process, string Title)
    {
        public override string ToString() => $"{Title}  ({Process})";
    }

    private List<string> CurrentGames() =>
        _profiles?.Profiles.FirstOrDefault(p => p.Name == _currentProfile)?.Games ?? [];

    private void SetGames(List<string> games)
    {
        if (_currentProfile is not null) Command(ProfileAction.SetGames, _currentProfile, games: games);
    }

    private void ShowGames()
    {
        List<string> games = CurrentGames();
        GamesTitle.Text = games.Count == 0
            ? $"El perfil «{_currentProfile}» no tiene juegos. Abre el juego, elígelo en la lista y agrégalo."
            : $"Juegos que activan «{_currentProfile}» (pulsa uno para quitarlo):";

        GamesPanel.Children.Clear();
        foreach (string game in games)
        {
            var chip = new Button { Content = $"{game}  ✕", Margin = new Avalonia.Thickness(0, 0, 8, 8) };
            chip.Click += (_, _) => SetGames(CurrentGames().Where(g => g != game).ToList());
            GamesPanel.Children.Add(chip);
        }
    }

    private void RefreshOpenPrograms()
    {
        var programs = new List<OpenProgram>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id != Environment.ProcessId && process.MainWindowTitle is { Length: > 0 } title)
                        programs.Add(new OpenProgram(process.ProcessName, title.Length > 40 ? title[..40] + "…" : title));
                }
                catch (InvalidOperationException) { /* se cerró mientras lo mirábamos */ }
            }
        }

        var selected = GameCombo.SelectedItem as OpenProgram;
        GameCombo.ItemsSource = programs.DistinctBy(p => p.Process).OrderBy(p => p.Title).ToList();
        GameCombo.SelectedItem = selected;
    }

    // ---------- Compartir perfiles ----------

    private async Task ExportProfileAsync()
    {
        if (_currentProfile is null) return;
        try
        {
            using IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Exportar perfil",
                SuggestedFileName = _currentProfile,
                DefaultExtension = "json",
                FileTypeChoices = [ProfileFile],
            });
            if (file is null) return;

            await using Stream stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            await JsonSerializer.SerializeAsync(
                stream, new ProfileConfig { Name = _currentProfile, Config = _config }, PipeProtocol.Json);
            MessageText.Text = "Perfil exportado.";
        }
        catch (Exception ex) { MessageText.Text = $"No se pudo exportar: {ex.Message}"; }
    }

    private async Task ImportProfileAsync()
    {
        try
        {
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Importar perfil",
                FileTypeFilter = [ProfileFile],
            });
            if (files.Count == 0) return;

            await using Stream stream = await files[0].OpenReadAsync();
            if (stream.Length > MaxImportBytes) throw new InvalidDataException("El archivo es demasiado grande.");
            ProfileConfig? profile = await JsonSerializer.DeserializeAsync<ProfileConfig>(stream, PipeProtocol.Json);
            if (profile?.Config is null) throw new InvalidDataException("El archivo no contiene un perfil.");

            Command(ProfileAction.Import, profile.Name, config: profile.Config);
        }
        catch (Exception ex) { MessageText.Text = $"No se pudo importar: {ex.Message}"; }
    }
}
