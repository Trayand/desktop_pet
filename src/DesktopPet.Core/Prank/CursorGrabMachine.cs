namespace DesktopPet.Core.Prank;

public enum CursorReleaseReason
{
    Cap, HardMove, AnyInput, GateDenied, SetFailed, ReadFailed, Panic, Paused, Fullscreen, Locked, Hidden, Disposed,
    /// <summary>The pet finished its carry walk and let go.</summary>
    Dropped,
    /// <summary>The mouth left the cursor (pet picked up, stunned, removed, or too far for one bounded step).</summary>
    LostGrip,
    /// <summary>Before contact: the pet could not get to the cursor (wall, missed jump, interrupted).</summary>
    PetGaveUp,
    /// <summary>Before contact: the walk to the cursor took longer than <see cref="CursorGrabMachine.ApproachMax"/>.</summary>
    ApproachTimeout,
}

public enum CursorStartCheck { Ok, NotIdle, ForegroundUnsafe, CursorOffMonitor, TargetOffMonitor, ButtonDown, PortFailed, NoPet, Unreachable }

public enum CursorGrabPhase { Idle, Approach, Carry }

/// <param name="Carried">On the tick that ended the prank: true when the cursor had been in the pet's mouth.</param>
public sealed record CursorGrabTick(bool Active, CursorReleaseReason? Released, bool Carried = false);

