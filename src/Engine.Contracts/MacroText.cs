namespace Engine.Contracts;

/// <summary>Texto corto para escribir macros: "Cross 50; - 100; Cross+Circle 80".</summary>
public static class MacroText
{
    public static string Format(IEnumerable<MacroStepConfig>? steps) =>
        steps is null
            ? ""
            : string.Join("; ", steps.Select(s =>
                $"{(s.Buttons is { Count: > 0 } ? string.Join("+", s.Buttons) : "-")} {s.DurationMs}"));

    public static bool TryParse(string text, out List<MacroStepConfig> steps, out string error)
    {
        steps = [];
        error = "";

        foreach (string raw in text.Split(new[] { ';', '\n' },
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int space = raw.LastIndexOf(' ');
            if (space < 0)
            {
                error = $"Al paso «{raw}» le falta la duración en milisegundos (por ejemplo: {raw} 50).";
                return false;
            }

            string namePart = raw[..space].Trim();
            string msPart = raw[(space + 1)..].Trim();
            if (msPart.EndsWith("ms", StringComparison.OrdinalIgnoreCase)) msPart = msPart[..^2];

            if (!int.TryParse(msPart, out int ms) || ms is < 1 or > 10_000)
            {
                error = $"En «{raw}», la duración debe ser un número entre 1 y 10000 ms.";
                return false;
            }

            var buttons = new List<string>();
            bool isPause = namePart == "-"
                || namePart.Equals("esperar", StringComparison.OrdinalIgnoreCase)
                || namePart.Equals("wait", StringComparison.OrdinalIgnoreCase);

            if (!isPause)
            {
                foreach (string part in namePart.Split('+',
                             StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    string? canonical = ButtonNames.All.FirstOrDefault(
                        n => n.Equals(part, StringComparison.OrdinalIgnoreCase));
                    if (canonical is null)
                    {
                        error = $"«{part}» no es un botón conocido. Usa: {string.Join(", ", ButtonNames.All)}.";
                        return false;
                    }
                    buttons.Add(canonical);
                }
            }

            steps.Add(new MacroStepConfig { Buttons = buttons, DurationMs = ms });
        }

        if (steps.Count == 0) { error = "Escribe al menos un paso, por ejemplo: Cross 50."; return false; }
        if (steps.Count > 64) { error = "Máximo 64 pasos por macro."; return false; }
        return true;
    }
}