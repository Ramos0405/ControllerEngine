namespace Engine.Core.Calibration;

public enum StickCalibrationPhase { Releases, Rim, Done }

/// <param name="RestSpread">Cuánto se aleja el reposo de su centro, según de dónde vuelva el stick.</param>
public sealed record StickCalibrationResult(
    float CenterX, float CenterY, float Deadzone, float OuterLimit, float RestSpread)
{
    /// <summary>Por encima de esto, el stick está gastado: ningún ajuste recupera esa precisión.</summary>
    public bool IsWorn => RestSpread > 0.12f;
}

/// <summary>
/// Mide un stick con los datos crudos del mando.
/// 1) Varias sueltas desde direcciones distintas: un stick no vuelve siempre al mismo punto, y esa dispersión
///    (no solo el temblor en reposo) es lo que la zona muerta interna tiene que cubrir.
/// 2) Giros por el borde: el sector que menos llega fija el límite exterior.
/// </summary>
public sealed class StickCalibrator
{
    public const int ReleasesNeeded = 8;
    private const int Sectors = 24, LapsNeeded = 2;
    private const float FlickMagnitude = 0.6f, RestMagnitude = 0.3f;
    private const double SettleSeconds = 0.15, RestSeconds = 0.2;
    private const float InnerMargin = 0.015f, OuterMargin = 0.98f;

    private readonly List<(float X, float Y)> _rest = [];
    private readonly float[] _reach = new float[Sectors];
    private readonly int[] _visits = new int[Sectors];
    private int _releases, _lastSector = -1;
    private bool _flicked;
    private double _restStart = -1;
    private readonly List<(float X, float Y)> _window = [];
    private float _centerX, _centerY, _spread;

    public StickCalibrationPhase Phase { get; private set; }
    public StickCalibrationResult? Result { get; private set; }

    /// <summary>Avance de la fase actual, de 0 a 1.</summary>
    public double Progress => Phase switch
    {
        StickCalibrationPhase.Releases => (double)_releases / ReleasesNeeded,
        StickCalibrationPhase.Rim => _visits.Sum(v => Math.Min(v, LapsNeeded)) / (double)(Sectors * LapsNeeded),
        _ => 1,
    };

    public int Releases => _releases;

    public void Add(float x, float y, double seconds)
    {
        if (Phase == StickCalibrationPhase.Releases) AddRelease(x, y, seconds);
        else if (Phase == StickCalibrationPhase.Rim) AddRim(x, y);
    }

    private void AddRelease(float x, float y, double now)
    {
        float m = MathF.Sqrt(x * x + y * y);
        if (m >= FlickMagnitude) _flicked = true;
        if (m > RestMagnitude || !_flicked) { _restStart = -1; _window.Clear(); return; }

        if (_restStart < 0) _restStart = now;
        if (now - _restStart < SettleSeconds) return; // el muelle todavía está rebotando
        _window.Add((x, y));
        if (now - _restStart < SettleSeconds + RestSeconds) return;

        _rest.AddRange(_window);
        _window.Clear();
        _flicked = false;
        _restStart = -1;
        if (++_releases < ReleasesNeeded) return;

        // Centro del rectángulo que contiene todos los reposos: minimiza la zona muerta necesaria.
        _centerX = (_rest.Min(p => p.X) + _rest.Max(p => p.X)) / 2f;
        _centerY = (_rest.Min(p => p.Y) + _rest.Max(p => p.Y)) / 2f;
        _spread = _rest.Max(p => MathF.Sqrt(Sq(p.X - _centerX) + Sq(p.Y - _centerY)));
        Phase = StickCalibrationPhase.Rim;
    }

    private void AddRim(float x, float y)
    {
        x = Pipeline.Stages.RadialMath.Recenter(x, _centerX);
        y = Pipeline.Stages.RadialMath.Recenter(y, _centerY);
        float m = MathF.Sqrt(x * x + y * y);
        if (m < FlickMagnitude) { _lastSector = -1; return; }

        int sector = (int)((MathF.Atan2(y, x) / MathF.Tau + 1f) * Sectors) % Sectors;
        _reach[sector] = MathF.Max(_reach[sector], m);
        if (sector != _lastSector) _visits[sector]++;
        _lastSector = sector;
        if (_visits.Any(v => v < LapsNeeded)) return;

        Result = new StickCalibrationResult(
            Math.Clamp(_centerX, -0.3f, 0.3f), Math.Clamp(_centerY, -0.3f, 0.3f),
            Math.Clamp(_spread + InnerMargin, 0.02f, 0.4f),
            Math.Clamp(_reach.Min() * OuterMargin, 0.6f, 1f),
            _spread);
        Phase = StickCalibrationPhase.Done;
    }

    private static float Sq(float v) => v * v;
}
