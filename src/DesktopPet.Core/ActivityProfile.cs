namespace DesktopPet.Core;

/// <summary>D-10: user-selectable activity level.</summary>
public enum ActivityLevel { Calm, Normal, Chaotic }

/// <summary>D-10: multipliers per activity level. Composes onto a NeedsBias via <c>with</c> (T-09); zeros stay zero.</summary>
public sealed record ActivityProfile(
    double WalkMultiplier, double RunMultiplier, double JumpMultiplier, double ChaseMultiplier,
    double LookMultiplier, double IdleDurationScale)
{
    public static ActivityProfile For(ActivityLevel level) => level switch
    {
        ActivityLevel.Calm => new(0.6, 0.3, 0.3, 0.5, 1.0, 1.5),
        ActivityLevel.Chaotic => new(1.2, 2.0, 2.0, 1.5, 1.0, 0.6),
        _ => new(1.0, 1.0, 1.0, 1.0, 1.0, 1.0),
    };

    public static ActivityLevel Parse(string? text)
    {
        if (string.Equals(text?.Trim(), "calm", StringComparison.OrdinalIgnoreCase)) return ActivityLevel.Calm;
        if (string.Equals(text?.Trim(), "chaotic", StringComparison.OrdinalIgnoreCase)) return ActivityLevel.Chaotic;
        return ActivityLevel.Normal;
    }

    public NeedsBias Apply(NeedsBias bias) => bias with
    {
        WalkMultiplier = bias.WalkMultiplier * WalkMultiplier,
        RunMultiplier = bias.RunMultiplier * RunMultiplier,
        JumpMultiplier = bias.JumpMultiplier * JumpMultiplier,
        ChaseMultiplier = bias.ChaseMultiplier * ChaseMultiplier,
        LookMultiplier = bias.LookMultiplier * LookMultiplier,
    };
}
