namespace DesktopPet.Core.Work;

/// <summary>What one busy-burst update decided. Started is raw (no cooldown); Excited and Cheer respect their cooldowns.</summary>
public readonly record struct BurstUpdate(bool Started, bool Excited, bool Ended, bool Cheer);

/// <summary>
/// Busy burst: input in at least <see cref="StartFraction"/> of the seconds over the last <see cref="Window"/> starts a burst
/// (the pets get excited, at most once per <see cref="ExcitedCooldown"/>). The burst ends after <see cref="EndIdle"/> without
/// input; a burst that lasted <see cref="LongBurst"/> or more ends with a little cheer (at most once per <see cref="CheerCooldown"/>).
/// Pure: time, idle and the rate are arguments.
/// </summary>
public sealed class BusyBurst
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(45);
    public const double StartFraction = 0.70;
    public static readonly TimeSpan EndIdle = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan LongBurst = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan ExcitedCooldown = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan CheerCooldown = TimeSpan.FromMinutes(15);

    private TimeSpan? _start;
    private TimeSpan? _lastExcited;
    private TimeSpan? _lastCheer;

    public bool InBurst => _start is not null;

    public BurstUpdate Update(TimeSpan now, uint idleMs, ActivityRate rate)
    {
        var idle = TimeSpan.FromMilliseconds(idleMs);
        if (_start is { } start)
        {
            if (idle < EndIdle) return default;
            _start = null;
            var length = now - idle - start;
            var cheer = length >= LongBurst && (_lastCheer is not { } c || now - c >= CheerCooldown);
            if (cheer) _lastCheer = now;
            return new BurstUpdate(false, false, true, cheer);
        }
        if (idle >= EndIdle || rate.Fraction(now, Window) < StartFraction) return default;
        _start = now - Window;
        var excited = _lastExcited is not { } e || now - e >= ExcitedCooldown;
        if (excited) _lastExcited = now;
        return new BurstUpdate(true, excited, false, false);
    }

    /// <summary>Drops a running burst without a cheer (a gap in sampling, the feature switched off). Cooldowns are kept.</summary>
    public void Abort() => _start = null;

    public void Reset()
    {
        _start = null;
        _lastExcited = null;
        _lastCheer = null;
    }
}
