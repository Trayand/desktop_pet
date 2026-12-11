namespace DesktopPet.Core.Work;

/// <summary>
/// "React to how you work": which of the recent seconds had any input, derived only from the last-input timestamp the app
/// already reads (now minus the idle time). Each sample marks the second in which the last input happened, so a sample every
/// 200 ms while you type marks every second; a slower sample rate only undercounts. Pure: time and idle are arguments. Nothing
/// here is stored or logged; it lives in memory for at most <see cref="Capacity"/> seconds.
/// </summary>
public sealed class ActivityRate
{
    /// <summary>Seconds remembered (10 minutes: the longest window asked for is the 8-minute reading check).</summary>
    public const int Capacity = 600;

    private readonly long[] _stamp = new long[Capacity];

    public ActivityRate() => Clear();

    /// <summary>One idle reading taken at <paramref name="now"/>: the input second (now - idle) is marked active.</summary>
    public void Observe(TimeSpan now, uint idleMs)
    {
        var last = now - TimeSpan.FromMilliseconds(idleMs);
        if (last < TimeSpan.Zero || now - last >= TimeSpan.FromSeconds(Capacity)) return;
        var sec = SecondOf(last);
        _stamp[Slot(sec)] = sec;
    }

    /// <summary>Number of seconds with input among the <paramref name="window"/> seconds ending at <paramref name="now"/>.</summary>
    public int ActiveSeconds(TimeSpan now, TimeSpan window)
    {
        var n = WindowSeconds(window);
        var end = SecondOf(now);
        var count = 0;
        for (var s = end - n + 1; s <= end; s++)
            if (s >= 0 && _stamp[Slot(s)] == s) count++;
        return count;
    }

    /// <summary>Share (0..1) of the window's seconds that had input.</summary>
    public double Fraction(TimeSpan now, TimeSpan window)
    {
        var n = WindowSeconds(window);
        return n == 0 ? 0 : (double)ActiveSeconds(now, window) / n;
    }

    public void Clear() => Array.Fill(_stamp, -1L);

    private static int WindowSeconds(TimeSpan window) =>
        (int)Math.Clamp(Math.Round(window.TotalSeconds), 0, Capacity);

    private static long SecondOf(TimeSpan t) => (long)Math.Floor(t.TotalSeconds);

    private static int Slot(long sec) => (int)(sec % Capacity);
}
