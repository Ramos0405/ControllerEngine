using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Engine.Contracts;

namespace Engine.UI;

public partial class MainWindow : Window
{
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.Parse("#3B82F6"));
    private static readonly IBrush ChipOffBrush = new SolidColorBrush(Color.Parse("#2A2C30"));
    private static readonly IBrush CardBorderBrush = new SolidColorBrush(Color.Parse("#2E3136"));
    private static readonly IBrush OkBrush = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush WarnBrush = new SolidColorBrush(Color.Parse("#FBBF24"));

    private readonly EngineClient _client = new();
    private readonly DispatcherTimer _sendTimer = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private readonly List<(string Name, ComboBox Combo, List<string> Targets)> _buttonRows = [];
    private readonly Border[] _chips = new Border[ButtonNames.All.Length];
    private readonly TextBlock[] _chipTexts = new TextBlock[ButtonNames.All.Length];
    private readonly bool[] _chipOn = new bool[ButtonNames.All.Length];

    private EngineConfig _config = new();   // última configuración confirmada por el motor
    private bool _loading;
    private bool _loadOnNextConfig = true;  // la primera config tras conectar llena la pantalla
    private long _lastFrames = -1;
    private string _statusText = "";
    private bool _controllerConnected;      // ¿hay un mando físico conectado ahora mismo?

    public MainWindow()
    {
        InitializeComponent();

        LeftEditor.Setup("Stick izquierdo", "Zona muerta", "Límite exterior", isStick: true);
        RightEditor.Setup("Stick derecho", "Zona muerta", "Límite exterior", isStick: true);
        L2Editor.Setup("Gatillo L2", "Inicio del recorrido", "Final del recorrido");
        R2Editor.Setup("Gatillo R2", "Inicio del recorrido", "Final del recorrido");

        BuildChips();
        BuildButtonCards();
        InitMacroPage();
        InitFeedbackPages();
        InitShooterPages();
        InitProfilePage();
        InitUpdates();
        UpdateSmoothingTexts();
        RefreshPadRings();
        ShowPage(0);

        foreach (ResponseEditor editor in new[] { LeftEditor, RightEditor, L2Editor, R2Editor })
            editor.Edited += OnEdited;

        SmoothingCheck.IsCheckedChanged += (_, _) => OnEdited();
        foreach (Slider slider in new[] { MinCutoffSlider, BetaSlider })
        {
            slider.PropertyChanged += (_, e) =>
            {
                if (e.Property == RangeBase.ValueProperty) OnEdited();
            };
        }

        Nav.SelectionChanged += (_, _) => ShowPage(Nav.SelectedIndex);

        ResetButton.Click += (_, _) =>
        {
            _loadOnNextConfig = true; // al confirmar el motor, la pantalla se recarga con los valores de fábrica
            _ = _client.SendAsync(new SetConfigMessage(new EngineConfig(), _currentProfile));
        };

        SwapButton.Click += (_, _) =>
        {
            _loading = true;
            SetRow("Cross", "Circle");
            SetRow("Circle", "Cross");
            _loading = false;
            OnEdited();
        };

        foreach (var (button, layout) in new[] { (TacticalButton, ShooterLayout.Tactical), (TacticalJumpButton, ShooterLayout.TacticalJump) })
        {
            button.Click += (_, _) =>
            {
                _loading = true;
                LoadButtonMap(ShooterPreset.Layout(layout));
                _loading = false;
                OnEdited();
            };
        }

        ClearRemapButton.Click += (_, _) =>
        {
            _loading = true;
            foreach (var (_, combo, _) in _buttonRows) combo.SelectedIndex = 0;
            _loading = false;
            OnEdited();
        };

        ExitButton.Click += (_, _) => ((App)Avalonia.Application.Current!).RequestExit();

        // Esperamos 150 ms sin cambios antes de mandar, para no saturar al motor mientras arrastras un slider.
        _sendTimer.Tick += (_, _) => { _sendTimer.Stop(); SendConfig(); };

        _client.ConnectionChanged += connected =>
            Avalonia.Threading.Dispatcher.UIThread.Post(() => OnConnectionChanged(connected));
        _client.MessageReceived += message =>
            Avalonia.Threading.Dispatcher.UIThread.Post(() => OnMessage(message));

        Closed += (_, _) => _client.Stop();
        _client.Start();
    }

    // ---------- Navegación ----------

    private void ShowPage(int index)
    {
        (Control Page, string Title)[] pages =
        [
            (PageLive, "En vivo"),
            (PageProfiles, "Perfiles y juegos"),
            (PageResponse, "Respuesta de sticks y gatillos"),
            (PageShooter, "Shooter: apuntado (ADS)"),
            (PageMeasure, "Calibrar y medir"),
            (PageGyro, "Giroscopio"),
            (PageFeedback, "Vibración, luz y gatillos"),
            (PageButtons, "Remapeo de botones"),
            (PageMacros, "Macros y turbo"),
            (PageTelemetry, "Telemetría"),
        ];
        for (int i = 0; i < pages.Length; i++) pages[i].Page.IsVisible = i == index;
        if (index >= 0 && index < pages.Length) PageTitle.Text = pages[index].Title;
        if (PageProfiles.IsVisible) RefreshOpenPrograms();
        if (!PageMeasure.IsVisible) StopMeasuring();
    }

    // ---------- Mensajes del motor ----------

    private void OnConnectionChanged(bool connected)
    {
        if (connected) return; // los detalles llegan en el mensaje "status"

        _loadOnNextConfig = true;
        _controllerConnected = false;
        ResetLive();
        SetStatus(false, "Conectando con el motor…", "");
        MessageText.Text = "";
    }

    private void SetStatus(bool ok, string title, string detail)
    {
        StatusDot.Fill = ok ? OkBrush : WarnBrush;
        StatusTitle.Text = title;
        StatusDetail.Text = detail;
    }

    private void OnMessage(Message message)
    {
        switch (message)
        {
            case FrameMessage f:
                if (IsVisible && _controllerConnected) OnFrame(f);
                break;

            case TelemetryMessage t:
                if (IsVisible) ShowTelemetry(t);
                break;

            case StatusMessage s:
                ShowStatus(s);
                break;

            case ProfilesMessage p:
                OnProfiles(p);
                break;

            case ConfigMessage c:
                _config = c.Config;
                if (_loadOnNextConfig)
                {
                    _loadOnNextConfig = false;
                    LoadConfigIntoUi(c.Config);
                    MessageText.Text = "";
                }
                else
                {
                    MessageText.Text = "Cambios aplicados.";
                }
                break;

            case ErrorMessage e:
                MessageText.Text = e.Text;
                break;
        }
    }

    private void ShowStatus(StatusMessage s)
    {
        _controllerConnected = s.ControllerConnected;
        string pad = s.VirtualPadConnected
            ? "Mando virtual Xbox 360: activo"
            : "Mando virtual: no disponible (¿ViGEmBus?)";

        if (s.ControllerConnected)
        {
            SetStatus(true, "Mando conectado", $"{s.ControllerName} ({s.ControllerKind})\n{pad}");
            _statusText = StatusDetail.Text!;
        }
        else
        {
            ResetLive();
            SetStatus(false, "Sin mando", $"{s.Detail ?? "Buscando mando…"}\n{pad}");
        }
    }

    // ---------- Vista en vivo ----------

    private void OnFrame(FrameMessage f)
    {
        FrameState i = f.Input, o = f.Output;

        if (PageLive.IsVisible)
        {
            LeftPad.SetState(i.LeftX, i.LeftY, o.LeftX, o.LeftY);
            RightPad.SetState(i.RightX, i.RightY, o.RightX, o.RightY);
            LeftReadout.Text = $"entrada ({i.LeftX,5:F2}, {i.LeftY,5:F2})  →  salida ({o.LeftX,5:F2}, {o.LeftY,5:F2})";
            RightReadout.Text = $"entrada ({i.RightX,5:F2}, {i.RightY,5:F2})  →  salida ({o.RightX,5:F2}, {o.RightY,5:F2})";

            L2Bar.Value = o.L2;
            R2Bar.Value = o.R2;
            L2Text.Text = $"entrada {i.L2:F2}  →  salida {o.L2:F2}";
            R2Text.Text = $"entrada {i.R2:F2}  →  salida {o.R2:F2}";

            for (int b = 0; b < _chips.Length; b++)
                SetChip(b, (o.Buttons & (1u << b)) != 0);
        }

        if (PageMeasure.IsVisible) OnMeasureFrame(f);

        if (PageResponse.IsVisible)
        {
            LeftEditor.SetLiveInput(Magnitude(i.LeftX, i.LeftY));
            RightEditor.SetLiveInput(Magnitude(i.RightX, i.RightY));
            L2Editor.SetLiveInput(i.L2);
            R2Editor.SetLiveInput(i.R2);
        }
    }

    private void ResetLive()
    {
        StopMeasuring();
        LeftPad.SetState(0, 0, 0, 0);
        RightPad.SetState(0, 0, 0, 0);
        LeftReadout.Text = RightReadout.Text = "";
        L2Bar.Value = R2Bar.Value = 0;
        L2Text.Text = R2Text.Text = "";
        for (int b = 0; b < _chips.Length; b++) SetChip(b, false);

        LeftEditor.SetLiveInput(null);
        RightEditor.SetLiveInput(null);
        L2Editor.SetLiveInput(null);
        R2Editor.SetLiveInput(null);
    }

    private static double Magnitude(double x, double y) => Math.Sqrt(x * x + y * y);

    private void BuildChips()
    {
        for (int i = 0; i < ButtonNames.All.Length; i++)
        {
            var text = new TextBlock
            {
                Text = ButtonLook.Glyphs[i],
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var chip = new Border
            {
                Background = ChipOffBrush,
                CornerRadius = new Avalonia.CornerRadius(8),
                Padding = new Avalonia.Thickness(12, 8),
                Margin = new Avalonia.Thickness(0, 0, 8, 8),
                MinWidth = 44,
                Child = text,
            };
            ChipsPanel.Children.Add(chip);
            _chips[i] = chip;
            _chipTexts[i] = text;
        }
    }

    private void SetChip(int index, bool on)
    {
        if (_chipOn[index] == on) return;
        _chipOn[index] = on;
        _chips[index].Background = on ? AccentBrush : ChipOffBrush;
        _chipTexts[index].Foreground = on ? Brushes.White : Brushes.Gray;
    }

    // ---------- Telemetría ----------

    private void ShowTelemetry(TelemetryMessage t)
    {
        if (_controllerConnected && t.BatteryPercent is { } battery)
            StatusDetail.Text = $"{_statusText}\nBatería: {battery} %{(t.Charging ? " (cargando)" : "")}";

        double hz = t.AvgIntervalMs > 0 ? 1000.0 / t.AvgIntervalMs : 0;
        HzText.Text = hz > 0 ? $"{hz:F0} Hz" : "—";
        IntervalText.Text = $"{t.AvgIntervalMs:F2} ms  (máx {t.MaxIntervalMs:F2})";
        ProcessText.Text = $"{t.AvgProcessingMicros:F1} µs  (máx {t.MaxProcessingMicros:F1})";
        CountText.Text = $"{t.Frames:N0} cuadros · {t.ReportsRejected} rechazados";

        if (t.Frames != _lastFrames)
        {
            _lastFrames = t.Frames;
            if (t.Frames > 0)
            {
                IntervalSpark.Add(t.AvgIntervalMs);
                ProcessSpark.Add(t.AvgProcessingMicros);
            }
        }

        if (t.AvgIntervalMs <= 0)
        {
            QualityText.Text = "Sin datos todavía.";
            QualityText.Foreground = Brushes.Gray;
        }
        else if (t.MaxIntervalMs > t.AvgIntervalMs * 2.5)
        {
            QualityText.Text = $"Con saltos: el intervalo máximo ({t.MaxIntervalMs:F1} ms) es mucho mayor que el promedio.";
            QualityText.Foreground = WarnBrush;
        }
        else
        {
            QualityText.Text = "Estable: las lecturas llegan a intervalos regulares.";
            QualityText.Foreground = OkBrush;
        }
    }

    // ---------- Pantalla <-> configuración ----------

    private void LoadConfigIntoUi(EngineConfig c)
    {
        _loading = true;
        LeftEditor.Load(c.LeftStick.Deadzone, c.LeftStick.OuterLimit, c.LeftStick.Curve, c.LeftStick.AntiDeadzone);
        RightEditor.Load(c.RightStick.Deadzone, c.RightStick.OuterLimit, c.RightStick.Curve, c.RightStick.AntiDeadzone);
        L2Editor.Load(c.LeftTrigger.Min, c.LeftTrigger.Max, c.LeftTrigger.Curve);
        R2Editor.Load(c.RightTrigger.Min, c.RightTrigger.Max, c.RightTrigger.Curve);

        SmoothingCheck.IsChecked = c.Smoothing.Enabled;
        MinCutoffSlider.Value = c.Smoothing.MinCutoff;
        BetaSlider.Value = c.Smoothing.Beta;
        LoadButtonMap(c.ButtonMap);
        LoadMacroRows(c);
        LoadFeedback(c);
        LoadAds(c);
        _loading = false;

        UpdateSmoothingTexts();
        UpdateFeedbackTexts();
        RefreshPadRings();
    }

    private EngineConfig BuildConfig()
    {
        var left = LeftEditor.Read();
        var right = RightEditor.Read();
        var l2 = L2Editor.Read();
        var r2 = R2Editor.Read();

        return _config with
        {
            LeftStick = _config.LeftStick with { Deadzone = left.Lower, OuterLimit = left.Upper, Curve = left.Curve, AntiDeadzone = LeftEditor.AntiDeadzone },
            RightStick = _config.RightStick with { Deadzone = right.Lower, OuterLimit = right.Upper, Curve = right.Curve, AntiDeadzone = RightEditor.AntiDeadzone },
            LeftTrigger = new TriggerConfig { Min = l2.Lower, Max = l2.Upper, Curve = l2.Curve, Effect = _leftEffect.Read() },
            RightTrigger = new TriggerConfig { Min = r2.Lower, Max = r2.Upper, Curve = r2.Curve, Effect = _rightEffect.Read() },
            Smoothing = new SmoothingConfig
            {
                Enabled = SmoothingCheck.IsChecked == true,
                MinCutoff = (float)MinCutoffSlider.Value,
                Beta = (float)BetaSlider.Value,
                DCutoff = _config.Smoothing.DCutoff,
            },
            ButtonMap = ReadButtonMap(),
            Ads = ReadAds(),
            Gyro = ReadGyro(),
            Feedback = ReadFeedback(),
        };
    }

    private void OnEdited()
    {
        if (_loading) return;
        UpdateSmoothingTexts();
        UpdateFeedbackTexts();
        RefreshPadRings();
        _sendTimer.Stop();
        _sendTimer.Start();
    }

    private void SendConfig()
    {
        if (!TryReadMacros(out List<MacroConfig> macros))
        {
            MessageText.Text = "Revisa las macros con un error en rojo: no se aplicarán hasta corregirlas.";
            return;
        }

        EngineConfig config = BuildConfig() with { Turbo = ReadTurbo(), Macros = macros };
        _ = _client.SendAsync(new SetConfigMessage(config, _currentProfile));
    }

    private void UpdateSmoothingTexts()
    {
        MinCutoffText.Text = $"{MinCutoffSlider.Value:F1}";
        BetaText.Text = $"{BetaSlider.Value:F0}";
    }

    private void RefreshPadRings()
    {
        LeftPad.SetDeadzone(LeftEditor.Read().Lower);
        RightPad.SetDeadzone(RightEditor.Read().Lower);
    }

    // ---------- Pestaña de botones ----------

    private void BuildButtonCards()
    {
        for (int i = 0; i < ButtonNames.All.Length; i++)
        {
            string name = ButtonNames.All[i];

            // targets[k] = nombre que se manda al motor; labels[k] = texto que se ve en la lista.
            var targets = new List<string> { "", ButtonNames.None };
            var labels = new List<string> { "(sin cambio)", "Desactivado" };
            for (int j = 0; j < ButtonNames.All.Length; j++)
            {
                if (j == i) continue;
                targets.Add(ButtonNames.All[j]);
                labels.Add(ButtonLook.Labels[j]);
            }

            var combo = new ComboBox
            {
                ItemsSource = labels,
                SelectedIndex = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };

            var title = new TextBlock { Text = ButtonLook.Labels[i] };
            title.Classes.Add("h2");
            var hint = new TextBlock { Text = "Cuando aprietas este botón, el juego recibe:", FontSize = 12 };
            hint.Classes.Add("muted");

            var stack = new StackPanel { Spacing = 8 };
            stack.Children.Add(title);
            stack.Children.Add(hint);
            stack.Children.Add(combo);

            var card = new Border { Width = 300, Margin = new Avalonia.Thickness(0, 0, 16, 16), Child = stack };
            card.Classes.Add("card");

            combo.SelectionChanged += (_, _) =>
            {
                card.BorderBrush = combo.SelectedIndex > 0 ? AccentBrush : CardBorderBrush;
                OnEdited();
            };

            ButtonsPanel.Children.Add(card);
            _buttonRows.Add((name, combo, targets));
        }
    }

    private void SetRow(string name, string target)
    {
        foreach (var (rowName, combo, targets) in _buttonRows)
        {
            if (rowName != name) continue;
            int index = targets.IndexOf(target);
            if (index >= 0) combo.SelectedIndex = index;
        }
    }

    private List<ButtonMapConfig> ReadButtonMap()
    {
        var map = new List<ButtonMapConfig>();
        foreach (var (name, combo, targets) in _buttonRows)
        {
            int i = combo.SelectedIndex;
            if (i <= 0) continue; // sin cambio

            map.Add(new ButtonMapConfig { Source = name, Target = targets[i] });
        }
        return map;
    }

    private void LoadButtonMap(List<ButtonMapConfig> map)
    {
        foreach (var (name, combo, targets) in _buttonRows)
        {
            ButtonMapConfig? entry = map.FirstOrDefault(m => m.Source == name);
            int index = entry is null ? 0 : targets.IndexOf(entry.Target);
            combo.SelectedIndex = Math.Max(0, index);
        }
    }
}