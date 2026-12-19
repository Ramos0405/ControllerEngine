using Engine.Core.State;

namespace Engine.Core.Pipeline;

public interface IPipelineStage
{
    ControllerState Process(in ControllerState input);
}