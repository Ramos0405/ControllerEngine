using System.Diagnostics;
using System.Numerics;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <summary>Mientras mantienes un botón, lo aprieta y suelta solo a una frecuencia fija.</summary>
public sealed class TurboStage : IPipelineStage
{
    private struct Entry
    {
        public ControllerButtons Button;
        public long PeriodTicks, OnTicks, StartTicks;
        public bool WasDown;
    }

    private readonly Entry[] _entries;

    public TurboStage(IEnumerable<(ControllerButtons Button, float RateHz)> turbo)
    {
        var list = new List<Entry>();
        foreach (var (button, rate) in turbo)
        {
            if (BitOperations.PopCount((uint)button) != 1)
                throw new ArgumentException("Cada turbo debe ser de un solo botón.");
            if (!(rate >= 1f && rate <= 30f))
                throw new ArgumentOutOfRangeException(nameof(turbo), "La frecuencia del turbo debe estar entre 1 y 30 Hz.");

            long period = (long)(Stopwatch.Frequency / rate);
            list.Add(new Entry { Button = button, PeriodTicks = period, OnTicks = period / 2 });
        }
        _entries = [.. list];
    }

    public ControllerState Process(in ControllerState input)
    {
        ControllerButtons buttons = input.Buttons;
        long now = input.Timestamp;

        for (int i = 0; i < _entries.Length; i++)
        {
            ref Entry e = ref _entries[i];
            bool down = (input.Buttons & e.Button) != 0;

            if (down && !e.WasDown) e.StartTicks = now; // el primer apretón sale de inmediato
            e.WasDown = down;

            if (down && (now - e.StartTicks) % e.PeriodTicks >= e.OnTicks)
                buttons &= ~e.Button;                    // mitad "suelto" del ciclo
        }

        return TriggerSync.WithButtons(in input, buttons);
    }
}