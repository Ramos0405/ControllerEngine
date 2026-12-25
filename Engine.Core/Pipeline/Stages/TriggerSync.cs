using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

/// <summary>
/// El mando Xbox virtual solo mira el valor analógico de L2/R2. Cuando una etapa aprieta o suelta
/// esos botones, hay que mover también el analógico o el juego no se entera.
/// </summary>
internal static class TriggerSync
{
    public static ControllerState WithButtons(in ControllerState input, ControllerButtons buttons) => input with
    {
        Buttons = buttons,
        L2 = Sync(input.L2, input.Buttons, buttons, ControllerButtons.L2),
        R2 = Sync(input.R2, input.Buttons, buttons, ControllerButtons.R2),
    };

    private static float Sync(float value, ControllerButtons before, ControllerButtons after, ControllerButtons trigger)
    {
        bool was = (before & trigger) != 0, now = (after & trigger) != 0;
        return was == now ? value : now ? 1f : 0f;
    }
}
