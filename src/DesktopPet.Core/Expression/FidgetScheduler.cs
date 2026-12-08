namespace DesktopPet.Core.Expression;

/// <summary>
/// Deterministic idle fidget timing. All time is the <c>now</c> argument; randomness is the injected Random.
/// </summary>
public sealed class FidgetScheduler
{
    public const double MinIntervalSeconds = 20;
    public const double MaxIntervalSeconds = 60;

    private readonly Random _rng;
    private TimeSpan? _due;
    private string? _last;

    public FidgetScheduler(Random rng) => _rng = rng ?? throw new ArgumentNullException(nameof(rng));

    public void Reset(TimeSpan now) => Schedule(now);

    /// <summary>Time until the next fidget is due (never negative), or null if never reset.</summary>
    public TimeSpan? UntilNext(TimeSpan now)
        => _due is { } d ? (d > now ? d - now : TimeSpan.Zero) : null;

    public string? TryStart(TimeSpan now, bool restingIdle, bool expressive, IReadOnlyList<string> availableFidgets)
    {
        if (_due is not { } due || now < due) return null;
        if (!restingIdle || !expressive) return null;

        if (availableFidgets is null || availableFidgets.Count == 0)
        {
            Schedule(now);
            return null;
        }

        var pool = availableFidgets;
        if (availableFidgets.Count >= 2 && _last is not null)
            pool = availableFidgets.Where(n => n != _last).ToList();
        if (pool.Count == 0) pool = availableFidgets;

        var pick = pool[_rng.Next(pool.Count)];
        _last = pick;
        Schedule(now);
        return pick;
    }

    private void Schedule(TimeSpan now)
        => _due = now + TimeSpan.FromSeconds(MinIntervalSeconds + _rng.NextDouble() * (MaxIntervalSeconds - MinIntervalSeconds));
}
