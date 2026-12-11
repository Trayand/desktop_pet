namespace DesktopPet.Core.Prank;

/// <summary>
/// Prank cadence rules. Pure: monotonic clock and Random are injected, no timers.
/// <para>
/// 2026-12-11 (owner report "turned every prank on, nothing happened in 10 minutes"): the old cadence fired the
/// cursor and window pranks at the very first idle moment after they were switched on (often unnoticed, while
/// Settings was still open) and then waited 20 to 30 minutes, and the icon prank waited 10 minutes after every
/// launch. The cadence is now:
/// </para>
/// <list type="bullet">
/// <item>Warm-up (<see cref="WarmUp"/>: Calm 3 min, Normal 90 s, Chaotic 45 s): a kind switched on waits this long,
/// so it never fires while Settings is still in front; the icon prank also waits this long after app start and
/// Resume (D-01, was 10 min). Kinds already on at launch need no warm-up for cursor and windows. So the first prank
/// comes about 1 to 3 minutes in, as soon as the user also leaves the PC alone for 10 s (the gate's idle rule).</item>
/// <item>Per-kind interval after a prank: Normal icons 8 / cursor 10 / windows 6 min; Calm x2; Chaotic floors
/// 4 / 5 / 3 min.</item>
/// <item>Breather: at least <see cref="Breather"/> between any two pranks of any kind (same values as the warm-up),
/// so two kinds never fire back to back.</item>
/// </list>
/// Jitter is ONE-SIDED: interval = base x [1.00, 1.10], so no interval is ever shorter than the minimum.
/// </summary>
public sealed class PrankScheduler
{
    /// <summary>D-02: delay before an icon is automatically returned to its home. Shared with the coordinator.</summary>
    public static readonly TimeSpan ReturnDelay = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan HardFloorIcons = TimeSpan.FromMinutes(4);
    public static readonly TimeSpan HardFloorCursor = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan HardFloorWindows = TimeSpan.FromMinutes(3);

    /// <summary>At most one shell write per this long, across all icons.</summary>
    public static readonly TimeSpan WriteSpacing = TimeSpan.FromSeconds(1);

    public const double MaxJitterFraction = 0.10;

    private readonly IPrankClock _clock;
    private readonly Random _rng;
    private readonly TimeSpan?[] _lastClaim = new TimeSpan?[3];
    private readonly TimeSpan?[] _enabledAt = new TimeSpan?[3];
    private readonly double[] _factor = { 1.0, 1.0, 1.0 };
    private ActivityLevel _level = ActivityLevel.Normal;
    private TimeSpan? _startedAt;
    private TimeSpan? _lastAny;
    private TimeSpan? _lastWrite;

    public PrankScheduler(IPrankClock clock, Random rng)
    {
        _clock = clock;
        _rng = rng;
    }

    /// <summary>Quiet period after app start, Resume, or a kind being switched on.</summary>
    public static TimeSpan WarmUp(ActivityLevel level) => level switch
    {
        ActivityLevel.Calm => TimeSpan.FromMinutes(3),
        ActivityLevel.Chaotic => TimeSpan.FromSeconds(45),
        _ => TimeSpan.FromSeconds(90),
    };

    /// <summary>Minimum gap between any two pranks (any kinds).</summary>
    public static TimeSpan Breather(ActivityLevel level) => WarmUp(level);

    public void SetActivity(ActivityLevel level) => _level = level;

    public void NoteAppStart() => _startedAt = _clock.Elapsed;

    public void NoteResume() => _startedAt = _clock.Elapsed;

    /// <summary>A kind was switched on (or was on at the first look after start): it gets its own warm-up.</summary>
    public void NoteEnabled(PrankKind kind) => _enabledAt[(int)kind] = _clock.Elapsed;

    /// <summary>True while the warm-up after start, Resume or switching on is what keeps this kind waiting.</summary>
    public bool InWarmUp(PrankKind kind) => _clock.Elapsed < WarmUpUntil(kind);

    /// <summary>The current (jittered, never below the minimum) interval for a kind.</summary>
    public TimeSpan IntervalFor(PrankKind kind)
    {
        var baseInterval = BaseInterval(kind, _level);
        return TimeSpan.FromTicks((long)Math.Round(baseInterval.Ticks * _factor[(int)kind]));
    }

    public bool IsDue(PrankKind kind) => Remaining(kind) <= TimeSpan.Zero;

    /// <summary>Time until this kind is due (zero when due now).</summary>
    public TimeSpan UntilDue(PrankKind kind)
    {
        var r = Remaining(kind);
        return r < TimeSpan.Zero ? TimeSpan.Zero : r;
    }

    public bool TryClaim(PrankKind kind)
    {
        if (!IsDue(kind)) return false;
        _lastClaim[(int)kind] = _clock.Elapsed;
        _lastAny = _clock.Elapsed;
        _factor[(int)kind] = 1.0 + MaxJitterFraction * _rng.NextDouble();
        return true;
    }

    /// <summary>Minimum time until any enabled kind is due (zero when one is due now); null when none enabled.</summary>
    public TimeSpan? UntilNext(IEnumerable<PrankKind> enabled)
    {
        TimeSpan? best = null;
        foreach (var k in enabled)
        {
            var r = UntilDue(k);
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

    private TimeSpan WarmUpUntil(PrankKind kind)
    {
        var w = WarmUp(_level);
        var until = TimeSpan.Zero;
        if (kind == PrankKind.Icons && _startedAt is { } s && s + w > until) until = s + w; // D-01: icons only
        if (_enabledAt[(int)kind] is { } e && e + w > until) until = e + w;
        return until;
    }

    private TimeSpan Remaining(PrankKind kind)
    {
        var now = _clock.Elapsed;
        var due = _lastClaim[(int)kind] is { } last ? last + IntervalFor(kind) : TimeSpan.Zero;
        var warm = WarmUpUntil(kind);
        if (warm > due) due = warm;
        if (_lastAny is { } any && any + Breather(_level) > due) due = any + Breather(_level);
        return due - now;
    }

    private static TimeSpan BaseInterval(PrankKind kind, ActivityLevel level)
    {
        var normal = kind switch
        {
            PrankKind.Icons => TimeSpan.FromMinutes(8),
            PrankKind.Cursor => TimeSpan.FromMinutes(10),
            _ => TimeSpan.FromMinutes(6),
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
