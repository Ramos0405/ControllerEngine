using System.Numerics;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

public sealed class ButtonRemapStage : IPipelineStage
{
    private readonly (ControllerButtons Source, ControllerButtons Target)[] _maps;

    public ButtonRemapStage(params (ControllerButtons Source, ControllerButtons Target)[] maps)
    {
        foreach (var (source, _) in maps)
            if (BitOperations.PopCount((uint)source) != 1)
                throw new ArgumentException("Cada 'Source' debe ser un solo botón.", nameof(maps));

        _maps = [.. maps];
    }

    public ControllerState Process(in ControllerState input)
    {
        ControllerButtons original = input.Buttons;
        ControllerButtons result = original;

        foreach (var (source, _) in _maps) result &= ~source;                 // quita los botones remapeados
        foreach (var (source, target) in _maps)
            if ((original & source) != 0) result |= target;                   // pone sus destinos

        return input with { Buttons = result };
    }
}