using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Engine.Contracts;

namespace Engine.UI;

/// <summary>Tipo, inicio y fuerza del efecto de un gatillo adaptativo.</summary>
public sealed class TriggerEffectEditor : StackPanel
{
    private readonly ComboBox _kind = new()
    {
        ItemsSource = new[] { "Sin efecto", "Resistencia (acelerador, arco)", "Disparo (clic de gatillo)", "Vibración (automática)" },
        SelectedIndex = 0,
        Width = 280,
    };
    private readonly Slider _start = new() { Minimum = 0, Maximum = 1, Width = 220 };
    private readonly Slider _strength = new() { Minimum = 0, Maximum = 1, Width = 220 };
    private readonly TextBlock _startText = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _strengthText = new() { VerticalAlignment = VerticalAlignment.Center };

    public event Action? Edited;

    public TriggerEffectEditor(string title)
    {
        Spacing = 8;
        Children.Add(Row(title, _kind));
        Children.Add(Row("Dónde empieza", _start, _startText));
        Children.Add(Row("Fuerza", _strength, _strengthText));

        _kind.SelectionChanged += (_, _) => OnChanged();
        foreach (Slider slider in new[] { _start, _strength })
            slider.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) OnChanged(); };
        Refresh();
    }

    public TriggerEffectConfig Read() => new()
    {
        Kind = (TriggerEffectKind)Math.Max(0, _kind.SelectedIndex),
        Start = (float)_start.Value,
        Strength = (float)_strength.Value,
    };

    public void Load(TriggerEffectConfig c)
    {
        _kind.SelectedIndex = (int)c.Kind;
        _start.Value = c.Start;
        _strength.Value = c.Strength;
        Refresh();
    }

    private void OnChanged()
    {
        Refresh();
        Edited?.Invoke();
    }

    private void Refresh()
    {
        _start.IsEnabled = _strength.IsEnabled = _kind.SelectedIndex > 0;
        _startText.Text = $"{_start.Value * 100:F0} %";
        _strengthText.Text = $"{_strength.Value * 100:F0} %";
    }

    private static StackPanel Row(string label, params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock { Text = label, Width = 190, VerticalAlignment = VerticalAlignment.Center });
        row.Children.AddRange(controls);
        return row;
    }
}
