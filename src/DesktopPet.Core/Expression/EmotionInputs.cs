namespace DesktopPet.Core.Expression;

/// <summary>Everything the emotion model reads on one step. Level flags are re-sent every step while they hold.</summary>
public readonly record struct EmotionInputs(
    Needs Needs,
    bool IsAway,
    bool AwayLong,
    bool Held,
    TimeSpan HeldFor,
    double LandingImpactArt,
    bool AnnoyedNow,
    bool PettedRecently,
    bool ChaseActive,
    bool CursorNear,
    TimeSpan CursorNearFor,
    bool PlayArrived,
    bool EatCompleted,
    bool ThrownLanded);
