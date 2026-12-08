namespace DesktopPet.Core;

/// <summary>
/// Two-pass Revalidate debounce (D-29) plus clock-gap backstop (OVL-06). Single pending slot, no queue,
/// no allocation per call (threat T-03-12). Time is injected.
/// </summary>
public sealed class RevalidateSchedule
{
    public static readonly TimeSpan SecondPassDelay = TimeSpan.FromMilliseconds(2000);
    public static readonly TimeSpan GapSlack = TimeSpan.FromMilliseconds(2000);
    public static readonly TimeSpan ImmediateCoalesce = TimeSpan.FromMilliseconds(100);

    private TimeSpan? _pendingPass;
    private TimeSpan? _lastImmediate;
    private TimeSpan? _previousObservation;

    public static bool WantsRevalidate(WorldEvent e) => e switch
    {
        WorldEvent.PowerResume or WorldEvent.SessionUnlock or WorldEvent.DisplayChange
            or WorldEvent.DpiChange or WorldEvent.WorkAreaChange or WorldEvent.TaskbarCreated
            or WorldEvent.DisplayOn or WorldEvent.WindowsChanged or WorldEvent.ForegroundChanged => true,
        _ => false,
    };

    /// <returns>True when an immediate Revalidate run is due now.</returns>
    public bool Request(WorldEvent e, TimeSpan now)
    {
        if (!WantsRevalidate(e)) return false;
        _pendingPass = now + SecondPassDelay;
        if (_lastImmediate is { } last && now - last < ImmediateCoalesce) return false;
        _lastImmediate = now;
        return true;
    }

    public bool TakeDuePass(TimeSpan now)
    {
        if (_pendingPass is { } p && now >= p)
        {
            _pendingPass = null;
            return true;
        }
        return false;
    }

    public TimeSpan? UntilPass(TimeSpan now) =>
        _pendingPass is { } p ? (p - now > TimeSpan.Zero ? p - now : TimeSpan.Zero) : null;

    /// <returns>True when the gap since the previous tick exceeds the scheduled wait plus slack (missed resume).</returns>
    public bool ObserveTick(TimeSpan now, TimeSpan? scheduledWait)
    {
        var prev = _previousObservation;
        _previousObservation = now;
        if (prev is not { } p || scheduledWait is not { } w) return false;
        return now - p > w + GapSlack;
    }

    public void Clear()
    {
        _pendingPass = null;
        _lastImmediate = null;
        _previousObservation = null;
    }
}
