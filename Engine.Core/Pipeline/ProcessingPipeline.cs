using Engine.Core.State;

namespace Engine.Core.Pipeline;

public sealed class ProcessingPipeline
{
    private readonly IPipelineStage[] _stages;

    public ProcessingPipeline(params IPipelineStage[] stages) => _stages = [.. stages];

    public ControllerState Process(in ControllerState input)
    {
        IPipelineStage[] stages = _stages;
        ControllerState current = input;

        for (int i = 0; i < stages.Length; i++)
        {
            ControllerState next = stages[i].Process(in current);
            current = next;
        }
        return current;
    }
}