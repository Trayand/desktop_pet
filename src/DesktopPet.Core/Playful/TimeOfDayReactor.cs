namespace DesktopPet.Core.Playful;

/// <summary>
/// Morning (06:00) and night (22:00) greetings (D-06, D-20). A greeting fires only when Poll observes the
/// boundary crossing while running: there is no launch greeting, a suppressed boundary is dropped (never
/// deferred), and a boundary more than FireWindow old is dropped. State is in memory only. Pure: the clock
/// and the zone are injected.
/// </summary>
public sealed class TimeOfDayReactor
{
    public static readonly TimeSpan MorningAt = new(6, 0, 0);
    public static readonly TimeSpan NightAt = new(22, 0, 0);
    public static readonly TimeSpan FireWindow = TimeSpan.FromMinutes(15);

    private readonly TimeZoneInfo _zone;
    private readonly HashSet<(DateOnly Date, ReactionKind Kind)> _fired = new();
    private DateTimeOffset _handledThrough;

    public TimeOfDayReactor(DateTimeOffset startedAt, TimeZoneInfo? zone = null)
    {
        _zone = zone ?? TimeZoneInfo.Local;
        _handledThrough = startedAt;
    }

    public ReactionKind? Poll(DateTimeOffset now, bool suppressed)
    {
        // A clock that moved backwards has nothing new to handle and never rewinds the handled mark.
        if (now <= _handledThrough) return null;

        ReactionKind? result = null;
        Boundary? latest = null;
        foreach (var b in DueBoundaries(now))
        {
            if (latest is null || b.At > latest.Value.At) latest = b;
        }

        if (latest is { } l)
        {
            var key = (l.Date, l.Kind);
            // Every due boundary is consumed, fired or not, so a dropped one can never be re-fired.
            var alreadyFired = _fired.Contains(key);
            if (!alreadyFired && !suppressed && now - l.At <= FireWindow)
                result = l.Kind;
            foreach (var b in DueBoundaries(now)) _fired.Add((b.Date, b.Kind));
        }

        _handledThrough = now;
        return result;
    }

    /// <summary>
    /// Zero when an unhandled boundary at or before now exists; otherwise the real elapsed time to the next
    /// unhandled boundary (computed on instants, so DST changes do not shift it).
    /// </summary>
    public TimeSpan? UntilNextBoundary(DateTimeOffset now)
    {
        if (DueBoundaries(now).Any()) return TimeSpan.Zero;

        var from = now > _handledThrough ? now : _handledThrough;
        DateTimeOffset? next = null;
        foreach (var b in Boundaries(from))
        {
            if (b.At > from && (next is null || b.At < next.Value)) next = b.At;
        }
        return next is { } n ? n - now : null;
    }

    private IEnumerable<Boundary> DueBoundaries(DateTimeOffset now)
    {
        if (now <= _handledThrough) yield break;
        foreach (var b in Boundaries(now))
        {
            if (b.At > _handledThrough && b.At <= now) yield return b;
        }
    }

    // Boundaries on the local dates around the instant (yesterday .. tomorrow, and back to the handled mark
    // for gaps of up to a few days).
    private IEnumerable<Boundary> Boundaries(DateTimeOffset around)
    {
        var center = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(around, _zone).DateTime);
        var handledDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_handledThrough, _zone).DateTime);
        var first = handledDate < center ? handledDate : center;
        var floor = center.AddDays(-3);
        if (first < floor) first = floor;
        first = first.AddDays(-1);
        var last = center.AddDays(1);
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            yield return new Boundary(d, ReactionKind.MorningGreeting, LocalInstant(d, MorningAt));
            yield return new Boundary(d, ReactionKind.NightGreeting, LocalInstant(d, NightAt));
        }
    }

    private DateTimeOffset LocalInstant(DateOnly date, TimeSpan timeOfDay)
    {
        var local = date.ToDateTime(TimeOnly.FromTimeSpan(timeOfDay), DateTimeKind.Unspecified);
        // DST gap: use the first valid instant after the gap.
        for (var i = 0; i < 180 && _zone.IsInvalidTime(local); i++) local = local.AddMinutes(1);
        TimeSpan offset;
        if (_zone.IsAmbiguousTime(local))
        {
            // Ambiguous: the earlier instant, which carries the larger UTC offset.
            offset = _zone.GetAmbiguousTimeOffsets(local).Max();
        }
        else
        {
            offset = _zone.GetUtcOffset(local);
        }
        return new DateTimeOffset(local, offset);
    }

    private readonly record struct Boundary(DateOnly Date, ReactionKind Kind, DateTimeOffset At);
}
