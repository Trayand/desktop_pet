namespace DesktopPet.Core.Prank;

/// <summary>
/// Prank cadence rules (D-01, D-04, D-05). Pure: monotonic clock and Random are injected, no timers.
/// Jitter is ONE-SIDED: interval = base x [1.00, 1.10], so no interval is ever shorter than the locked
/// minimum (Normal icons 15 / cursor 30 / windows 20 min; Calm x2; Chaotic floors 8 / 15 / 10 min).
/// </summary>
public sealed class PrankScheduler
{
    /// <summary>D-02: delay before an icon is automatically returned to its home. Shared with the coordinator.</summary>
    public static readonly TimeSpan ReturnDelay = TimeSpan.FromMinutes(2);

    /// <summary>D-01: no icon move within this long after app start or Resume.</summary>
    public static readonly TimeSpan IconStartGrace = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan HardFloorIcons = TimeSpan.FromMinutes(8);
    public static readonly TimeSpan HardFloorCursor = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan HardFloorWindows = TimeSpan.FromMinutes(10);

    /// <summary>At most one shell write per this long, across all icons.</summary>
    public static readonly TimeSpan WriteSpacing = TimeSpan.FromSeconds(1);

    public const double MaxJitterFraction = 0.10;

    private readonly IPrankClock _clock;
    private readonly Random _rng;
    private readonly TimeSpan?[] _lastClaim = new TimeSpan?[3];
    private readonly double[] _factor = { 1.0, 1.0, 1.0 };
    private ActivityLevel _level = ActivityLevel.Normal;
    private TimeSpan _graceUntil = TimeSpan.Zero;
    private TimeSpan? _lastWrite;

    public PrankScheduler(IPrankClock clock, Random rng)
    {
        _clock = clock;
        _rng = rng;
    }

    public void SetActivity(ActivityLevel level) => _level = level;

    public void NoteAppStart() => _graceUntil = _clock.Elapsed + IconStartGrace;

    public void NoteResume() => _graceUntil = _clock.Elapsed + IconStartGrace;

    /// <summary>The current (jittered, never below the locked minimum) interval for a kind.</summary>
    public TimeSpan IntervalFor(PrankKind kind)
    {
        var baseInterval = BaseInterval(kind, _level);
        return TimeSpan.FromTicks((long)Math.Round(baseInterval.Ticks * _factor[(int)kind]));
    }

    public bool IsDue(PrankKind kind) => Remaining(kind) <= TimeSpan.Zero;

    public bool TryClaim(PrankKind kind)
    {
        if (!IsDue(kind)) return false;
        _lastClaim[(int)kind] = _clock.Elapsed;
        _factor[(int)kind] = 1.0 + MaxJitterFraction * _rng.NextDouble();
        return true;
    }

    /// <summary>Minimum time until any enabled kind is due (zero when one is due now); null when none enabled.</summary>
    public TimeSpan? UntilNext(IEnumerable<PrankKind> enabled)
    {
        TimeSpan? best = null;
        foreach (var k in enabled)
        {
            var r = Remaining(k);
            if (r < TimeSpan.Zero) r = TimeSpan.Zero;
            if (best is null || r < best) best = r;
        }

        return best;
    }

    public bool TryReserveWrite()
    {
        var now = _clock.Elapsed;
        if (_lastWrite is { } last && now - last < WriteSpacing) return false;
        _lastWrite = now;
        return true;
    }

    private TimeSpan Remaining(PrankKind kind)
    {
        var now = _clock.Elapsed;
        var due = _lastClaim[(int)kind] is { } last ? last + IntervalFor(kind) : TimeSpan.Zero;
        if (kind == PrankKind.Icons && _graceUntil > due) due = _graceUntil;
        return due - now;
    }

    private static TimeSpan BaseInterval(PrankKind kind, ActivityLevel level)
    {
        var normal = kind switch
        {
            PrankKind.Icons => TimeSpan.FromMinutes(15),
            PrankKind.Cursor => TimeSpan.FromMinutes(30),
            _ => TimeSpan.FromMinutes(20),
        };

        return level switch
        {
            ActivityLevel.Calm => normal * 2,
            ActivityLevel.Chaotic => kind switch
            {
                PrankKind.Icons => HardFloorIcons,
                PrankKind.Cursor => HardFloorCursor,
                _ => HardFloorWindows,
            },
            _ => normal,
        };
    }
}
