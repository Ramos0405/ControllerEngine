using Engine.Contracts;

namespace Engine.Core.Feedback;

public readonly record struct TriggerEffect(TriggerEffectKind Kind, float Start, float Strength);

/// <summary>Todo lo que el PC le manda al mando: motores, luz y gatillos.</summary>
public readonly record struct FeedbackState(
    byte LargeMotor, byte SmallMotor,
    byte Red, byte Green, byte Blue,
    TriggerEffect LeftTrigger, TriggerEffect RightTrigger);
