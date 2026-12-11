namespace DesktopPet.Core.Work;

/// <summary>
/// Reading mode: the same foreground window for <see cref="Dwell"/> with sparse input (at least <see cref="MinActiveSeconds"/>
/// seconds with input, but in under <see cref="MaxFraction"/> of the seconds) and the user not close to away. Fires once per
/// foreground stretch, at most once per <see cref="Cooldown"/>. Only the window id (an opaque number) and when it came to the
/// front are kept, in memory. Pure.
/// </summary>
public sealed class ReadingDetector
{
    public static readonly TimeSpan Dwell = TimeSpan.FromMinutes(8);
    public const double MaxFraction = 0.25;
    public const int MinActiveSeconds = 3;
    /// <summary>Idle longer than this is "nearly away": the away nap handles it, not reading mode.</summary>
    public static readonly TimeSpan MaxIdle = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(20);

    private long _window;
    private TimeSpan _since;
    private bool _fired;
    private TimeSpan? _lastNap;

    /// <summary>A new foreground window (0 = none, such as the desktop) restarts the stretch.</summary>
    public void NoteForeground(TimeSpan now, long windowId)
    {
        if (windowId == _window) return;
        _window = windowId;
        _since = now;
        _fired = false;
    }

    /// <summary>Busy typing is not reading: the stretch starts again from <paramref name="now"/>.</summary>
    public void Restart(TimeSpan now)
    {
        _since = now;
        _fired = false;
    }

    public bool Update(TimeSpan now, uint idleMs, ActivityRate rate)
    {
        if (_window == 0 || _fired || now - _since < Dwell) return false;
        if (TimeSpan.FromMilliseconds(idleMs) >= MaxIdle) return false;
        if (_lastNap is { } last && now - last < Cooldown) return false;
        var active = rate.ActiveSeconds(now, Dwell);
        if (active < MinActiveSeconds || rate.Fraction(now, Dwell) >= MaxFraction) return false;
        _fired = true;
        _lastNap = now;
        return true;
    }

    /// <summary>Forgets the cooldown and restarts the stretch at <paramref name="now"/>; the foreground window is kept.</summary>
    public void Reset(TimeSpan now)
    {
        _since = now;
        _fired = false;
        _lastNap = null;
    }
}
