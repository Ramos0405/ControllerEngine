using System.Diagnostics;
using Engine.Contracts;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <summary>
/// Ejecuta secuencias de botones con tiempos. Usa la hora de cada lectura del mando como reloj,
/// así que no necesita hilos ni temporizadores (precisión: el intervalo entre lecturas, ~4 ms).
/// </summary>
public sealed class MacroStage : IPipelineStage
{
    private static readonly long MaxGapTicks = Stopwatch.Frequency / 2; // medio segundo

    private sealed class Runner
    {
        public ControllerButtons Trigger;
        public MacroMode Mode;
        public bool BlockTrigger;
        public ControllerButtons Controlled;               // botones que la macro "toma" mientras corre
        public ControllerButtons[] StepButtons = [];
        public long[] StepTicks = [];

        public bool Running, WasDown, Suppress;
        public int Index;
        public long StepStart, LastTimestamp;
    }

    private readonly Runner[] _runners;

    public MacroStage(IEnumerable<MacroConfig> macros)
    {
        var runners = new List<Runner>();
        foreach (MacroConfig macro in macros)
        {
            if (!Enum.IsDefined(macro.Mode))
                throw new ArgumentException($"La macro '{macro.Name}' tiene un modo inválido.");
            if (macro.Steps is null || macro.Steps.Count is < 1 or > 64)
                throw new ArgumentException($"La macro '{macro.Name}' debe tener entre 1 y 64 pasos.");

            var buttons = new ControllerButtons[macro.Steps.Count];
            var ticks = new long[macro.Steps.Count];
            ControllerButtons controlled = ControllerButtons.None;

            for (int i = 0; i < macro.Steps.Count; i++)
            {
                MacroStepConfig step = macro.Steps[i];
                if (step.DurationMs is < 1 or > 10_000)
                    throw new ArgumentException($"En la macro '{macro.Name}', cada paso debe durar entre 1 y 10000 ms.");

                ControllerButtons mask = ControllerButtons.None;
                foreach (string name in step.Buttons ?? [])
                    mask |= ButtonParsing.Single(name, $"la macro '{macro.Name}'");

                buttons[i] = mask;
                controlled |= mask;
                ticks[i] = Math.Max(1L, (long)(step.DurationMs * (double)Stopwatch.Frequency / 1000.0));
            }

            runners.Add(new Runner
            {
                Trigger = ButtonParsing.Single(macro.Trigger, $"el disparador de '{macro.Name}'"),
                Mode = macro.Mode,
                BlockTrigger = macro.BlockTrigger,
                Controlled = controlled,
                StepButtons = buttons,
                StepTicks = ticks,
            });
        }
        _runners = [.. runners];
    }

    public ControllerState Process(in ControllerState input)
    {
        ControllerButtons result = input.Buttons;
        long now = input.Timestamp;

        foreach (Runner r in _runners)
        {
            bool down = (input.Buttons & r.Trigger) != 0;
            bool pressedEdge = down && !r.WasDown;
            r.WasDown = down;

            // El disparador se oculta desde que lo aprietas hasta que lo sueltas.
            if (pressedEdge) r.Suppress = true;
            else if (!down) r.Suppress = false;

            switch (r.Mode)
            {
                case MacroMode.Once:
                    if (pressedEdge && !r.Running) Start(r, now);
                    break;

                case MacroMode.WhileHeld:
                    if (down)
                    {
                        r.Suppress = true;
                        if (!r.Running) Start(r, now);
                    }
                    else
                    {
                        r.Running = false;
                    }
                    break;

                case MacroMode.Toggle:
                    if (pressedEdge)
                    {
                        if (r.Running) r.Running = false;
                        else Start(r, now);
                    }
                    break;
            }

            if (r.Running) Advance(r, now);

            if (r.BlockTrigger && r.Suppress) result &= ~r.Trigger;
            if (r.Running) result = (result & ~r.Controlled) | r.StepButtons[r.Index];
        }

        return TriggerSync.WithButtons(in input, result);
    }

    private static void Start(Runner r, long now)
    {
        r.Running = true;
        r.Index = 0;
        r.StepStart = now;
        r.LastTimestamp = now;
    }

    private static void Advance(Runner r, long now)
    {
        long gap = now - r.LastTimestamp;
        r.LastTimestamp = now;
        if (gap > MaxGapTicks) r.StepStart += gap; // si el mando se "congeló", la macro espera

        long elapsed = now - r.StepStart;
        while (elapsed >= r.StepTicks[r.Index])
        {
            elapsed -= r.StepTicks[r.Index];
            r.StepStart += r.StepTicks[r.Index];
            r.Index++;

            if (r.Index >= r.StepTicks.Length)
            {
                if (r.Mode == MacroMode.Once) { r.Running = false; return; }
                r.Index = 0; // "Mientras mantengo" y "Alternar" repiten
            }
        }
    }
}