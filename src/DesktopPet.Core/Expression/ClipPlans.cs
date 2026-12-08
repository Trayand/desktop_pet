namespace DesktopPet.Core.Expression;

/// <summary>Standard clip plans. Names must come from ActionNames.All; builders do not validate pack contents.</summary>
public static class ClipPlans
{
    public const double TurnSeconds = 0.15;
    public const double MaxFidgetSeconds = 1.0;

    public static IReadOnlyList<ClipStep> Anticipation(string anim, double seconds)
        => new[] { new ClipStep(anim, seconds, FitToDuration: true) };

    public static IReadOnlyList<ClipStep> Landing(string anim, double stunSeconds)
        => new[] { new ClipStep(anim, stunSeconds, FitToDuration: true) };

    public static IReadOnlyList<ClipStep> Turn(string anim)
        => new[] { new ClipStep(anim, TurnSeconds, FitToDuration: true) };

    public static IReadOnlyList<ClipStep> Fidget(string anim, double naturalSeconds)
        => new[] { new ClipStep(anim, Math.Min(naturalSeconds, MaxFidgetSeconds), FitToDuration: true) };
}
