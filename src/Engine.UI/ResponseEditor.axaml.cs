using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Engine.Contracts;
using Engine.Core.Pipeline.Curves;
using Engine.Core.Pipeline.Stages;

namespace Engine.UI;

public partial class ResponseEditor : UserControl
{
    private const double MinTravel = 0.05; // el final siempre queda después del inicio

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
        UpperSlider.Minimum = isStick ? 0.5 : 0.15; // un gatillo de recorrido corto termina mucho antes que un stick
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
        if (UpperSlider.Value < LowerSlider.Value + MinTravel)
        {
            _loading = true;
            UpperSlider.Value = LowerSlider.Value + MinTravel;
            _loading = false;
        }
        Refresh();
        Edited?.Invoke();
    }

    private static double DefaultValue(CurveKind kind) => kind switch
    {
        CurveKind.Power => 1.4,
        CurveKind.SCurve or CurveKind.Dynamic => 0.5,
        CurveKind.Stepped => 0.35,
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
            CurveKind.SCurve or CurveKind.Dynamic or CurveKind.Stepped => $"fuerza {CurveValueSlider.Value:F2}",
            _ => "",
        };
        Graph.Response = BuildResponse();
    }

    // Usa las funciones del propio motor: lo que se dibuja es exactamente lo que se aplica.
    private Func<double, double> BuildResponse()
    {
        float lower = (float)LowerSlider.Value, upper = (float)UpperSlider.Value, anti = AntiDeadzone;
        IResponseCurve curve = ResponseCurveFactory.Create(Read().Curve);

        return m => m <= lower ? 0 : RadialMath.Shape(((float)m - lower) / (upper - lower), curve, anti);
    }
}
