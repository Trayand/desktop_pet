namespace DesktopPet.Core.Prank;

public enum CursorReleaseReason { Cap, HardMove, AnyInput, GateDenied, SetFailed, ReadFailed, Panic, Paused, Fullscreen, Locked, Hidden, Disposed }

public enum CursorStartCheck { Ok, NotIdle, ForegroundUnsafe, CursorOffMonitor, TargetOffMonitor, ButtonDown, PortFailed }

public sealed record CursorGrabTick(bool Active, CursorReleaseReason? Released);

/// <summary>
/// Pure cursor-grab state machine (PRANK-05, D-04). The pull is a repeated cursor-position
/// set toward the pet; the cursor is never confined and no hook is installed. The caller
/// supplies the 33 ms cadence; this class owns no thread or timer.
///
/// Release order inside a tick (safest release wins): gate, cap, read failure, hard move,
/// input change, then pull.
///
/// Open item C-1 (whether our own position set changes the system last-input tick) is
/// UNVERIFIED. The design is therefore robust to both answers: the input baseline is
/// re-read after every own set, and key/button state is checked directly.
/// </summary>
public sealed class CursorGrabMachine
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(33);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(2.0);
    public static readonly TimeSpan MinIdle = TimeSpan.FromSeconds(10);
    public const int HardMovePx = 16;
    public const int PullStepPx = 6;

    private readonly ICursorPort _cursor;
    private readonly IForegroundProbe _probe;
    private readonly IPrankClock _clock;

    private PxPoint _target;
    private PxPoint _lastPos;
    private uint _baseline;
    private TimeSpan _startedAt;

    public CursorGrabMachine(ICursorPort cursor, IForegroundProbe probe, IPrankClock clock)
    {
        _cursor = cursor;
        _probe = probe;
        _clock = clock;
    }

    public bool Active { get; private set; }

    public CursorStartCheck Begin(PxPoint target, PxRect monitorWork)
    {
        if (Active) return CursorStartCheck.Ok;
        if (!_cursor.TryGetIdle(out var idle)) return CursorStartCheck.PortFailed;
        if (idle < MinIdle) return CursorStartCheck.NotIdle;
        if (_probe.Probe() != ForegroundState.Safe) return CursorStartCheck.ForegroundUnsafe;
        if (!_cursor.TryGetPos(out var pos)) return CursorStartCheck.PortFailed;
        if (!monitorWork.Contains(pos)) return CursorStartCheck.CursorOffMonitor;
        if (!monitorWork.Contains(target)) return CursorStartCheck.TargetOffMonitor;
        if (_cursor.PrimaryButtonDown() || _cursor.AnyKeyDown()) return CursorStartCheck.ButtonDown;
        if (!_cursor.TryGetLastInputTick(out var tick)) return CursorStartCheck.PortFailed;

        _target = target;
        _lastPos = pos;
        _baseline = tick;
        _startedAt = _clock.Elapsed;
        Active = true;
        return CursorStartCheck.Ok;
    }

    /// <summary>Idempotent: returns true only for the call that actually ended an active grab.</summary>
    public bool Release(CursorReleaseReason r)
    {
        if (!Active) return false;
        Active = false;
        return true;
    }

    public CursorGrabTick Tick(bool gateAllowed)
    {
        if (!Active) return new CursorGrabTick(false, null);

        if (!gateAllowed) return End(CursorReleaseReason.GateDenied);
        if (_clock.Elapsed - _startedAt >= MaxDuration) return End(CursorReleaseReason.Cap);
        if (!_cursor.TryGetPos(out var pos)) return End(CursorReleaseReason.ReadFailed);

        long dx = pos.X - _lastPos.X, dy = pos.Y - _lastPos.Y;
        if (dx * dx + dy * dy >= (long)HardMovePx * HardMovePx) return End(CursorReleaseReason.HardMove);

        if (!_cursor.TryGetLastInputTick(out var tick)) return End(CursorReleaseReason.ReadFailed);
        if (tick != _baseline || _cursor.AnyKeyDown() || _cursor.PrimaryButtonDown())
            return End(CursorReleaseReason.AnyInput);

        var next = StepToward(pos, _target);
        if (next != pos)
        {
            if (!_cursor.TrySetPos(next.X, next.Y)) return End(CursorReleaseReason.SetFailed);
            // Our own set may bump the last-input tick (C-1 unverified): re-baseline.
            if (!_cursor.TryGetLastInputTick(out _baseline)) return End(CursorReleaseReason.ReadFailed);
        }
        _lastPos = next;
        return new CursorGrabTick(true, null);
    }

    private CursorGrabTick End(CursorReleaseReason r)
    {
        Active = false;
        return new CursorGrabTick(false, r);
    }

    private static PxPoint StepToward(PxPoint from, PxPoint to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist <= PullStepPx) return to;
        var k = PullStepPx / dist;
        return new PxPoint(from.X + (int)Math.Round(dx * k), from.Y + (int)Math.Round(dy * k));
    }
}
