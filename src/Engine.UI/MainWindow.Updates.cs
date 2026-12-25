using Avalonia.Threading;

namespace Engine.UI;

public partial class MainWindow
{
    private UpdateInfo? _update;
    private bool _updating;

    private void InitUpdates()
    {
        VersionText.Text = $"Versión {Updater.CurrentText}";

        CheckUpdatesButton.Click += async (_, _) => await CheckForUpdatesAsync(manual: true);
        UpdateLaterButton.Click += (_, _) => UpdateBanner.IsVisible = false;
        UpdateNotesButton.Click += (_, _) => { if (_update is not null) Updater.OpenInBrowser(_update.PageUrl); };
        UpdateInstallButton.Click += async (_, _) => await InstallUpdateAsync();

        // Busca al abrir y luego cada 6 horas mientras el programa siga abierto.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        timer.Tick += async (_, _) => await CheckForUpdatesAsync(manual: false);
        timer.Start();

        _ = CheckForUpdatesAsync(manual: false);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_updating) return;

        CheckUpdatesButton.IsEnabled = false;
        try
        {
            UpdateInfo? update = await Updater.CheckAsync();
            if (update is null)
            {
                if (manual) MessageText.Text = "Ya tienes la última versión.";
                return;
            }

            _update = update;
            UpdateText.Text = $"Hay una versión nueva: {update.Version.ToString(3)} (tienes {Updater.CurrentText})";
            UpdateNotes.Text = update.Notes;
            UpdateBanner.IsVisible = true;
        }
        catch (Exception ex)
        {
            if (manual) MessageText.Text = $"No se pudo buscar actualizaciones: {ex.Message}";
        }
        finally
        {
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    private async Task InstallUpdateAsync()
    {
        if (_update is null || _updating) return;

        _updating = true;
        UpdateInstallButton.IsEnabled = false;
        UpdateProgress.Value = 0;
        UpdateProgress.IsVisible = true;
        try
        {
            var progress = new Progress<double>(p => UpdateProgress.Value = p);
            string installer = await Updater.DownloadAndVerifyAsync(_update, progress);

            UpdateText.Text = "Instalando la actualización… la aplicación se reiniciará sola.";
            Updater.LaunchInstaller(installer);
            ((App)Avalonia.Application.Current!).RequestExit();
        }
        catch (Exception ex)
        {
            MessageText.Text = $"No se pudo actualizar: {ex.Message}";
            UpdateInstallButton.IsEnabled = true;
            UpdateProgress.IsVisible = false;
            _updating = false;
        }
    }
}