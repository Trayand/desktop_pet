namespace DesktopPet.Core.Playful;

/// <summary>
/// D-16: flags-only eligibility snapshot. The controller captures one at press time and one live at release.
/// <see cref="Blocked"/> is true when the pet is not grounded, the phase forbids a dodge, or any other flag is set.
/// </summary>
public readonly record struct DodgeEligibility(
    bool Grounded, bool PhaseAllowsDodge, bool Chasing, bool PressedOrDragging, bool PrankBusy,
    bool PanicLatched, bool Fullscreen, bool Hidden, bool Paused, bool Away,
    bool NappingOrSleepingOrEating, bool IconHold, bool Gliding, bool Frozen, bool AlreadyDodging)
{
    public bool Blocked =>
        !Grounded || !PhaseAllowsDodge || Chasing || PressedOrDragging || PrankBusy || PanicLatched
        || Fullscreen || Hidden || Paused || Away || NappingOrSleepingOrEating || IconHold
        || Gliding || Frozen || AlreadyDodging;
}

/// <summary>Direction is -1 left, +1 right, 0 when not a dodge.</summary>
public readonly record struct DodgeDecision(bool Dodge, int Direction)
{
    public static DodgeDecision None => new(false, 0);
}

/// <summary>D-02 / D-18 tuning. MinDodgeRunArt is in ART px (2 s at RunSpeedArt 130); free runs are SCREEN px, compare against MinDodgeRunArt * scale.</summary>
public static class DodgeTuning
{
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);
    public const int HourlyCap = 4;
    public const double MinDodgeRunArt = 260.0;
    public const double RunSeconds = 2.0;
    private static readonly TimeSpan HourWindow = TimeSpan.FromMinutes(60);
    internal static TimeSpan Window => HourWindow;

    public static double ChanceFor(ActivityLevel level) => level switch
    {
        ActivityLevel.Calm => 0.0,
        ActivityLevel.Chaotic => 1.0 / 2.0,
        ActivityLevel.Normal => 1.0 / 3.0,
        _ => 0.0,
    };
}

/// <summary>
/// D-17: pure dodge decision. No clock, no Win32, no UI. Every guard runs before the roll and the roll is the last step,
/// so a guard failure consumes no randomness. There is deliberately NO press entry point (G-A).
/// Decide never mutates cooldown state; <see cref="Commit"/> records an executed dodge (G-G: the controller commits only
/// when PetAgent.Dodge accepted).
/// </summary>
public sealed class DodgePolicy
{
    private TimeSpan? _lastDodge;
    private readonly Queue<TimeSpan> _recent = new();
    private bool _justDodged;

    public DodgeDecision Decide(
        TimeSpan now, bool enabled, ActivityLevel level,
        DodgeEligibility atPress, DodgeEligibility live,
        double freeRunLeftPx, double freeRunRightPx, double scale,
        bool cursorLeftOfPet, Random rng)
    {
        // 1. disabled or zero chance
        double chance = DodgeTuning.ChanceFor(level);
        if (!enabled || chance <= 0.0) return DodgeDecision.None;

        // 2. the plain click right after a dodge is always a normal click (G-B)
        if (_justDodged)
        {
            _justDodged = false;
            return DodgeDecision.None;
        }

        // 3. cooldown (G-C); a clock that went backwards also blocks
        if (_lastDodge is { } last && now - last < DodgeTuning.Cooldown) return DodgeDecision.None;

        // 4. hourly cap (G-C)
        while (_recent.Count > 0 && now - _recent.Peek() >= DodgeTuning.Window) _recent.Dequeue();
        if (_recent.Count >= DodgeTuning.HourlyCap) return DodgeDecision.None;

        // 5. eligibility at press and live
        if (atPress.Blocked || live.Blocked) return DodgeDecision.None;

        // 6. uncertainty (G-G)
        if (!double.IsFinite(scale) || scale <= 0.0 || !double.IsFinite(freeRunLeftPx) || !double.IsFinite(freeRunRightPx))
            return DodgeDecision.None;

        // 7. cornered (G-D)
        double need = DodgeTuning.MinDodgeRunArt * scale;
        bool leftRoom = freeRunLeftPx >= need;
        bool rightRoom = freeRunRightPx >= need;
        if (!leftRoom && !rightRoom) return DodgeDecision.None;

        // 8. the roll, last
        if (rng.NextDouble() >= chance) return DodgeDecision.None;

        // Direction: away from the cursor when that side has room (G-E), else the other side.
        int away = cursorLeftOfPet ? +1 : -1;
        bool awayHasRoom = away > 0 ? rightRoom : leftRoom;
        int dir = awayHasRoom ? away : -away;
        return new DodgeDecision(true, dir);
    }

    /// <summary>Record an executed dodge: starts the cooldown, counts toward the hourly cap, forces the next click to be a PetClick.</summary>
    public void Commit(TimeSpan now)
    {
        _lastDodge = now;
        _recent.Enqueue(now);
        _justDodged = true;
    }
}
