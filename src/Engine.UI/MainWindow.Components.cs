using Avalonia.Controls;
using Avalonia.Layout;

namespace Engine.UI;

// Página "Componentes": lo que hace falta para usar la aplicación al completo.
public partial class MainWindow
{
    private const string PollingGuideUrl = "https://github.com/Ramos0405/ControllerEngine/blob/main/docs/1000hz.md";
    private List<Component> _toInstall = [];
    private bool _installing;

    private void InitComponents()
    {
        InstallMissingButton.Click += (_, _) => AskConsent(Components.All.Where(c => !c.IsInstalled));
        ConsentCancelButton.Click += (_, _) => ConsentPanel.IsVisible = false;
        ConsentAcceptButton.Click += async (_, _) => await InstallAcceptedAsync();
        HidHideAllowButton.Click += async (_, _) =>
        {
            HidHideText.Text = await Components.AllowInHidHideAsync()
                ? "Listo. Desconecta y vuelve a conectar el mando."
                : "No se pudo autorizar. Abre HidHide y agrega ControllerEngine.exe en «Applications».";
            HidHideAllowButton.IsVisible = await Components.IsAllowedInHidHideAsync() == false;
        };
        HidHideOpenButton.Click += (_, _) => Components.OpenHidHide();
        PollingGuideButton.Click += (_, _) => Updater.OpenInBrowser(PollingGuideUrl);

        if (!Components.All[0].IsInstalled)
            MessageText.Text = "Falta ViGEmBus, necesario para que el juego vea el mando. Instálalo en «Componentes».";
    }

    private async Task RefreshComponentsAsync()
    {
        ComponentList.Children.Clear();
        foreach (Component c in Components.All)
        {
            bool installed = c.IsInstalled;
            var title = new TextBlock { Text = $"{c.Name} {c.Version}" };
            title.Classes.Add("h2");
            var purpose = new TextBlock { Text = c.Purpose, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            purpose.Classes.Add("muted");
            var page = new Button { Content = "Ver página oficial" };
            page.Click += (_, _) => Components.OpenPage(c);
            var state = new TextBlock
            {
                Text = installed ? "Instalado" : "Falta",
                Foreground = installed ? Palette.Ok : Palette.Warn,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { state } };
            if (!installed)
            {
                var install = new Button { Content = "Descargar e instalar", IsEnabled = !_installing };
                install.Click += (_, _) => AskConsent([c]);
                row.Children.Add(install);
            }
            row.Children.Add(page);
            ComponentList.Children.Add(new StackPanel { Spacing = 6, Children = { title, purpose, row } });
        }

        int missing = Components.All.Count(c => !c.IsInstalled);
        InstallMissingButton.IsVisible = missing > 1;
        InstallMissingButton.IsEnabled = !_installing;
        ComponentsSummary.Text = missing == 0 ? "Tienes todo lo necesario." : "Falta instalar algo para usar la aplicación al completo.";

        HidHidePanel.IsVisible = Components.All[1].IsInstalled;
        bool? allowed = await Components.IsAllowedInHidHideAsync();
        HidHideAllowButton.IsVisible = allowed == false;
        HidHideText.Text = allowed switch
        {
            true => "ControllerEngine puede ver el mando aunque esté oculto. En HidHide, marca tu mando en «Devices» para ocultárselo al juego.",
            false => "Falta permitir que ControllerEngine vea el mando oculto. Sin esto saldrá «Sin mando» al ocultarlo.",
            null => "Abre HidHide, agrega ControllerEngine.exe en «Applications» y marca tu mando en «Devices».",
        };
    }

    private void AskConsent(IEnumerable<Component> components)
    {
        _toInstall = components.ToList();
        if (_installing || _toInstall.Count == 0) return;

        string list = string.Join("\n", _toInstall.Select(c => $"{c.Name} {c.Version}, {c.Size / 1048576.0:F1} MB"));
        ConsentText.Text = $"{list}\n\nSe descargarán de la página oficial de su autor en GitHub (nefarius). Son controladores de Windows: " +
            "se abrirá su instalador y Windows pedirá permiso de administrador. ¿Quieres continuar?";
        ConsentPanel.IsVisible = true;
        ConsentPanel.BringIntoView();
    }

    private async Task InstallAcceptedAsync()
    {
        ConsentPanel.IsVisible = false;
        if (_installing) return;
        _installing = true;
        ComponentProgress.IsVisible = true;
        await RefreshComponentsAsync();

        string result = "Listo. Si el instalador pide reiniciar, hazlo; si no, cierra ControllerEngine desde «Programa» y vuelve a abrirlo.";
        foreach (Component c in _toInstall)
        {
            try
            {
                ComponentStatus.Text = $"Descargando {c.Name}…";
                ComponentProgress.Value = 0;
                var progress = new Progress<double>(p =>
                {
                    ComponentProgress.Value = p;
                    if (p >= 1) ComponentStatus.Text = $"Sigue los pasos del instalador de {c.Name}.";
                });
                bool ran = await Components.InstallAsync(c, progress);
                if (ran && c.IsInstalled) continue;
                result = $"{c.Name} no se instaló. Puedes volver a intentarlo cuando quieras.";
            }
            catch (Exception ex) { result = $"No se pudo instalar {c.Name}: {ex.Message}"; }
            break;
        }

        _installing = false;
        ComponentProgress.IsVisible = false;
        ComponentStatus.Text = result;
        await RefreshComponentsAsync();
    }
}
