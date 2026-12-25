using System.Text.Json;
using Engine.Contracts;
using Engine.Core.Configuration;

namespace Engine.Core.Calibration;

public sealed record AimSession(DateTime Date, string Profile, double GameDeadzone, AimTestResult Result);

/// <summary>Resumen de las sesiones de un perfil con la misma zona muerta de juego.</summary>
public sealed record AimSummary(string Profile, double GameDeadzone, int Sessions, AimTestResult Median);

/// <summary>Historial del campo de tiro, en aim-tests.json junto a los perfiles.</summary>
public static class AimHistory
{
    public const int SessionsToCompare = 3;
    private const int MaxSessions = 300;

    public static List<AimSession> Load(string? folder = null)
    {
        try
        {
            string path = FilePath(folder);
            if (!File.Exists(path)) return [];
            return (JsonSerializer.Deserialize<List<AimSession>>(File.ReadAllText(path), PipeProtocol.Json) ?? [])
                .Where(s => s is { Profile: not null, Result: not null }).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    public static void Add(List<AimSession> history, AimSession session, string? folder = null)
    {
        history.Add(session);
        if (history.Count > MaxSessions) history.RemoveRange(0, history.Count - MaxSessions);

        string path = FilePath(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(history, PipeProtocol.Json));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    /// <summary>Mediana de las últimas sesiones de cada perfil: una sola sesión buena no debe decidir.</summary>
    public static List<AimSummary> Summarize(IEnumerable<AimSession> history) => history
        .GroupBy(s => (s.Profile, s.GameDeadzone))
        .Select(g =>
        {
            AimTestResult[] last = g.OrderBy(s => s.Date).TakeLast(SessionsToCompare).Select(s => s.Result).ToArray();
            double Mid(Func<AimTestResult, double> f) => AimTest.Median(last.Select(f));
            return new AimSummary(g.Key.Profile, g.Key.GameDeadzone, g.Count(), new AimTestResult(
                Mid(r => r.AcquisitionMs), Mid(r => r.Dispersion), Mid(r => r.Variation), Mid(r => r.Overshoots),
                (int)Math.Round(Mid(r => r.Missed)), AimTest.TargetCount));
        })
        .OrderBy(s => s.GameDeadzone).ThenBy(s => s.Median.AcquisitionMs).ToList();

    private static string FilePath(string? folder) => Path.Combine(folder ?? ConfigStore.DefaultFolder, "aim-tests.json");
}
