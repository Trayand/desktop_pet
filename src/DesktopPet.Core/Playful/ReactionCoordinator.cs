using DesktopPet.Core;

namespace DesktopPet.Core.Playful;

/// <summary>Which coarse reactions the user has switched on (D-06, D-07, D-08). Windows is off by default.</summary>
public readonly record struct ReactionSettings(bool TimeOfDay, bool Battery, bool Windows);

/// <summary>
/// The D-14 gates: when ANY is true every reaction kind (bubbles and emotes) is silent. The controller fills it
/// from the same members the dodge snapshot reads.
/// </summary>
public readonly record struct ReactionGates(
    bool Fullscreen, bool Hidden, bool PanicLatched, bool Paused, bool Away, bool DraggingOrPressed, bool Gliding,
    bool NappingOrSleepingOrEating, bool PrankBusy, bool IconHold, bool Frozen)
{
    public bool Blocked =>
        Fullscreen || Hidden || PanicLatched || Paused || Away || DraggingOrPressed || Gliding
        || NappingOrSleepingOrEating || PrankBusy || IconHold || Frozen;
}

/// <summary>What to present for a granted reaction. A window burst is an emote only and never carries a bubble (D-08).</summary>
public readonly record struct ReactionPlan(ReactionKind Kind, BubbleKey? Bubble, Emote? Emote);

/// <summary>
/// Pure composition of the coarse reaction policies (D-17): time of day, low battery and new-window bursts,
/// behind the gates, the settings and the shared rolling budget. All clocks are injected; no text crosses it
/// (window ids are numbers, the battery reading is three bytes). The dodge is not part of it.
/// </summary>
public sealed class ReactionCoordinator
{
    /// <summary>The battery is read at most this often (D-22).</summary>
    public static readonly TimeSpan BatteryCache = TimeSpan.FromMinutes(5);

    private readonly TimeOfDayReactor _time;
    private readonly BatteryPolicy _battery = new();
    private readonly WindowIdTracker _ids = new();
    private readonly WindowBurstTracker _burst = new();
    private readonly ReactionLimiter _limiter = new();
    private TimeSpan? _lastBatteryRead;

    public ReactionCoordinator(DateTimeOffset startedAt, TimeZoneInfo? zone = null)
    {
        _time = new TimeOfDayReactor(startedAt, zone);
    }

    /// <summary>A boundary seen while a gate is closed or the setting is OFF is consumed and dropped, never deferred (D-06).</summary>
    public ReactionPlan? PollTime(DateTimeOffset localNow, TimeSpan mono, ReactionSettings s, ReactionGates g)
    {
        var kind = _time.Poll(localNow, suppressed: !s.TimeOfDay || g.Blocked);
        if (kind is not { } k) return null;
        return _limiter.TryAcquire(k, mono) ? PlanFor(k) : null;
    }

    /// <summary>
    /// The single loop deadline for time of day (D-20): null (no wake at all) when the setting is OFF or the pet is
    /// hidden or paused, otherwise the real time to the next unhandled 06:00 or 22:00. PollTime consumes every due
    /// boundary, so after it this is always positive.
    /// </summary>
    public TimeSpan? UntilReactionBoundary(DateTimeOffset localNow, ReactionSettings s, bool hidden, bool paused)
        => !s.TimeOfDay || hidden || paused ? null : _time.UntilNextBoundary(localNow);

    /// <summary>True at most once per 5 minutes, and only when the setting is ON and no gate is closed. A refusal does not start the window.</summary>
    public bool BatteryReadDue(TimeSpan mono, ReactionSettings s, ReactionGates g)
    {
        if (!s.Battery || g.Blocked) return false;
        if (_lastBatteryRead is { } last && mono - last < BatteryCache && mono >= last) return false;
        _lastBatteryRead = mono;
        return true;
    }

    public ReactionPlan? OnBatteryReading(BatteryReading r, TimeSpan mono, ReactionSettings s, ReactionGates g)
    {
        if (!s.Battery || g.Blocked) return null;
        if (!_battery.Poll(r)) return null;
        return _limiter.TryAcquire(ReactionKind.LowBattery, mono) ? PlanFor(ReactionKind.LowBattery) : null;
    }

    /// <summary>
    /// Ids are always remembered (so enabling the reaction later does not report old windows as new); they only
    /// count toward a burst while the setting is ON and no gate is closed.
    /// </summary>
    public ReactionPlan? OnWindows(IReadOnlyCollection<long> all, IReadOnlyCollection<long> countable, TimeSpan mono,
        ReactionSettings s, ReactionGates g)
    {
        var fresh = _ids.Observe(all, countable, mono);
        if (!s.Windows || g.Blocked) return null;
        if (!_burst.Observe(fresh, mono)) return null;
        return _limiter.TryAcquire(ReactionKind.WindowBurst, mono) ? PlanFor(ReactionKind.WindowBurst) : null;
    }

    /// <summary>
    /// A destroyed window id. The id is always forgotten; it only counts toward a close burst while the setting is
    /// ON and no gate is closed. Emote only, no bubble; shares the windows limiter with the open burst.
    /// </summary>
    public ReactionPlan? OnWindowClosed(long id, TimeSpan mono, ReactionSettings s, ReactionGates g)
    {
        var counted = _ids.NoteClosed(id, mono);
        if (!s.Windows || g.Blocked || !counted) return null;
        if (!_burst.ObserveClose(mono)) return null;
        return _limiter.TryAcquire(ReactionKind.WindowClosed, mono) ? PlanFor(ReactionKind.WindowClosed) : null;
    }

    public void NoteSettle(TimeSpan mono) => _ids.NoteSettle(mono);

    private static ReactionPlan PlanFor(ReactionKind kind) => kind switch
    {
        ReactionKind.MorningGreeting => new ReactionPlan(kind, BubbleKey.GoodMorning, null),
        ReactionKind.NightGreeting => new ReactionPlan(kind, BubbleKey.GoodNight, null),
        ReactionKind.LowBattery => new ReactionPlan(kind, BubbleKey.LowBattery, null),
        // WindowBurst and WindowClosed: emote only, never a bubble.
        _ => new ReactionPlan(kind, null, Emote.Exclaim),
    };
}
