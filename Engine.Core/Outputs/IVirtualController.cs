using Engine.Core.State;

namespace Engine.Core.Output;

public interface IVirtualController : IDisposable
{
    void Connect();
    void Submit(in ControllerState state);
}