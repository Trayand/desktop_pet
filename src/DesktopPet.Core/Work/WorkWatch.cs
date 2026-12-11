namespace DesktopPet.Core.Work;

/// <summary>On: the "React to how you work" setting is on AND Expressive animations is on. Level: the activity profile.</summary>
public readonly record struct WorkGates(bool On, ActivityLevel Level);

/// <summary>What the pets should do after one evaluation. Several can be set at once.</summary>
[Flags]
public enum WorkCue
{
    None = 0,
    /// <summary>A busy burst started (raw, no cooldown): a reading nap ends.</summary>
    BusyStarted = 1,
    /// <summary>Every awake pet gets excited ("!").</summary>
    Excited = 2,
    /// <summary>A long burst ended: a little cheer.</summary>
    Cheer = 4,
    /// <summary>One resting pet naps where it is.</summary>
    ReadingNap = 8,
    /// <summary>Every awake pet yawns and stretches once.</summary>
    BreakNudge = 16,
}

/// <summary>
/// "React to how you work": the busy burst, reading mode and break nudge driven by idle samples, plus the peek scheduler,
/// behind one switch. Samples come from the app's existing input polls (every 200 ms while you use the PC, every 15 s
/// otherwise; none while the pets are hidden, paused or the PC is locked), so this adds no wakeup of its own. Evaluation runs at
/// most once per <see cref="EvalInterval"/>. Calm runs only the peek and the break nudge. Off clears everything. Pure.
/// </summary>
public sealed class WorkWatch
{
    public static readonly TimeSpan EvalInterval = TimeSpan.FromSeconds(1);

    /// <summary>A longer gap between samples (pets hidden, paused, PC asleep) drops a running burst without a cheer.</summary>
    public static readonly TimeSpan SampleGap = TimeSpan.FromSeconds(60);

    private readonly ActivityRate _rate = new();
    private readonly BusyBurst _burst = new();
    private readonly ReadingDetector _reading = new();
    private readonly BreakNudge _break = new();
    private TimeSpan? _lastEval;
    private TimeSpan? _lastSample;
    private bool _on;

    public PeekScheduler Peek { get; } = new();

    public bool InBurst => _burst.InBurst;

    /// <summary>The foreground window changed (0 = none: the desktop, the taskbar). Only the opaque id is kept.</summary>
    public void NoteForeground(TimeSpan now, long windowId)
    {
        _reading.NoteForeground(now, windowId);
        Peek.NoteForeground(now, windowId);
    }

    public WorkCue Sample(TimeSpan now, uint idleMs, WorkGates gates)
    {
        if (!gates.On)
        {
            if (_on) Reset(now);
            return WorkCue.None;
        }
        _on = true;
        if (_lastSample is { } ls && now - ls >= SampleGap) _burst.Abort();
        _lastSample = now;
        _rate.Observe(now, idleMs);
        if (_lastEval is { } le && now - le < EvalInterval) return WorkCue.None;
        _lastEval = now;

        var cue = WorkCue.None;
        if (_break.Observe(now, idleMs)) cue |= WorkCue.BreakNudge;
        if (gates.Level == ActivityLevel.Calm)
        {
            _burst.Abort();
            return cue;
        }

        var b = _burst.Update(now, idleMs, _rate);
        if (b.Started)
        {
            cue |= WorkCue.BusyStarted;
            _reading.Restart(now);
        }
        if (b.Excited) cue |= WorkCue.Excited;
        if (b.Cheer) cue |= WorkCue.Cheer;
        if (!_burst.InBurst && _reading.Update(now, idleMs, _rate)) cue |= WorkCue.ReadingNap;
        return cue;
    }

    /// <summary>Forgets everything except the current foreground window (it is still in front when the feature comes back).</summary>
    public void Reset(TimeSpan now)
    {
        _on = false;
        _rate.Clear();
        _burst.Reset();
        _break.Reset();
        _lastEval = null;
        _lastSample = null;
        _reading.Reset(now);
        Peek.Reset(now);
    }
}
