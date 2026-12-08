namespace DesktopPet.Core;

public enum ReturnTier { None, Small, Long, Gone }

public readonly record struct ReturnGates(bool Held, bool FullscreenHidden, bool ActivityLow, bool BubblesOn);

public readonly record struct ReturnPlan(ReturnTier Tier, bool Happy, bool Excited, bool WelcomeBubble, bool Affection);

/// <summary>
/// FEEL-01 (D-01, D-02): maps the idle peak of a stretch to a greeting plan on return. Pure: time and idle are
/// arguments. The peak lives in memory only and is never exposed, formatted or logged.
/// </summary>
public sealed class AwayReturn
{
    public const uint SmallFromMs = 300000;
    public const uint LongAboveMs = 1800000;
    public const uint GoneAboveMs = 14400000;
    public static readonly TimeSpan MinGap = TimeSpan.FromMinutes(10);

    private uint _peak;
    private TimeSpan? _lastGreeting;

    public void Observe(uint idleMs)
    {
        if (idleMs > _peak) _peak = idleMs;
    }

    public ReturnPlan OnReturn(TimeSpan now, ReturnGates gates)
    {
        var peak = _peak;
        _peak = 0;
        var none = new ReturnPlan(ReturnTier.None, false, false, false, false);
        if (peak < SmallFromMs) return none;
        if (gates.Held || gates.FullscreenHidden) return none;
        if (_lastGreeting is { } last && now - last < MinGap) return none;

        var bubble = gates.BubblesOn && !gates.ActivityLow;
        ReturnPlan plan;
        if (peak > GoneAboveMs) plan = new ReturnPlan(ReturnTier.Gone, false, false, bubble, true);
        else if (peak > LongAboveMs) plan = new ReturnPlan(ReturnTier.Long, true, true, bubble, true);
        else plan = new ReturnPlan(ReturnTier.Small, true, false, false, true);
        _lastGreeting = now;
        return plan;
    }

    public void Reset()
    {
        _peak = 0;
        _lastGreeting = null;
    }
}
