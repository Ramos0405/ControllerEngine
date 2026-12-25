using System.Diagnostics;
using Engine.Contracts;

namespace Engine.Core.Feedback;

/// <summary>
/// Manda la vibración, la luz y los gatillos al mando desde su propio hilo, para que una escritura lenta
/// (típico en Bluetooth) nunca retrase la lectura de los sticks. Si llegan cambios muy seguidos, solo va el último.
/// </summary>
public sealed class FeedbackChannel(IFeedbackReportBuilder builder)
{
    private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(8);
    private static readonly TimeSpan RumbleRefresh = TimeSpan.FromSeconds(1); // el mando corta la vibración si no se repite

    private readonly object _gate = new();
    private readonly AutoResetEvent _wake = new(false);
    private FeedbackState _wanted;
    private volatile bool _stopping;
    private Thread? _thread;

    public void Update(in FeedbackState state)
    {
        lock (_gate)
        {
            if (_wanted == state) return;
            _wanted = state;
        }
        _wake.Set();
    }

    internal void Start(Action<byte[]> write)
    {
        _thread = new Thread(() => Run(write)) { IsBackground = true, Name = "Salida al mando" };
        _thread.Start();
    }

    /// <summary>Apaga motores y gatillos, y espera a que termine el hilo.</summary>
    internal void Stop()
    {
        _stopping = true;
        _wake.Set();
        _thread?.Join(1500);
    }

    private void Run(Action<byte[]> write)
    {
        if (builder.BuildSetup() is { } setup) TryWrite(write, setup);

        FeedbackState? sent = null;
        long sentAt = 0;
        while (!_stopping)
        {
            FeedbackState wanted = Wanted();
            bool rumbling = (wanted.LargeMotor | wanted.SmallMotor) != 0;
            bool refresh = rumbling && Stopwatch.GetElapsedTime(sentAt) >= RumbleRefresh;

            if (sent != wanted || refresh)
            {
                // Si falla, se reintenta en la siguiente vuelta.
                sent = TryWrite(write, builder.Build(in wanted)) ? wanted : null;
                sentAt = Stopwatch.GetTimestamp();
                Thread.Sleep(MinInterval);
            }
            _wake.WaitOne(sent is null || rumbling ? 250 : 2000);
        }

        TriggerEffect off = new(TriggerEffectKind.Off, 0, 0);
        FeedbackState quiet = Wanted() with { LargeMotor = 0, SmallMotor = 0, LeftTrigger = off, RightTrigger = off };
        TryWrite(write, builder.Build(in quiet));
    }

    private FeedbackState Wanted() { lock (_gate) return _wanted; }

    private static bool TryWrite(Action<byte[]> write, byte[] report)
    {
        try { write(report); return true; }
        catch (Exception ex) when (ex is IOException or TimeoutException or ObjectDisposedException or InvalidOperationException)
        {
            return false; // el hilo de lectura es quien detecta la desconexión
        }
    }
}
