namespace Engine.UI;

public static class ButtonLook
{
    // El orden coincide con ButtonNames.All (y con los bits de ControllerButtons).
    public static readonly string[] Glyphs =
    [
        "✕", "○", "□", "△", "L1", "R1", "L2", "R2",
        "Share", "Options", "L3", "R3", "PS", "Touchpad", "Mute",
        "↑", "↓", "←", "→",
    ];

    public static readonly string[] Labels =
    [
        "✕ Cross", "○ Circle", "□ Square", "△ Triangle", "L1", "R1", "L2", "R2",
        "Share / Create", "Options", "L3 (clic stick izq.)", "R3 (clic stick der.)",
        "PS", "Touchpad", "Mute",
        "↑ Cruceta arriba", "↓ Cruceta abajo", "← Cruceta izquierda", "→ Cruceta derecha",
    ];
}