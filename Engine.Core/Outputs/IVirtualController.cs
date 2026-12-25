using Engine.Core.State;

namespace Engine.Core.Output;

public interface IVirtualController : IDisposable
{
    /// <summary>El juego pide vibración (motor grande, motor pequeño). Llega en otro hilo.</summary>
    event Action<byte, byte>? RumbleRequested;

    void Connect();
    void Submit(in ControllerState state);
}