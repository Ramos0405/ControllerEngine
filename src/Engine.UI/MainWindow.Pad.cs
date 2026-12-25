using Avalonia.Controls;
using Engine.Contracts;

namespace Engine.UI;

// Página "Mando": el dibujo y las pestañas de debajo eligen qué ajustes se ven.
public partial class MainWindow
{
    // Mismo orden que PartNav en el XAML.
    private enum PadSection { LeftStick, RightStick, Aim, L2, R2, Buttons, Gyro, Light }

    private readonly Dictionary<string, Border> _buttonCards = [];

    private void InitPad()
    {
        PartNav.SelectionChanged += (_, _) => ShowSection(null);
        Pad.PartPressed += part =>
        {
            PadSection section = part switch
            {
                ControllerView.LeftStick => PadSection.LeftStick,
                ControllerView.RightStick => PadSection.RightStick,
                ControllerView.Light => PadSection.Light,
                ControllerView.Body => PadSection.Gyro,
                "L2" => PadSection.L2,
                "R2" => PadSection.R2,
                _ => PadSection.Buttons,
            };
            PartNav.SelectedIndex = (int)section;
            if (section == PadSection.Buttons) ShowSection(part);
        };
        AllButtonsButton.Click += (_, _) => ShowSection(null);
        ShowSection(null);
    }

    /// <param name="button">En "Botones", el único que se muestra; null para verlos todos.</param>
    private void ShowSection(string? button)
    {
        if (PartNav.SelectedIndex < 0) return;
        var section = (PadSection)PartNav.SelectedIndex;

        PageSticks.IsVisible = section is PadSection.LeftStick or PadSection.RightStick;
        LeftEditor.IsVisible = section == PadSection.LeftStick;
        RightEditor.IsVisible = section == PadSection.RightStick;
        PageAim.IsVisible = section == PadSection.Aim;
        PageTriggers.IsVisible = section is PadSection.L2 or PadSection.R2;
        L2Editor.IsVisible = _leftEffect.IsVisible = section == PadSection.L2;
        R2Editor.IsVisible = _rightEffect.IsVisible = section == PadSection.R2;
        PageButtons.IsVisible = section == PadSection.Buttons;
        PageGyro.IsVisible = section == PadSection.Gyro;
        PageFeedback.IsVisible = section == PadSection.Light;

        foreach ((string name, Border card) in _buttonCards) card.IsVisible = button is null || name == button;
        AllButtonsButton.IsVisible = button is not null;

        Pad.Select(section switch
        {
            PadSection.LeftStick => ControllerView.LeftStick,
            PadSection.RightStick or PadSection.Aim => ControllerView.RightStick,
            PadSection.L2 => "L2",
            PadSection.R2 => "R2",
            PadSection.Buttons => button,
            PadSection.Gyro => ControllerView.Body,
            _ => ControllerView.Light,
        });
    }
}
