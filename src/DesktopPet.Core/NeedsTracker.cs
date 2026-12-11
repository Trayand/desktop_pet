namespace DesktopPet.Core;

/// <summary>Stateful wall-clock needs tracker. Time is always injected; Core never reads a clock.</summary>
public sealed class NeedsTracker
{
    private const double MaxGapHours = NeedsMath.MaxOfflineHours;
    private const double SleepEnergyPerHour = 30;
    private const double SleepMaxMinutes = 60;
    private const double FeedAmount = 35;
    private const double PetAmount = 10;
    private const int PetMaxGrants = 3;
    private static readonly TimeSpan PetWindow = TimeSpan.FromMinutes(10);

    private readonly NeedsRates _rates;
    private readonly double _timeScale;
    private readonly Queue<DateTimeOffset> _petGrants = new();
    private DateTimeOffset _last;
    private double _sleepSeconds;
    private double? _napSeconds; // a timed house nap: only the timer wakes it, never the energy level

    public NeedsTracker(Needs initial, DateTimeOffset nowUtc, NeedsRates? rates = null, double timeScale = 1.0)
    {
        Current = initial.Clamped();
        _last = nowUtc;
        _rates = rates ?? NeedsRates.Default;
        _timeScale = double.IsNaN(timeScale) ? 1.0 : Math.Clamp(timeScale, 1.0, 600.0);
        Mode = NeedsMode.Awake;
    }

    public Needs Current { get; private set; }
    public NeedsMode Mode { get; private set; }
    // D-24: the seam is inert unless AttachSharedFood is called; the default is a private portion.
    private BowlFood _food = new();

    public bool HasFood => _food.HasFood;
    public DateTimeOffset? FoodPlacedUtc => _food.PlacedUtc;

    /// <summary>Shares one bowl portion with other trackers; replaces any local food state.</summary>
    public void AttachSharedFood(BowlFood food) => _food = food ?? throw new ArgumentNullException(nameof(food));

    /// <summary>Returns to a private, empty portion.</summary>
    public void DetachSharedFood() => _food = new BowlFood();

    public BowlFood BowlFood => _food;
    public bool SleepingInHouse { get; private set; }
    public bool SleepWakeDue { get; private set; }

    public void Advance(DateTimeOffset nowUtc)
    {
        var real = nowUtc - _last;
        _last = nowUtc;
        var remaining = real.TotalSeconds * _timeScale;
        if (double.IsNaN(remaining) || remaining <= 0) return;
        remaining = Math.Min(remaining, MaxGapHours * 3600);
        while (remaining > 1e-9)
        {
            var step = Math.Min(remaining, NeedsMath.MaxStepSeconds);
            remaining -= step;
            Step(step);
        }
    }

    private void Step(double seconds)
    {
        var dt = TimeSpan.FromSeconds(seconds);
        if (SleepingInHouse)
        {
            // Sleeping in the house: napping rates for hunger/happiness, energy at the house rate (D-03).
            var next = NeedsMath.Integrate(Current, dt, NeedsMode.Napping, _rates);
            var energy = Math.Clamp(Current.Energy + SleepEnergyPerHour * seconds / 3600.0, 0, 100);
            Current = next with { Energy = energy };
            _sleepSeconds += seconds;
            var due = _napSeconds is { } nap
                ? _sleepSeconds >= nap - 1e-6
                : Current.Energy >= NeedsThresholds.SleepWake || _sleepSeconds >= SleepMaxMinutes * 60 - 1e-6;
            if (due)
                SleepWakeDue = true;
        }
        else
        {
            Current = NeedsMath.Integrate(Current, dt, Mode, _rates);
        }
    }

    public void SetMode(DateTimeOffset nowUtc, NeedsMode mode)
    {
        Advance(nowUtc);
        Mode = mode;
    }

    public void PlaceFood(DateTimeOffset nowUtc)
    {
        _food.Place(nowUtc);
    }

    /// <returns>True when food existed and has now expired (D-12: 30 minutes).</returns>
    public bool ExpireFood(DateTimeOffset nowUtc)
    {
        return _food.Expire(nowUtc);
    }

    public void Feed()
    {
        Current = Current with { Hunger = Math.Min(100, Current.Hunger + FeedAmount) };
        _food.Take();
    }

    /// <summary>Toys (0.3.0): a treat. Hunger eases a little; the bowl is not touched (treats never replace it).</summary>
    public void Snack()
    {
        Current = Current with { Hunger = Math.Min(100, Current.Hunger + SnackAmount) };
    }

    /// <summary>How much a treat eases hunger (a bowl meal is 35).</summary>
    public const double SnackAmount = 8;

    /// <returns>False when the rolling 10 minute cap (+30) is reached (D-03).</returns>
    public bool Pet(DateTimeOffset nowUtc)
    {
        while (_petGrants.Count > 0 && nowUtc - _petGrants.Peek() >= PetWindow) _petGrants.Dequeue();
        if (_petGrants.Count >= PetMaxGrants) return false;
        _petGrants.Enqueue(nowUtc);
        Current = Current with { Happiness = Math.Min(100, Current.Happiness + PetAmount) };
        return true;
    }

    public void BeginSleep(DateTimeOffset nowUtc, TimeSpan? napLength = null)
    {
        Advance(nowUtc);
        _napSeconds = napLength?.TotalSeconds;
        SleepingInHouse = true;
        SleepWakeDue = false;
        _sleepSeconds = 0;
    }

    public void EndSleep(DateTimeOffset nowUtc)
    {
        Advance(nowUtc);
        SleepingInHouse = false;
        SleepWakeDue = false;
        _sleepSeconds = 0;
    }

    /// <summary>Real-time estimate until the sleep wake condition, null when not sleeping.</summary>
    public TimeSpan? UntilSleepWake()
    {
        if (!SleepingInHouse) return null;
        if (SleepWakeDue) return TimeSpan.Zero;
        if (_napSeconds is { } nap) return TimeSpan.FromSeconds(Math.Max(0, nap - _sleepSeconds) / _timeScale);
        var byEnergy = Math.Max(0, NeedsThresholds.SleepWake - Current.Energy) / SleepEnergyPerHour * 3600.0;
        var byTime = Math.Max(0, SleepMaxMinutes * 60 - _sleepSeconds);
        return TimeSpan.FromSeconds(Math.Min(byEnergy, byTime) / _timeScale);
    }

    /// <summary>
    /// Rebuilds a tracker from saved state. The closed gap is clamped to 0..8 h for the maths (T-05-01);
    /// closedGap reports the unclamped non-negative gap. The offline maths is never time-scaled.
    /// </summary>
    public static NeedsTracker Restore(Needs saved, DateTimeOffset? savedUtc, DateTimeOffset nowUtc,
        out TimeSpan closedGap, out bool welcomeBack, double timeScale = 1.0)
    {
        var rates = NeedsRates.Default;
        closedGap = TimeSpan.Zero;
        if (savedUtc is { } s && nowUtc > s) closedGap = nowUtc - s;
        welcomeBack = closedGap >= TimeSpan.FromHours(1);
        var gap = closedGap.TotalHours > MaxGapHours ? TimeSpan.FromHours(MaxGapHours) : closedGap;
        var needs = NeedsMath.OfflineDecay(saved.Clamped(), gap, rates);
        return new NeedsTracker(needs, nowUtc, rates, timeScale);
    }
}
