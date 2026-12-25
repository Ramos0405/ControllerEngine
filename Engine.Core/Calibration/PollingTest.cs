using System.Diagnostics;
using System.Text.Json;
using Engine.Contracts;
using Engine.Core.Configuration;
using Engine.Core.State;

namespace Engine.Core.Calibration;

/// <summary>
/// Mide cuántas veces por segundo llega de verdad un informe nuevo. Subir la frecuencia USB no sirve si el mando
/// repite datos, así que también se comparan su contador y el reloj de su sensor.
/// </summary>
public sealed class PollingTest(double seconds = PollingTest.DefaultSeconds)
{
    public const double DefaultSeconds = 10;
    private const double WarmUpSeconds = 0.5; // al empezar puede haber informes acumulados

    private readonly List<long> _gaps = new(16384); // sin reservar memoria en mitad de la medición
    private readonly TaskCompletionSource<PollingResult> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _start, _last;
    private ReportStamp? _lastStamp;
    private int _stamped, _repeated, _lost;

    public Task<PollingResult> Completed => _done.Task;

    /// <summary>Se llama en el hilo de lectura con cada informe.</summary>
    public void Add(in ControllerState s)
    {
        if (_done.Task.IsCompleted) return;
        if (_start == 0) _start = s.Timestamp;
        double elapsed = Seconds(s.Timestamp - _start);

        if (elapsed >= WarmUpSeconds && _last != 0)
        {
            _gaps.Add(s.Timestamp - _last);
            if (s.Stamp is { } now && _lastStamp is { } before)
            {
                _stamped++;
                if (now.SensorClock == before.SensorClock) _repeated++;
                _lost += Math.Max((byte)(now.Counter - before.Counter) - 1, 0);
            }
        }
        (_last, _lastStamp) = (s.Timestamp, s.Stamp);
        if (elapsed >= WarmUpSeconds + seconds && _gaps.Count > 0) _done.TrySetResult(Summarize());
    }

    private PollingResult Summarize()
    {
        _gaps.Sort();
        double Ms(int index) => Seconds(_gaps[Math.Min(index, _gaps.Count - 1)]) * 1000;
        return new PollingResult(
            DateTime.Now, _gaps.Count / Seconds(_gaps.Sum()),
            Ms(_gaps.Count / 2), Ms(_gaps.Count * 99 / 100), Ms(_gaps.Count - 1),
            _stamped == 0 ? null : 100.0 * _repeated / _stamped,
            _stamped == 0 ? null : 100.0 * _lost / (_stamped + _lost));
    }

    private static double Seconds(long ticks) => ticks / (double)Stopwatch.Frequency;
}

/// <summary>Mediciones guardadas en polling-tests.json, para comparar antes y después aunque reinicies.</summary>
public static class PollingHistory
{
    private const int MaxResults = 20;

    public static List<PollingResult> Load(string? folder = null)
    {
        try
        {
            string path = FilePath(folder);
            return File.Exists(path)
                ? (JsonSerializer.Deserialize<List<PollingResult?>>(File.ReadAllText(path), PipeProtocol.Json) ?? []).OfType<PollingResult>().ToList()
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    public static void Add(List<PollingResult> history, PollingResult result, string? folder = null)
    {
        history.Add(result);
        if (history.Count > MaxResults) history.RemoveRange(0, history.Count - MaxResults);

        string path = FilePath(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(history, PipeProtocol.Json));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    private static string FilePath(string? folder) => Path.Combine(folder ?? ConfigStore.DefaultFolder, "polling-tests.json");
}
