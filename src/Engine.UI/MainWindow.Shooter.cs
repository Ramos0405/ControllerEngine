using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Engine.Contracts;
using Engine.Core.Calibration;

namespace Engine.UI;

// Puntería (ayudas y ADS), perfil shooter y página "Medir".
public partial class MainWindow
{
    private const string FieldHint = "Lleva la mira al blanco y mantenla quieta encima hasta que desaparezca.";
    private static readonly double[] GameDeadzones = [0, 0.05, 0.10, 0.15, 0.20];

    private readonly List<AimSession> _aimHistory = AimHistory.Load();
    private StickCalibrator? _calibrator;
    private bool _calibratingLeft;
    private AimTest? _aimTest;
    private long _lastFrameAt;

    private void InitShooterPages()
    {
        AdsButtonCombo.ItemsSource = ButtonLook.Labels;
        LoadAds(_config);
        AdsCheck.IsCheckedChanged += (_, _) => OnEdited();
        AssistCheck.IsCheckedChanged += (_, _) => OnEdited();
        AdsButtonCombo.SelectionChanged += (_, _) => OnEdited();
        foreach (Slider slider in new[] { AdsSensSlider, AdsGyroSlider, AdsTimeSlider, BrakeSlider, StraightSlider, SettleSlider })
            slider.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) OnEdited(); };

        PresetCreateButton.Click += (_, _) =>
        {
            var layout = (ShooterLayout)Math.Max(0, PresetLayoutCombo.SelectedIndex);
            Command(ProfileAction.Import, ShooterPreset.ProfileName,
                config: ShooterPreset.Apply(_config, layout, PresetGyroCheck.IsChecked == true));
        };

        CalibrateButton.Click += (_, _) => ToggleCalibration();
        CalibrationApplyButton.Click += (_, _) => ApplyCalibration();

        GameDeadzoneCombo.ItemsSource = GameDeadzones.Select(d => $"{d * 100:F0} %").ToList();
        GameDeadzoneCombo.SelectedIndex = 2;
        AimStartButton.Click += (_, _) => ToggleAimTest();
        ShowAimResults();
        StopMeasuring();
    }

    // ---------- ADS ----------

    private void LoadAds(EngineConfig c)
    {
        AdsCheck.IsChecked = c.Ads.Enabled;
        AdsButtonCombo.SelectedIndex = Math.Max(0, Array.IndexOf(ButtonNames.All, c.Ads.Button));
        AdsSensSlider.Value = c.Ads.Sensitivity;
        AdsGyroSlider.Value = c.Ads.GyroFactor;
        AdsTimeSlider.Value = c.Ads.TransitionMs;
        AssistCheck.IsChecked = c.AimAssist.Enabled;
        BrakeSlider.Value = c.AimAssist.Brake;
        StraightSlider.Value = c.AimAssist.Straight;
        SettleSlider.Value = c.AimAssist.Settle;
        UpdateAdsTexts();
    }

    private AdsConfig ReadAds() => new()
    {
        Enabled = AdsCheck.IsChecked == true,
        Button = ButtonNames.All[Math.Max(0, AdsButtonCombo.SelectedIndex)],
        Sensitivity = (float)AdsSensSlider.Value,
        GyroFactor = (float)AdsGyroSlider.Value,
        TransitionMs = (int)Math.Round(AdsTimeSlider.Value),
    };

    private AimAssistConfig ReadAssist() => new()
    {
        Enabled = AssistCheck.IsChecked == true,
        Brake = (float)BrakeSlider.Value,
        Straight = (float)StraightSlider.Value,
        Settle = (float)SettleSlider.Value,
    };

    private void UpdateAdsTexts()
    {
        BrakeText.Text = $"{BrakeSlider.Value * 100:F0} %";
        StraightText.Text = $"{StraightSlider.Value * 100:F0} %";
        SettleText.Text = $"{SettleSlider.Value * 100:F0} %";
        BrakeSlider.IsEnabled = StraightSlider.IsEnabled = SettleSlider.IsEnabled = AssistCheck.IsChecked == true;
        AdsSensText.Text = $"{AdsSensSlider.Value * 100:F0} %";
        AdsGyroText.Text = AdsGyroSlider.Value < 0.005 ? "sin giro" : $"{AdsGyroSlider.Value * 100:F0} %";
        AdsTimeText.Text = $"{AdsTimeSlider.Value:F0} ms";
    }

    // ---------- Calibración y campo de tiro ----------

    /// <summary>Datos en vivo, unas 60 veces por segundo.</summary>
    private void OnMeasureFrame(FrameMessage f)
    {
        long now = Stopwatch.GetTimestamp();
        // Si la ventana se atascó, no se avanza de golpe: la mira saltaría.
        double elapsed = Math.Min(Stopwatch.GetElapsedTime(_lastFrameAt, now).TotalSeconds, 0.05);
        _lastFrameAt = now;

        if (_calibrator is { } calibrator)
        {
            FrameState i = f.Input;
            calibrator.Add(_calibratingLeft ? i.LeftX : i.RightX, _calibratingLeft ? i.LeftY : i.RightY,
                now / (double)Stopwatch.Frequency);
            ShowCalibration(calibrator);
        }

        if (_aimTest is { } test)
        {
            test.Update(elapsed, f.Output.RightX, f.Output.RightY);
            AimFieldView.Show(test, "");
            AimProgressText.Text = $"Blanco {Math.Min(test.Index + 1, AimTest.TargetCount)} de {AimTest.TargetCount}";
            if (test.Result is { } result) FinishAimTest(result);
        }
    }

    /// <summary>Cancela lo que se esté midiendo: el mando se fue, o cambió el perfil o la página.</summary>
    private void StopMeasuring()
    {
        if (_calibrator is not null && _calibrator.Result is null)
        {
            CalibrationText.Text = "Calibración cancelada.";
            CalibrationBar.Value = 0;
        }
        _calibrator = null;
        CalibrateButton.Content = "Empezar calibración";

        _aimTest = null;
        AimStartButton.Content = "Empezar prueba";
        AimProgressText.Text = "";
        AimFieldView.Show(null, FieldHint);
    }

    private bool ControllerReady()
    {
        if (_controllerConnected) return true;
        MessageText.Text = "Conecta y enciende el mando primero.";
        return false;
    }

    private void ToggleCalibration()
    {
        bool running = _calibrator is not null;
        StopMeasuring();
        if (running || !ControllerReady()) return;

        CalibrationApplyButton.IsVisible = false;
        _calibratingLeft = CalibrationStickCombo.SelectedIndex == 1;
        _calibrator = new StickCalibrator();
        CalibrateButton.Content = "Cancelar";
    }

    private void ShowCalibration(StickCalibrator c)
    {
        CalibrationBar.Value = c.Progress;
        if (c.Result is not { } r)
        {
            CalibrationText.Text = c.Phase == StickCalibrationPhase.Releases
                ? $"Paso 1 de 2. Empuja el stick a fondo y suéltalo de golpe, cada vez hacia un lado distinto ({c.Releases} de {StickCalibrator.ReleasesNeeded})."
                : "Paso 2 de 2. Gira el stick pegado al borde, despacio, al menos dos vueltas.";
            return;
        }

        _pendingCalibration = (_calibratingLeft, _currentProfile, r);
        _calibrator = null;
        CalibrateButton.Content = "Repetir calibración";
        CalibrationApplyButton.IsVisible = true;
        CalibrationText.Text =
            $"Centro real: ({r.CenterX * 100:F1} %, {r.CenterY * 100:F1} %) · variación al soltar: {r.RestSpread * 100:F1} %\n" +
            $"Recomendado: zona muerta {r.Deadzone * 100:F1} % y límite exterior {r.OuterLimit * 100:F0} %." +
            (r.IsWorn ? "\nEste stick vuelve muy mal al centro: el ajuste evita la deriva, pero conviene limpiarlo o cambiarlo." : "");
    }

    private (bool Left, string? Profile, StickCalibrationResult Result)? _pendingCalibration;

    private void ApplyCalibration()
    {
        if (_pendingCalibration is not { } p) return;
        if (p.Profile != _currentProfile)
        {
            MessageText.Text = "Cambiaste de perfil después de calibrar. Repite la calibración en este.";
            return;
        }

        StickConfig Fit(StickConfig s) => s with
        {
            CenterX = p.Result.CenterX, CenterY = p.Result.CenterY,
            Deadzone = p.Result.Deadzone, OuterLimit = p.Result.OuterLimit,
        };
        EngineConfig config = p.Left
            ? _config with { LeftStick = Fit(_config.LeftStick) }
            : _config with { RightStick = Fit(_config.RightStick) };

        CalibrationApplyButton.IsVisible = false;
        _loadOnNextConfig = true;
        _ = _client.SendAsync(new SetConfigMessage(config, _currentProfile));
        CalibrationText.Text = $"Calibración aplicada al perfil «{_currentProfile}».";
    }

    private void ToggleAimTest()
    {
        bool running = _aimTest is not null;
        StopMeasuring();
        if (running || !ControllerReady()) return;

        _aimTest = new AimTest(GameDeadzones[Math.Max(0, GameDeadzoneCombo.SelectedIndex)]);
        AimStartButton.Content = "Cancelar";
    }

    private void FinishAimTest(AimTestResult r)
    {
        double deadzone = GameDeadzones[Math.Max(0, GameDeadzoneCombo.SelectedIndex)];
        StopMeasuring();
        AimProgressText.Text =
            $"Adquisición {r.AcquisitionMs:F0} ms · dispersión {r.Dispersion:F0} % · variación {r.Variation:F0} % · " +
            $"pasadas {r.Overshoots:F1} por blanco · fallados {r.Missed}";
        try { AimHistory.Add(_aimHistory, new AimSession(DateTime.Now, _currentProfile ?? "", deadzone, r)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageText.Text = $"No se pudo guardar el resultado: {ex.Message}";
        }
        ShowAimResults();
    }

    private void ShowAimResults()
    {
        AimTable.Children.Clear();
        List<AimSummary> rows = AimHistory.Summarize(_aimHistory);
        AimEmptyText.IsVisible = rows.Count == 0;
        if (rows.Count == 0) return;

        AddRow(AimTable, true, "Perfil", "Zona del juego", "Sesiones", "Adquisición", "Dispersión", "Variación", "Pasadas", "Fallados");
        foreach (AimSummary s in rows)
        {
            string sessions = s.Sessions < AimHistory.SessionsToCompare
                ? $"{s.Sessions} (faltan {AimHistory.SessionsToCompare - s.Sessions})"
                : $"{s.Sessions}";
            AddRow(AimTable, false, s.Profile, $"{s.GameDeadzone * 100:F0} %", sessions, $"{s.Median.AcquisitionMs:F0} ms",
                $"{s.Median.Dispersion:F0} %", $"{s.Median.Variation:F0} %", $"{s.Median.Overshoots:F1}", $"{s.Median.Missed}");
        }
    }

    private static void AddRow(StackPanel table, bool header, params string[] cells)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,1.3*,1.3*" + string.Concat(Enumerable.Repeat(",*", Math.Max(0, cells.Length - 3)))) };
        for (int i = 0; i < cells.Length; i++)
        {
            var text = new TextBlock { Text = cells[i], FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
            if (header) text.Classes.Add("muted");
            Grid.SetColumn(text, i);
            row.Children.Add(text);
        }
        table.Children.Add(row);
    }
}
