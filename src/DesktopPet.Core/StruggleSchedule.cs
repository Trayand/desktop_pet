namespace DesktopPet.Core;

/// <summary>D-24 (struggle): burst timeline and jitter while the pet is held. Pure; time is passed in, randomness is injected.</summary>
public sealed class StruggleSchedule
{
    public const double OnsetMinS = 1.5, OnsetMaxS = 3.0, BurstS = 0.6, PauseMinS = 1.0, PauseMaxS = 3.0,
        RampS = 6.0, JitterHz = 12.0, JitterAmpArt = 6.0, MirrorFlipMs = 80.0;

    private readonly Random _rng;
    private double _start;
    private double _end;
    private double _lastHeld;

    public StruggleSchedule(Random rng)
    {
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        Begin();
    }

    /// <summary>New hold: re-samples the onset and clears bursts.</summary>
    public void Begin()
    {
        _start = _rng.NextDouble() * (OnsetMaxS - OnsetMinS) + OnsetMinS;
        _end = _start + BurstS;
        _lastHeld = 0;
        BurstActive = false;
    }

    /// <summary>Monotonic non-decreasing; earlier values than the last are ignored.</summary>
    public void Update(TimeSpan held)
    {
        double t = held.TotalSeconds;
        if (t < _lastHeld) return;
        _lastHeld = t;
        while (t >= _end)
        {
            _start = _end + _rng.NextDouble() * (PauseMaxS - PauseMinS) + PauseMinS;
            _end = _start + BurstS;
        }
        BurstActive = t >= _start;
    }

    public bool BurstActive { get; private set; }

    public double Intensity(TimeSpan held) => Math.Clamp(held.TotalSeconds / RampS, 0.0, 1.0);

    public double JitterOffsetArt(TimeSpan held, int opposeSign)
    {
        if (!BurstActive) return 0;
        double since = Math.Max(held.TotalSeconds - _start, 0);
        int sign = Math.Sign(opposeSign);
        return -sign * JitterAmpArt * Intensity(held) * Math.Sin(2 * Math.PI * JitterHz * since);
    }

    public bool MirrorFlipped(TimeSpan held)
    {
        if (!BurstActive) return false;
        double elapsedMs = Math.Max(held.TotalSeconds - _start, 0) * 1000.0;
        return (long)Math.Floor(elapsedMs / MirrorFlipMs) % 2 == 1;
    }

    /// <summary>Time to the next burst start (before/between bursts) or burst end (during one).</summary>
    public TimeSpan? UntilNextChange(TimeSpan held)
    {
        double t = held.TotalSeconds;
        double next = t < _start ? _start : _end;
        return TimeSpan.FromSeconds(Math.Max(next - t, 0));
    }
}
