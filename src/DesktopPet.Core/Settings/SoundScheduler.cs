namespace DesktopPet.Core.Settings;

/// <summary>
/// Rate limits for pet sounds. Pure: the caller passes the clock and the scheduler never starts a timer; snores and idle
/// calls are only checked from ticks that already run. Event sounds keep a short minimum gap so they don't keep cutting
/// each other off; ambient sounds (snore, idle call) also wait for a quiet moment. Not thread-safe (UI thread only).
/// </summary>
public sealed class SoundScheduler
{
    /// <summary>Two event sounds closer than this: the later one is dropped.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromMilliseconds(300);

    /// <summary>An ambient sound waits until nothing has played for this long.</summary>
    public static readonly TimeSpan AmbientQuiet = TimeSpan.FromSeconds(2);

    /// <summary>A pet calls at most once per this long (the first call comes at least this long after it is first seen awake).</summary>
    public static readonly TimeSpan IdleCallMinPerPet = TimeSpan.FromMinutes(5);

    /// <summary>Random extra wait on top of the per-pet minimum, so calls stay rare and irregular.</summary>
    public static readonly TimeSpan IdleCallSpread = TimeSpan.FromMinutes(10);

    /// <summary>No two idle calls (any pets) within this long.</summary>
    public static readonly TimeSpan IdleCallAcrossPets = TimeSpan.FromMinutes(1);

    /// <summary>A pet that wakes with an overdue call waits at least this long first.</summary>
    public static readonly TimeSpan IdleCallAfterWake = TimeSpan.FromSeconds(60);

    public static readonly TimeSpan SnoreMin = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan SnoreMax = TimeSpan.FromSeconds(40);

    private readonly Func<double> _random;
    private readonly Dictionary<int, TimeSpan> _nextCall = new();
    private readonly Dictionary<int, TimeSpan> _nextSnore = new();
    private TimeSpan? _lastAny;
    private TimeSpan? _lastCall;

    /// <param name="random">Returns a value in [0, 1). Null uses a shared Random.</param>
    public SoundScheduler(Func<double>? random = null) => _random = random ?? Random.Shared.NextDouble;

    /// <summary>An event sound: true (and recorded) unless another sound started less than MinGap ago.</summary>
    public bool TryEvent(TimeSpan now)
    {
        if (_lastAny is { } last && now - last < MinGap && now >= last) return false;
        _lastAny = now;
        return true;
    }

    /// <summary>
    /// Idle call check for one pet. True means "call now" and is recorded. A pet that is not awake keeps no call
    /// overdue: its next call moves to at least IdleCallAfterWake from now.
    /// </summary>
    public bool TryIdleCall(int petId, bool awake, TimeSpan now)
    {
        if (!_nextCall.TryGetValue(petId, out var due))
        {
            _nextCall[petId] = now + NextCallDelay();
            return false;
        }
        if (!awake)
        {
            if (due < now + IdleCallAfterWake) _nextCall[petId] = now + IdleCallAfterWake;
            return false;
        }
        if (now < due) return false;
        if (_lastCall is { } lc && now - lc < IdleCallAcrossPets) return false;
        if (!Quiet(now)) return false;
        _nextCall[petId] = now + NextCallDelay();
        _lastCall = now;
        _lastAny = now;
        return true;
    }

    /// <summary>
    /// Snore check for one pet. The first snore comes 20-40 s after the pet is first seen asleep, then one every 20-40 s.
    /// A pet that is not asleep forgets its snore timing.
    /// </summary>
    public bool TrySnore(int petId, bool asleep, TimeSpan now)
    {
        if (!asleep)
        {
            _nextSnore.Remove(petId);
            return false;
        }
        if (!_nextSnore.TryGetValue(petId, out var due))
        {
            _nextSnore[petId] = now + NextSnoreDelay();
            return false;
        }
        if (now < due || !Quiet(now)) return false;
        _nextSnore[petId] = now + NextSnoreDelay();
        _lastAny = now;
        return true;
    }

    /// <summary>A removed pet: drop its timings.</summary>
    public void Forget(int petId)
    {
        _nextCall.Remove(petId);
        _nextSnore.Remove(petId);
    }

    /// <summary>Sounds turned off (or blocked): forget everything, so turning them on starts fresh.</summary>
    public void Reset()
    {
        _nextCall.Clear();
        _nextSnore.Clear();
        _lastAny = null;
        _lastCall = null;
    }

    /// <summary>True when no timing is held at all (after Reset, or before anything was checked).</summary>
    public bool IsEmpty => _nextCall.Count == 0 && _nextSnore.Count == 0 && _lastAny is null && _lastCall is null;

    private bool Quiet(TimeSpan now) => _lastAny is not { } last || now - last >= AmbientQuiet || now < last;

    private TimeSpan NextCallDelay() => IdleCallMinPerPet + IdleCallSpread * Unit();

    private TimeSpan NextSnoreDelay() => SnoreMin + (SnoreMax - SnoreMin) * Unit();

    private double Unit()
    {
        var v = _random();
        return double.IsFinite(v) ? Math.Clamp(v, 0, 1) : 0;
    }
}

/// <summary>Why a sound does not play. MinGap comes from the scheduler, never from the gate.</summary>
public enum SoundSilence
{
    None, Off, VolumeZero, FullscreenApp, Paused, SystemPaused, PetHidden, Remote, MinGap,
}

/// <summary>Everything that may silence a sound. Lock and session disconnect arrive as SystemPaused.</summary>
public readonly record struct SoundGateInputs(
    bool Enabled,
    int Volume,
    bool Fullscreen,
    bool UserPaused,
    bool SystemPaused,
    bool PetHidden);

public static class SoundGate
{
    /// <summary>
    /// The first reason a sound may not play, or None. The remote-session probe is read last and only when every cheap
    /// gate is open, so sounds that are off never touch it. The status line and the skipped counter both read this.
    /// </summary>
    public static SoundSilence Check(in SoundGateInputs g, Func<bool> isRemoteSession)
    {
        if (!g.Enabled) return SoundSilence.Off;
        if (g.Volume <= 0) return SoundSilence.VolumeZero;
        if (g.Fullscreen) return SoundSilence.FullscreenApp;
        if (g.UserPaused) return SoundSilence.Paused;
        if (g.SystemPaused) return SoundSilence.SystemPaused;
        if (g.PetHidden) return SoundSilence.PetHidden;
        return isRemoteSession() ? SoundSilence.Remote : SoundSilence.None;
    }

    /// <summary>True when a sound may play.</summary>
    public static bool Allows(in SoundGateInputs g, Func<bool> isRemoteSession) =>
        Check(g, isRemoteSession) == SoundSilence.None;
}
