namespace Engine.Core.Calibration;

/// <param name="AcquisitionMs">Mediana del tiempo desde que aparece el blanco hasta entrar para quedarse.</param>
/// <param name="Dispersion">Error cuadrático medio al centro mientras lo mantienes, en % del radio del blanco.</param>
/// <param name="Variation">Desviación de los tiempos respecto de la media de su grupo (cercanos o lejanos), en %.</param>
/// <param name="Overshoots">Veces por blanco que entraste y te pasaste de largo.</param>
public sealed record AimTestResult(
    double AcquisitionMs, double Dispersion, double Variation, double Overshoots, int Missed, int Targets);

public enum AimTestPhase { WaitingRelease, Aiming, Holding, Finished }

/// <summary>
/// Campo de tiro: siempre los mismos blancos y en el mismo orden, para que dos sesiones sean comparables.
/// La mira gira a una velocidad proporcional al stick, como en un shooter. Las distancias están en "alturas de pantalla".
/// </summary>
public sealed class AimTest
{
    public const int TargetCount = 20;
    public const double Radius = 0.045, HalfWidth = 0.8, HalfHeight = 0.42;
    private const double FullSpeed = 1.4;          // por segundo, con el stick a fondo
    private const double DwellSeconds = 0.25;      // dentro este tiempo = adquirido
    private const double HoldSeconds = 0.75;       // desde la entrada, donde se mide la dispersión
    private const double TimeoutSeconds = 4, PauseSeconds = 0.4;

    private readonly (double X, double Y)[] _targets;
    private readonly double _gameDeadzone;
    private readonly List<(double Ms, bool Near)> _times = [];
    private readonly List<double> _errors = [];    // cuadrados, en radios
    private readonly List<double> _holdErrors = [];
    private double _time, _entered = -1;
    private int _overshoots, _missed;

    public AimTestPhase Phase { get; private set; }
    public int Index { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public (double X, double Y) Target => _targets[Math.Min(Index, TargetCount - 1)];
    public bool TargetVisible => Phase is AimTestPhase.Aiming or AimTestPhase.Holding;
    public AimTestResult? Result { get; private set; }

    /// <param name="gameDeadzone">Zona muerta que aplicaría el juego (0 a 0.3); sin ella, la anti-zona muerta no se puede evaluar.</param>
    public AimTest(double gameDeadzone)
    {
        _gameDeadzone = Math.Clamp(gameDeadzone, 0, 0.3);

        // Mitad microajustes y mitad giros, alternados, con ángulos repartidos por toda la pantalla.
        var random = new Random(20260);
        _targets = Enumerable.Range(0, TargetCount).Select(i =>
        {
            double angle = (i * 0.381966 + random.NextDouble() * 0.05) * Math.Tau;
            double distance = i % 2 == 0 ? 0.10 + random.NextDouble() * 0.06 : 0.30 + random.NextDouble() * 0.10;
            double stretch = i % 2 == 0 ? 1 : 1.8; // los lejanos, más a lo ancho
            return (Math.Cos(angle) * distance * stretch, Math.Sin(angle) * distance);
        }).ToArray();
    }

    /// <summary>Avanza la prueba con la salida del motor (lo que recibiría el juego).</summary>
    public void Update(double seconds, double stickX, double stickY)
    {
        if (Phase == AimTestPhase.Finished) return;

        double m = Math.Sqrt(stickX * stickX + stickY * stickY);
        double speed = m <= _gameDeadzone ? 0 : Math.Min((m - _gameDeadzone) / (1 - _gameDeadzone), 1);
        _time += seconds;

        if (Phase == AimTestPhase.WaitingRelease)
        {
            // Todos los intentos arrancan igual: mira al centro y stick suelto.
            X = Y = 0;
            if (m > 0.1) _time = 0;
            if (_time >= PauseSeconds) { Phase = AimTestPhase.Aiming; _time = 0; _entered = -1; }
            return;
        }

        if (m > 0)
        {
            X = Math.Clamp(X + stickX / m * speed * FullSpeed * seconds, -HalfWidth, HalfWidth);
            Y = Math.Clamp(Y + stickY / m * speed * FullSpeed * seconds, -HalfHeight, HalfHeight);
        }

        double dx = X - Target.X, dy = Y - Target.Y;
        double error = (dx * dx + dy * dy) / (Radius * Radius);
        bool inside = error <= 1;

        if (Phase == AimTestPhase.Aiming)
        {
            if (inside)
            {
                if (_entered < 0) { _entered = _time; _holdErrors.Clear(); }
                _holdErrors.Add(error);
                if (_time - _entered >= DwellSeconds) Phase = AimTestPhase.Holding;
            }
            else
            {
                if (_entered >= 0) { _overshoots++; _entered = -1; }
                if (_time >= TimeoutSeconds) { _missed++; Next(); }
            }
            return;
        }

        _holdErrors.Add(error);
        if (_time - _entered < HoldSeconds) return;
        _times.Add((_entered * 1000, Index % 2 == 0));
        _errors.AddRange(_holdErrors);
        Next();
    }

    private void Next()
    {
        _time = 0;
        Index++;
        Phase = Index < TargetCount ? AimTestPhase.WaitingRelease : AimTestPhase.Finished;
        if (Phase == AimTestPhase.Finished) Result = Summarize();
    }

    private AimTestResult Summarize()
    {
        if (_times.Count == 0) return new AimTestResult(0, 0, 0, (double)_overshoots / TargetCount, _missed, TargetCount);

        // Cada tiempo se compara con la media de su grupo: un blanco lejano tarda más, y eso no es inconsistencia.
        double variation = Math.Sqrt(_times.GroupBy(t => t.Near).SelectMany(g =>
        {
            double mean = Math.Max(g.Average(t => t.Ms), 1);
            return g.Select(t => Math.Pow(t.Ms / mean - 1, 2));
        }).Average()) * 100;
        return new AimTestResult(
            Median(_times.Select(t => t.Ms)), Math.Sqrt(_errors.Average()) * 100, variation,
            (double)_overshoots / TargetCount, _missed, TargetCount);
    }

    public static double Median(IEnumerable<double> values)
    {
        double[] v = values.Order().ToArray();
        return v.Length == 0 ? 0 : v.Length % 2 == 1 ? v[v.Length / 2] : (v[v.Length / 2 - 1] + v[v.Length / 2]) / 2;
    }
}
