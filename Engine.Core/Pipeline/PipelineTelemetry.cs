using System.Diagnostics;

namespace Engine.Core.Pipeline;

public readonly record struct TelemetrySnapshot(
    long Frames,
    double AvgProcessingMicros, double MaxProcessingMicros,
    double AvgIntervalMs, double MaxIntervalMs);

public sealed class PipelineTelemetry
{
    internal void BeginSession() => _lastInput = 0;
        private const int WindowFrames = 64;

    // Acumuladores: solo los toca el hilo de lectura.
    private int _count, _gapCount;
    private long _procSum, _procMax, _gapSum, _gapMax, _lastInput;

    // Resultados publicados para quien los quiera leer desde otro hilo.
    private long _frames;
    private double _avgProcUs, _maxProcUs, _avgGapMs, _maxGapMs;

    internal void Record(long inputTimestamp, long startTimestamp, long endTimestamp)
    {
        long proc = endTimestamp - startTimestamp;
        _procSum += proc;
        if (proc > _procMax) _procMax = proc;

        if (_lastInput != 0)
        {
            long gap = inputTimestamp - _lastInput;
            _gapSum += gap;
            _gapCount++;
            if (gap > _gapMax) _gapMax = gap;
        }
        _lastInput = inputTimestamp;

        if (++_count < WindowFrames) return;

        double toUs = 1_000_000.0 / Stopwatch.Frequency;
        double toMs = 1_000.0 / Stopwatch.Frequency;

        Volatile.Write(ref _avgProcUs, _procSum * toUs / _count);
        Volatile.Write(ref _maxProcUs, _procMax * toUs);
        Volatile.Write(ref _avgGapMs, _gapCount == 0 ? 0 : _gapSum * toMs / _gapCount);
        Volatile.Write(ref _maxGapMs, _gapMax * toMs);
        Volatile.Write(ref _frames, Volatile.Read(ref _frames) + _count);

        _count = _gapCount = 0;
        _procSum = _procMax = _gapSum = _gapMax = 0;
        
    }

    public TelemetrySnapshot Snapshot() => new(
        Volatile.Read(ref _frames),
        Volatile.Read(ref _avgProcUs), Volatile.Read(ref _maxProcUs),
        Volatile.Read(ref _avgGapMs), Volatile.Read(ref _maxGapMs));
}