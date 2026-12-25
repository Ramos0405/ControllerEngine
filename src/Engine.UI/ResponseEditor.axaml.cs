using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Engine.Contracts;

namespace Engine.UI;

public partial class ResponseEditor : UserControl
{
    private bool _loading;

    /// <summary>El usuario cambió algo (no se dispara al cargar valores desde el motor).</summary>
    public event Action? Edited;

    public ResponseEditor()
    {
        InitializeComponent();

        foreach (Slider slider in new[] { LowerSlider, UpperSlider, AntiSlider, CurveValueSlider })
        {
            slider.PropertyChanged += (_, e) =>
            {
                if (e.Property == RangeBase.ValueProperty) OnChanged();
            };
        }

        CurveCombo.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            ConfigureValueSlider(Kind, DefaultValue(Kind));
            OnChanged();
        };

        Load(0.08f, 1f, new CurveConfig { Kind = CurveKind.Power, Value = 1.4f });
    }

    public void Setup(string title, string lowerLabel, string upperLabel, bool isStick = false)
    {
        AntiPanel.IsVisible = isStick;
        TitleText.Text = title;
        LowerLabel.Text = lowerLabel;
        UpperLabel.Text = upperLabel;
    }

    /// <summary>Marca con un punto la posición actual de entrada (0..1), o null para quitarlo.</summary>
    public void SetLiveInput(double? value) => Graph.Marker = value;

    /// <summary>Solo se muestra en los sticks.</summary>
    public float AntiDeadzone => (float)AntiSlider.Value;

    private CurveKind Kind => (CurveKind)Math.Max(0, CurveCombo.SelectedIndex);

    public (float Lower, float Upper, CurveConfig Curve) Read() => (
        (float)LowerSlider.Value,
        (float)UpperSlider.Value,
        new CurveConfig { Kind = Kind, Value = (float)CurveValueSlider.Value });

    public void Load(float lower, float upper, CurveConfig curve, float antiDeadzone = 0f)
    {
        _loading = true;
        LowerSlider.Value = lower;
        UpperSlider.Value = upper;
        AntiSlider.Value = antiDeadzone;
        CurveCombo.SelectedIndex = (int)curve.Kind;
        _loading = false;

        ConfigureValueSlider(curve.Kind, curve.Value);
        Refresh();
    }

    private void OnChanged()
    {
        if (_loading) return;
        Refresh();
        Edited?.Invoke();
    }

    private static double DefaultValue(CurveKind kind) => kind switch
    {
        CurveKind.Power => 1.4,
        CurveKind.SCurve => 0.5,
        _ => 1.0,
    };

    private void ConfigureValueSlider(CurveKind kind, double value)
    {
        (double min, double max) = kind == CurveKind.Power ? (0.4, 3.0) : (0.0, 1.0);

        _loading = true;
        CurveValueSlider.Minimum = Math.Min(min, CurveValueSlider.Minimum); // evita rangos inválidos a mitad de cambio
        CurveValueSlider.Maximum = max;
        CurveValueSlider.Minimum = min;
        CurveValueSlider.Value = Math.Clamp(value, min, max);
        CurveValueSlider.IsEnabled = kind != CurveKind.Linear;
        _loading = false;
    }

    private void Refresh()
    {
        LowerText.Text = $"{LowerSlider.Value * 100:F0} %";
        UpperText.Text = $"{UpperSlider.Value * 100:F0} %";
        AntiText.Text = $"{AntiSlider.Value * 100:F0} %";
        CurveValueText.Text = Kind switch
        {
            CurveKind.Power => $"exponente {CurveValueSlider.Value:F2}",
            CurveKind.SCurve => $"fuerza {CurveValueSlider.Value:F2}",
            _ => "",
        };
        Graph.Response = BuildResponse();
    }

    // Misma matemática que el motor (zona y luego curva), solo para dibujar.
    private Func<double, double> BuildResponse()
    {
        double lower = LowerSlider.Value, upper = UpperSlider.Value, anti = AntiSlider.Value, v = CurveValueSlider.Value;
        CurveKind kind = Kind;

        return m =>
        {
            if (m <= lower) return 0;
            double s = Math.Clamp((m - lower) / (upper - lower), 0, 1);
            double shaped = kind switch
            {
                CurveKind.Power => Math.Pow(s, v),
                CurveKind.SCurve => s + v * (s * s * (3 - 2 * s) - s),
                _ => s,
            };
            return anti + (1 - anti) * shaped;
        };
    }
}