namespace DesktopPet.Core.Expression;

/// <summary>
/// LIFE-03 / D-07: which logical grab action to show while the pet is held. The Phase 3 struggle schedule is untouched;
/// this only adds "grabbed" for the first 0.6 s of a hold and "dangling" for the steady hold. A burst always wins.
/// Pure: time is an argument.
/// </summary>
public static class GrabState
{
    public const double GrabbedSeconds = 0.6;

    public static string Action(TimeSpan heldFor, bool burstActive)
    {
        if (burstActive) return "struggle";
        return heldFor.TotalSeconds < GrabbedSeconds ? "grabbed" : "dangling";
    }

    /// <summary>Time left before the grabbed phase ends; null once it has ended.</summary>
    public static TimeSpan? UntilGrabbedEnds(TimeSpan heldFor)
    {
        var left = GrabbedSeconds - heldFor.TotalSeconds;
        return left > 0 ? TimeSpan.FromSeconds(left) : null;
    }
}
