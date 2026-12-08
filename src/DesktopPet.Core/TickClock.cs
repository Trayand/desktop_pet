namespace DesktopPet.Core;

/// <summary>dt source with reset (D-31: resume/unlock reset the clock, no catch-up). Time is injected.</summary>
public sealed class TickClock
{
    private TimeSpan? _previous;

    public double NextDtSeconds(TimeSpan now)
    {
        double dt = _previous is { } p ? Math.Max(0, (now - p).TotalSeconds) : 0;
        _previous = now;
        return dt;
    }

    public void Reset() => _previous = null;
}
