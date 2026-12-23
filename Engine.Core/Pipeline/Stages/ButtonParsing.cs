using System.Numerics;
using Engine.Core.State;

namespace Engine.Core.Pipeline.Stages;

internal static class ButtonParsing
{
    /// <summary>Convierte un nombre como "Cross" en un solo botón. Lanza ArgumentException si no es válido.</summary>
    public static ControllerButtons Single(string? name, string context)
    {
        if (!Enum.TryParse(name, ignoreCase: true, out ControllerButtons button)
            || button == ControllerButtons.None
            || BitOperations.PopCount((uint)button) != 1)
        {
            throw new ArgumentException($"Botón inválido en {context}: '{name}'.");
        }
        return button;
    }
}