using DesktopPet.Core.Prank;

namespace DesktopPet.Core.Shell;

/// <summary>
/// Rate limit for icon sits (D-11): one per 10 min at Normal, Calm doubles, Chaotic halves but never
/// below <see cref="Floor"/>. Driven only by <see cref="IPrankClock"/>; no timers, threads or randomness.
/// </summary>
public sealed class IconPlayCadence
{
    public static readonly TimeSpan NormalInterval = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan CalmInterval = TimeSpan.FromMinutes(20);
    public static readonly TimeSpan ChaoticInterval = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan Floor = TimeSpan.FromMinutes(5);

    /// <summary>Claude's discretion: quiet period after app start or resume.</summary>
    public static readonly TimeSpan StartGrace = TimeSpan.FromSeconds(60);

    private readonly IPrankClock _clock;
    private ActivityLevel _activity = ActivityLevel.Normal;
    private TimeSpan? _lastStart;
    private TimeSpan _graceUntil;

    public IconPlayCadence(IPrankClock clock)
    {
        _clock = clock;
        _graceUntil = clock.Elapsed + StartGrace;
    }

    public static TimeSpan IntervalFor(ActivityLevel level)
    {
        var v = level switch
        {
            ActivityLevel.Calm => CalmInterval,
            ActivityLevel.Chaotic => ChaoticInterval,
            _ => NormalInterval,
        };
        return v < Floor ? Floor : v;
    }

    public void SetActivity(ActivityLevel level) => _activity = level;

    public void NoteAppStart() => _graceUntil = _clock.Elapsed + StartGrace;

    public void NoteResume() => _graceUntil = _clock.Elapsed + StartGrace;

    public void NoteStarted() => _lastStart = _clock.Elapsed;

    public bool IsDue() => UntilNext() == TimeSpan.Zero;

    /// <summary>Remaining wait, never negative; zero when due.</summary>
    public TimeSpan? UntilNext()
    {
        var due = _graceUntil;
        if (_lastStart is { } last)
        {
            var byInterval = last + IntervalFor(_activity);
            if (byInterval > due) due = byInterval;
        }
        var left = due - _clock.Elapsed;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }
}
