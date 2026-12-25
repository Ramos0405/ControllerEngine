using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Engine.Contracts;

namespace Engine.UI;

// Giroscopio, vibración, luz y gatillos adaptativos.
public partial class MainWindow
{
    private static readonly string[] Swatches =
        ["#1E50FF", "#00C2FF", "#00E676", "#FFD600", "#FF6D00", "#FF1744", "#D500F9", "#FFFFFF", "#000000"];

    private readonly TriggerEffectEditor _leftEffect = new("Gatillo L2");
    private readonly TriggerEffectEditor _rightEffect = new("Gatillo R2");

    private void InitFeedbackPages()
    {
        GyroButtonCombo.ItemsSource = ButtonLook.Labels;
        EffectPanel.Children.Add(_leftEffect);
        EffectPanel.Children.Add(_rightEffect);
        _leftEffect.Edited += OnEdited;
        _rightEffect.Edited += OnEdited;

        foreach (string color in Swatches)
        {
            var swatch = new Button
            {
                Width = 32, Height = 32, Margin = new Avalonia.Thickness(0, 0, 8, 0),
                Padding = new Avalonia.Thickness(3), Background = Brushes.Transparent,
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
                Content = new Border { Background = new SolidColorBrush(Color.Parse(color)), CornerRadius = new Avalonia.CornerRadius(5) },
            };
            ToolTip.SetTip(swatch, color == "#000000" ? "Apagada" : color);
            swatch.Click += (_, _) => LightBox.Text = color;
            SwatchPanel.Children.Add(swatch);
        }

        LoadFeedback(_config);
        UpdateFeedbackTexts();

        foreach (CheckBox check in new[] { GyroCheck, GyroInvertXCheck, GyroInvertYCheck, RumbleCheck, LowBatteryCheck })
            check.IsCheckedChanged += (_, _) => OnEdited();
        foreach (Slider slider in new[] { GyroSensSlider, GyroDeadSlider, GyroAntiSlider, RumbleSlider })
            slider.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) OnEdited(); };
        GyroModeCombo.SelectionChanged += (_, _) => OnEdited();
        GyroButtonCombo.SelectionChanged += (_, _) => OnEdited();
        LightBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty && IsColor(LightBox.Text)) OnEdited(); // a medio escribir no se manda
        };
        RumbleTestButton.Click += (_, _) => _ = _client.SendAsync(new TestRumbleMessage());
    }

    private void LoadFeedback(EngineConfig c)
    {
        GyroCheck.IsChecked = c.Gyro.Enabled;
        GyroModeCombo.SelectedIndex = (int)c.Gyro.Activation;
        GyroButtonCombo.SelectedIndex = Math.Max(0, Array.IndexOf(ButtonNames.All, c.Gyro.Button));
        GyroSensSlider.Value = c.Gyro.Sensitivity;
        GyroDeadSlider.Value = c.Gyro.DeadzoneDps;
        GyroAntiSlider.Value = c.Gyro.AntiDeadzone;
        GyroInvertXCheck.IsChecked = c.Gyro.InvertX;
        GyroInvertYCheck.IsChecked = c.Gyro.InvertY;

        RumbleCheck.IsChecked = c.Feedback.RumbleEnabled;
        RumbleSlider.Value = c.Feedback.RumbleStrength;
        LightBox.Text = c.Feedback.LightColor;
        LowBatteryCheck.IsChecked = c.Feedback.LowBatteryWarning;
        _leftEffect.Load(c.LeftTrigger.Effect);
        _rightEffect.Load(c.RightTrigger.Effect);
    }

    private GyroConfig ReadGyro() => new()
    {
        Enabled = GyroCheck.IsChecked == true,
        Activation = (GyroActivation)Math.Max(0, GyroModeCombo.SelectedIndex),
        Button = ButtonNames.All[Math.Max(0, GyroButtonCombo.SelectedIndex)],
        Sensitivity = (float)GyroSensSlider.Value,
        DeadzoneDps = (float)GyroDeadSlider.Value,
        AntiDeadzone = (float)GyroAntiSlider.Value,
        InvertX = GyroInvertXCheck.IsChecked == true,
        InvertY = GyroInvertYCheck.IsChecked == true,
    };

    private FeedbackConfig ReadFeedback() => new()
    {
        RumbleEnabled = RumbleCheck.IsChecked == true,
        RumbleStrength = (float)RumbleSlider.Value,
        LightColor = IsColor(LightBox.Text) ? LightBox.Text! : _config.Feedback.LightColor,
        LowBatteryWarning = LowBatteryCheck.IsChecked == true,
    };

    private void UpdateFeedbackTexts()
    {
        UpdateAdsTexts();
        GyroButtonCombo.IsVisible = GyroModeCombo.SelectedIndex != (int)GyroActivation.Always;
        GyroSensText.Text = $"{GyroSensSlider.Value:F1}";
        GyroDeadText.Text = $"{GyroDeadSlider.Value:F1} °/s";
        GyroAntiText.Text = $"{GyroAntiSlider.Value * 100:F0} %";
        RumbleText.Text = $"{RumbleSlider.Value * 100:F0} %";
        if (!IsColor(LightBox.Text)) return;
        Color light = Color.Parse(LightBox.Text!);
        LightPreview.Background = new SolidColorBrush(light);
        Pad.SetLight(light);
    }

    private static bool IsColor(string? text) =>
        text is { Length: 7 } && text[0] == '#' && text.Skip(1).All(char.IsAsciiHexDigit);
}