/// <summary>
/// Pure cursor-prank state machine (PRANK-05, D-04). Owner feedback 2026-12-11: the cursor must never move "by itself". The
/// prank therefore has two phases:
/// <list type="number">
/// <item>Approach: the pet walks (or jumps) to the cursor. The cursor is NEVER moved here; any input, any cursor movement, a
/// gate denial, the pet giving up or <see cref="ApproachMax"/> ends the prank without a single position set.</item>
/// <item>Carry: starts only when the cursor is inside the pet's mouth grab zone. Each tick the cursor is set to the mouth, at
/// most <see cref="PullStepPx"/> per tick; a mouth farther than its lost-grip distance releases instead of teleporting. The
/// <see cref="MaxDuration"/> cap counts from contact.</item>
/// </list>
/// The cursor is never confined and no hook is installed. The caller supplies the 33 ms cadence; this class owns no thread or
/// timer. Release order inside a tick (safest release wins): gate, cap or approach timeout, read failure, hard move, input
/// change, pet state, then the step.
///
/// Open item C-1 (whether our own position set changes the system last-input tick) is UNVERIFIED. The design is therefore
/// robust to both answers: the input baseline is re-read after every own set, and key/button state is checked directly.
/// </summary>
public sealed class CursorGrabMachine
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(33);

    /// <summary>The carry (the only phase that moves the cursor) lasts at most this long.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(2.0);

    /// <summary>The walk to the cursor gives up after this long (the cursor has not moved during it).</summary>
    public static readonly TimeSpan ApproachMax = TimeSpan.FromSeconds(12);

    public static readonly TimeSpan MinIdle = TimeSpan.FromSeconds(10);
    public const int HardMovePx = 16;

    /// <summary>Most the cursor is moved in one tick while it follows the mouth (kept below <see cref="HardMovePx"/>).</summary>
    public const int PullStepPx = 12;

    private readonly ICursorPort _cursor;
    private readonly IForegroundProbe _probe;
    private readonly IPrankClock _clock;
    private readonly IPrankPet? _pet;

    private PxPoint _lastPos;
    private PxPoint? _prevMouth;
    private uint _baseline;
    private TimeSpan _approachAt;
    private TimeSpan _startedAt;

    public CursorGrabMachine(ICursorPort cursor, IForegroundProbe probe, IPrankClock clock, IPrankPet? pet = null)
    {
        _cursor = cursor;
        _probe = probe;
        _clock = clock;
        _pet = pet;
    }

    public CursorGrabPhase Phase { get; private set; }

    /// <summary>True from the start of the approach until the release (the prank is busy).</summary>
    public bool Active => Phase != CursorGrabPhase.Idle;

    /// <summary>True only while the cursor is in the pet's mouth (the only time it is moved).</summary>
    public bool Carrying => Phase == CursorGrabPhase.Carry;

    /// <param name="target">The pet's body point: it must be on the cursor's monitor work area.</param>
    public CursorStartCheck Begin(PxPoint target, PxRect monitorWork)
    {
        if (Active) return CursorStartCheck.Ok;
        if (_pet is null) return CursorStartCheck.NoPet;
        if (!_cursor.TryGetIdle(out var idle)) return CursorStartCheck.PortFailed;
        if (idle < MinIdle) return CursorStartCheck.NotIdle;
        if (_probe.Probe() != ForegroundState.Safe) return CursorStartCheck.ForegroundUnsafe;
        if (!_cursor.TryGetPos(out var pos)) return CursorStartCheck.PortFailed;
        if (!monitorWork.Contains(pos)) return CursorStartCheck.CursorOffMonitor;
        if (!monitorWork.Contains(target)) return CursorStartCheck.TargetOffMonitor;
        if (_cursor.PrimaryButtonDown() || _cursor.AnyKeyDown()) return CursorStartCheck.ButtonDown;
        if (!_cursor.TryGetLastInputTick(out var tick)) return CursorStartCheck.PortFailed;

        bool reachable;
        try { reachable = _pet.TryApproach(pos); }
        catch { reachable = false; }
        if (!reachable) return CursorStartCheck.Unreachable;

        _lastPos = pos;
        _prevMouth = null;
        _baseline = tick;
        _approachAt = _clock.Elapsed;
        Phase = CursorGrabPhase.Approach;
        return CursorStartCheck.Ok;
    }

    /// <summary>Idempotent: returns true only for the call that actually ended an active prank. Never moves the cursor.</summary>
    public bool Release(CursorReleaseReason r)
    {
        if (!Active) return false;
        End(r);
        return true;
    }

    public CursorGrabTick Tick(bool gateAllowed)
    {
        if (!Active) return new CursorGrabTick(false, null);

        if (!gateAllowed) return End(CursorReleaseReason.GateDenied);
        var now = _clock.Elapsed;
        if (Phase == CursorGrabPhase.Approach && now - _approachAt >= ApproachMax) return End(CursorReleaseReason.ApproachTimeout);
        if (Phase == CursorGrabPhase.Carry && now - _startedAt >= MaxDuration) return End(CursorReleaseReason.Cap);
        if (!_cursor.TryGetPos(out var pos)) return End(CursorReleaseReason.ReadFailed);

        long dx = pos.X - _lastPos.X, dy = pos.Y - _lastPos.Y;
        if (dx * dx + dy * dy >= (long)HardMovePx * HardMovePx) return End(CursorReleaseReason.HardMove);
        // Nothing of ours moves the cursor before contact, so any movement at all is the user's.
        if (Phase == CursorGrabPhase.Approach && pos != _lastPos) return End(CursorReleaseReason.AnyInput);

        if (!_cursor.TryGetLastInputTick(out var tick)) return End(CursorReleaseReason.ReadFailed);
        if (tick != _baseline || _cursor.AnyKeyDown() || _cursor.PrimaryButtonDown())
            return End(CursorReleaseReason.AnyInput);

        PrankPetState state;
        PrankMouth? mouth;
        try
        {
            state = _pet!.State;
            mouth = _pet.Mouth;
        }
        catch
        {
            return End(Phase == CursorGrabPhase.Carry ? CursorReleaseReason.LostGrip : CursorReleaseReason.PetGaveUp);
        }

        return Phase == CursorGrabPhase.Approach ? TickApproach(pos, state, mouth, now) : TickCarry(pos, state, mouth);
    }

    private CursorGrabTick TickApproach(PxPoint pos, PrankPetState state, PrankMouth? mouth, TimeSpan now)
    {
        if (state != PrankPetState.Approaching) return End(CursorReleaseReason.PetGaveUp);
        if (mouth is not { } m) return new CursorGrabTick(true, null);

        // Swept test: a mouth that passed through the zone between two ticks (a fast jump) still counts as contact.
        var from = _prevMouth ?? m.Point;
        _prevMouth = m.Point;
        if (!Touches(from, m.Point, pos, Math.Max(1, m.GrabRadiusPx))) return new CursorGrabTick(true, null);

        try { _pet!.BeginCarry(); }
        catch { return End(CursorReleaseReason.PetGaveUp); }
        Phase = CursorGrabPhase.Carry;
        _startedAt = now;
        return new CursorGrabTick(true, null);
    }

    private CursorGrabTick TickCarry(PxPoint pos, PrankPetState state, PrankMouth? mouth)
    {
        if (state == PrankPetState.Done) return End(CursorReleaseReason.Dropped);
        if (state != PrankPetState.Carrying || mouth is not { } m) return End(CursorReleaseReason.LostGrip);

        double gx = m.Point.X - pos.X, gy = m.Point.Y - pos.Y;
        var lost = Math.Max(HardMovePx, m.LostGripPx);
        if (gx * gx + gy * gy > (double)lost * lost) return End(CursorReleaseReason.LostGrip);

        var next = StepToward(pos, m.Point);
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
        var carried = Phase == CursorGrabPhase.Carry;
        Phase = CursorGrabPhase.Idle;
        _prevMouth = null;
        try { _pet?.End(r, carried); }
        catch { /* the release itself never depends on the pet */ }
        return new CursorGrabTick(false, r, carried);
    }

    /// <summary>True when the segment a..b passes within <paramref name="radius"/> of <paramref name="c"/>.</summary>
    internal static bool Touches(PxPoint a, PxPoint b, PxPoint c, int radius)
    {
        double abx = b.X - a.X, aby = b.Y - a.Y, acx = c.X - a.X, acy = c.Y - a.Y;
        var len2 = abx * abx + aby * aby;
        var t = len2 > 0 ? Math.Clamp((acx * abx + acy * aby) / len2, 0, 1) : 0;
        double px = a.X + t * abx - c.X, py = a.Y + t * aby - c.Y;
        return px * px + py * py <= (double)radius * radius;
    }

    private static PxPoint StepToward(PxPoint from, PxPoint to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist <= PullStepPx) return to;
        var k = PullStepPx / dist;
        // Truncated toward the start point, so a diagonal step never exceeds PullStepPx after rounding.
        return new PxPoint(from.X + (int)Math.Truncate(dx * k), from.Y + (int)Math.Truncate(dy * k));
    }
}
