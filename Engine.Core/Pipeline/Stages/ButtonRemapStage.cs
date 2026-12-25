using System.Numerics;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

public sealed class ButtonRemapStage : IPipelineStage
{
    private readonly (ControllerButtons Source, ControllerButtons Target)[] _maps;
    private readonly bool _l2Remapped, _r2Remapped, _touchesTriggers;

    public ButtonRemapStage(params (ControllerButtons Source, ControllerButtons Target)[] maps)
    {
        foreach (var (source, _) in maps)
            if (BitOperations.PopCount((uint)source) != 1)
                throw new ArgumentException("Cada 'Source' debe ser un solo botón.", nameof(maps));

        _maps = [.. maps];
        _l2Remapped = maps.Any(m => m.Source == ControllerButtons.L2);
        _r2Remapped = maps.Any(m => m.Source == ControllerButtons.R2);
        const ControllerButtons triggers = ControllerButtons.L2 | ControllerButtons.R2;
        _touchesTriggers = maps.Any(m => ((m.Source | m.Target) & triggers) != 0);
    }

    public ControllerState Process(in ControllerState input)
    {
        ControllerButtons original = input.Buttons;
        ControllerButtons result = original;

        foreach (var (source, _) in _maps) result &= ~source;                 // quita los botones remapeados
        foreach (var (source, target) in _maps)
            if ((original & source) != 0) result |= target;                   // pone sus destinos

        if (!_touchesTriggers) return input with { Buttons = result };

        // El juego lee L2/R2 por su valor analógico, así que también hay que moverlo.
        float l2 = _l2Remapped ? 0f : input.L2;
        float r2 = _r2Remapped ? 0f : input.R2;
        foreach (var (source, target) in _maps)
        {
            float value = source switch
            {
                ControllerButtons.L2 => input.L2, // gatillo a gatillo conserva el recorrido
                ControllerButtons.R2 => input.R2,
                _ => (original & source) != 0 ? 1f : 0f,
            };
            if ((target & ControllerButtons.L2) != 0) l2 = MathF.Max(l2, value);
            if ((target & ControllerButtons.R2) != 0) r2 = MathF.Max(r2, value);
        }
        return input with { Buttons = result, L2 = l2, R2 = r2 };
    }
}