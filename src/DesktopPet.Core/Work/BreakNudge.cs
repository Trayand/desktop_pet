namespace DesktopPet.Core.Work;

/// <summary>
/// Break nudge: <see cref="Stretch"/> of near-continuous activity (no pause of <see cref="BreakGap"/> or more, and no gap of that
/// length between samples) gives one nudge, then none for <see cref="Cooldown"/>. Pure: time and idle are arguments.
/// </summary>
public sealed class BreakNudge
{
    public static readonly TimeSpan Stretch = TimeSpan.FromMinutes(60);
    public static readonly TimeSpan BreakGap = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan Cooldown = TimeSpan.FromHours(2);

    private TimeSpan? _start;
    private TimeSpan? _lastSample;
    private TimeSpan? _lastNudge;

    public bool Observe(TimeSpan now, uint idleMs)
    {
        var idle = TimeSpan.FromMilliseconds(idleMs);
        if (_lastSample is { } ls && now - ls >= BreakGap) _start = null; // not watched that long (hidden, paused, locked): a break
        _lastSample = now;
        if (idle >= BreakGap)
        {
            _start = null;
            return false;
        }
        _start ??= now - idle;
        if (now - _start.Value < Stretch) return false;
        if (_lastNudge is { } last && now - last < Cooldown) return false;
        _lastNudge = now;
        return true;
    }

    public void Reset()
    {
        _start = null;
        _lastSample = null;
        _lastNudge = null;
    }
}
