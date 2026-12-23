using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Engine.Contracts;

namespace Engine.UI;

public partial class MainWindow
{
    private sealed record TurboRow(Border Card, ComboBox Button, Slider Rate);
    private sealed record MacroRow(
        Border Card, TextBox Name, ComboBox Trigger, ComboBox Mode, CheckBox Block, TextBox Steps, TextBlock Error);

    private static readonly string[] ModeLabels =
        ["Una vez", "Mientras mantengo apretado", "Alternar (activar / desactivar)"];

    private readonly List<TurboRow> _turboRows = [];
    private readonly List<MacroRow> _macroRows = [];

    private void InitMacroPage()
    {
        AddTurboButton.Click += (_, _) =>
        {
            AddTurboRow(new TurboConfig { Button = "Cross", RateHz = 10 });
            OnEdited();
        };

        AddMacroButton.Click += (_, _) =>
        {
            AddMacroRow(new MacroConfig
            {
                Name = "Macro nueva",
                Trigger = "R3",
                Mode = MacroMode.Once,
                Steps = [new MacroStepConfig { Buttons = ["Cross"], DurationMs = 50 }, new MacroStepConfig { DurationMs = 100 }],
            });
            OnEdited();
        };
    }

    private void LoadMacroRows(EngineConfig config)
    {
        TurboPanel.Children.Clear();
        _turboRows.Clear();
        MacroPanel.Children.Clear();
        _macroRows.Clear();

        foreach (TurboConfig t in config.Turbo) AddTurboRow(t);
        foreach (MacroConfig m in config.Macros) AddMacroRow(m);
    }

    private List<TurboConfig> ReadTurbo() =>
        _turboRows.Select(r => new TurboConfig
        {
            Button = ButtonNames.All[Math.Max(0, r.Button.SelectedIndex)],
            RateHz = (float)r.Rate.Value,
        }).ToList();

    /// <summary>Lee las macros de la pantalla. Si alguna tiene un error de texto, lo muestra en su tarjeta y devuelve false.</summary>
    private bool TryReadMacros(out List<MacroConfig> macros)
    {
        macros = [];
        bool ok = true;

        foreach (MacroRow row in _macroRows)
        {
            if (!MacroText.TryParse(row.Steps.Text ?? "", out List<MacroStepConfig> steps, out string error))
            {
                row.Error.Text = error;
                ok = false;
                continue;
            }

            row.Error.Text = "";
            macros.Add(new MacroConfig
            {
                Name = string.IsNullOrWhiteSpace(row.Name.Text) ? "Macro" : row.Name.Text.Trim(),
                Trigger = ButtonNames.All[Math.Max(0, row.Trigger.SelectedIndex)],
                Mode = (MacroMode)Math.Max(0, row.Mode.SelectedIndex),
                BlockTrigger = row.Block.IsChecked == true,
                Steps = steps,
            });
        }
        return ok;
    }

    private void AddTurboRow(TurboConfig config)
    {
        var button = new ComboBox
        {
            ItemsSource = ButtonLook.Labels,
            Width = 200,
            SelectedIndex = Math.Max(0, Array.IndexOf(ButtonNames.All, config.Button)),
        };
        var rate = new Slider { Minimum = 1, Maximum = 30, Value = Math.Clamp(config.RateHz, 1, 30), Width = 200 };
        var rateText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Width = 60 };
        var remove = new Button { Content = "Quitar" };

        void RefreshText() => rateText.Text = $"{rate.Value:F0} Hz";
        RefreshText();

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        row.Children.Add(button);
        row.Children.Add(rate);
        row.Children.Add(rateText);
        row.Children.Add(remove);

        var card = new Border { Child = row };
        card.Classes.Add("card");

        var entry = new TurboRow(card, button, rate);

        button.SelectionChanged += (_, _) => OnEdited();
        rate.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            RefreshText();
            OnEdited();
        };
        remove.Click += (_, _) =>
        {
            TurboPanel.Children.Remove(card);
            _turboRows.Remove(entry);
            OnEdited();
        };

        TurboPanel.Children.Add(card);
        _turboRows.Add(entry);
    }

    private void AddMacroRow(MacroConfig config)
    {
        var name = new TextBox { Text = config.Name, Width = 260, Watermark = "Nombre de la macro" };
        var remove = new Button { Content = "Quitar macro" };
        var trigger = new ComboBox
        {
            ItemsSource = ButtonLook.Labels,
            Width = 220,
            SelectedIndex = Math.Max(0, Array.IndexOf(ButtonNames.All, config.Trigger)),
        };
        var mode = new ComboBox { ItemsSource = ModeLabels, Width = 280, SelectedIndex = (int)config.Mode };
        var block = new CheckBox { Content = "Ocultar el botón disparador al juego", IsChecked = config.BlockTrigger };
        var steps = new TextBox
        {
            Text = MacroText.Format(config.Steps),
            TextWrapping = TextWrapping.Wrap,
            Watermark = "Cross 50; - 100; Cross+Circle 80",
        };
        var error = new TextBlock { Foreground = Brushes.IndianRed, FontSize = 12, TextWrapping = TextWrapping.Wrap };

        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        header.Children.Add(name);
        header.Children.Add(remove);

        var triggerRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        triggerRow.Children.Add(new TextBlock { Text = "Disparador", Width = 80, VerticalAlignment = VerticalAlignment.Center });
        triggerRow.Children.Add(trigger);

        var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        modeRow.Children.Add(new TextBlock { Text = "Modo", Width = 80, VerticalAlignment = VerticalAlignment.Center });
        modeRow.Children.Add(mode);

        var stepsLabel = new TextBlock { Text = "Pasos (botón y milisegundos; «-» es una pausa)", FontSize = 12 };
        stepsLabel.Classes.Add("muted");

        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(header);
        stack.Children.Add(triggerRow);
        stack.Children.Add(modeRow);
        stack.Children.Add(block);
        stack.Children.Add(stepsLabel);
        stack.Children.Add(steps);
        stack.Children.Add(error);

        var card = new Border { Child = stack };
        card.Classes.Add("card");

        var entry = new MacroRow(card, name, trigger, mode, block, steps, error);

        name.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) OnEdited(); };
        steps.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) OnEdited(); };
        trigger.SelectionChanged += (_, _) => OnEdited();
        mode.SelectionChanged += (_, _) => OnEdited();
        block.IsCheckedChanged += (_, _) => OnEdited();
        remove.Click += (_, _) =>
        {
            MacroPanel.Children.Remove(card);
            _macroRows.Remove(entry);
            OnEdited();
        };

        MacroPanel.Children.Add(card);
        _macroRows.Add(entry);
    }
}