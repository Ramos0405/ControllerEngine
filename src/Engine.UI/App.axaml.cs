using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Engine.IPC;

namespace Engine.UI;

public partial class App : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private EngineService? _engine;
    private MainWindow? _window;
    private bool _exiting;

    /// <summary>true cuando Windows lo abre al iniciar sesión (--minimized): arranca solo en la bandeja.</summary>
    public static bool StartMinimized { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown; // cerrar la ventana no cierra el motor

            // Antes de arrancar el motor: si busca mandos sin permiso, no vuelve a verlos hasta reconectarlos.
            Task.Run(Components.InheritHidHidePermissionAsync).Wait(TimeSpan.FromSeconds(3));
            _engine = new EngineService();
            _engine.Start();

            SyncAutoStartMenu();
            if (!StartMinimized) ShowMainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }

    public void ShowMainWindow()
    {
        if (_window is null)
        {
            _window = new MainWindow();
            _window.Closing += (_, e) =>
            {
                // Cerrar la ventana solo la oculta. Salir de verdad: menú de la bandeja o botón «Salir».
                if (_exiting || e.CloseReason == WindowCloseReason.OSShutdown) return;
                e.Cancel = true;
                _window.Hide();
            };
        }

        if (!_window.IsVisible) _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public async void RequestExit()
    {
        if (_exiting) return;
        _exiting = true;

        try { if (_engine is not null) await _engine.StopAsync(); }
        catch (Exception) { }

        if (TrayIcon.GetIcons(this) is { } icons)
            foreach (TrayIcon icon in icons) icon.Dispose(); // si no, el ícono queda "fantasma" en la bandeja

        _desktop?.Shutdown();
    }

    private void SyncAutoStartMenu()
    {
        if (TrayIcon.GetIcons(this) is not { Count: > 0 } icons || icons[0].Menu is not { } menu) return;

        foreach (NativeMenuItemBase entry in menu.Items)
        {
            if (entry is NativeMenuItem { ToggleType: NativeMenuItemToggleType.CheckBox } item)
                item.IsChecked = AutoStart.IsSupported && AutoStart.IsEnabled;
        }
    }

    private void OnTrayClicked(object? sender, EventArgs e) => ShowMainWindow();
    private void OnOpenClick(object? sender, EventArgs e) => ShowMainWindow();
    private void OnExitClick(object? sender, EventArgs e) => RequestExit();

    private void OnAutoStartClick(object? sender, EventArgs e)
    {
        if (sender is not NativeMenuItem item) return;

        if (AutoStart.IsSupported) AutoStart.Set(!AutoStart.IsEnabled);
        item.IsChecked = AutoStart.IsSupported && AutoStart.IsEnabled;
    }
}