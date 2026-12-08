namespace DesktopPet.Core;

/// <summary>
/// Single-slot enumeration debounce (D-10): 100 ms quiet, capped at 250 ms from the first request.
/// Pure and time-injected; the controller feeds UntilDue into the existing LoopPlanner slot (no timer here).
/// </summary>
public sealed class EnumerationDebounce
{
    public static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(100);
    public static readonly TimeSpan Cap = TimeSpan.FromMilliseconds(250);

    private TimeSpan? _first;
    private TimeSpan? _due;

    public bool IsPending => _due.HasValue;

    public void Request(TimeSpan now)
    {
        _first ??= now;
        var quiet = now + Quiet;
        var cap = _first.Value + Cap;
        _due = quiet < cap ? quiet : cap;
    }

    public void RequestAfter(TimeSpan now, TimeSpan delay)
    {
        var d = now + delay;
        _first ??= now;
        _due = _due is { } e && e < d ? e : d;
    }

    public TimeSpan? UntilDue(TimeSpan now) =>
        _due is { } d ? (d - now > TimeSpan.Zero ? d - now : TimeSpan.Zero) : null;

    public bool TakeDue(TimeSpan now)
    {
        if (_due is { } d && now >= d)
        {
            Clear();
            return true;
        }
        return false;
    }

    public void Clear()
    {
        _first = null;
        _due = null;
    }
}
