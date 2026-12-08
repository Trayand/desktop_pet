using DesktopPet.Core.Prank;

namespace DesktopPet.Core.Shell;

/// <summary>What the controller feeds the director each normal tick. MayPlay is the whole gate (hidden, paused, panic, drag, fullscreen, nap/sleep).</summary>
public sealed record IconPlayInputs(
    bool MayPlay,
    PetFloor? Floor,
    long? FloorSurfaceId,
    IReadOnlyList<PxRect> Occluders,
    int PetSizePx,
    double Scale,
    bool Arrived,
    ActivityLevel Activity,
    double? PetCx = null);

/// <summary>What the controller should do this tick. All-default means do nothing.</summary>
public sealed record IconPlayDirective(
    bool TargetChanged,
    PropTarget? AgentTarget,
    PxPoint? GlideTo,
    string? Anim,
    bool FacingLeft,
    bool FastFrames,
    bool FreezeAgent,
    bool ReleaseToPhysics)
{
    public static readonly IconPlayDirective None = new(false, null, null, null, false, false, false, false);
}

/// <summary>
/// Pure director of the whole passive icon visit (ICON-01/02). Holds only the read-only reader; never logs.
/// Reads are bounded: one snapshot per 10 s when due, one position per second during a visit, and
/// ShellHealth blocks calls after repeated timeouts. Icons are sit targets only (D-17).
/// </summary>
public sealed class IconPlayDirector
{
    public static readonly TimeSpan SnapshotThrottle = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan PositionThrottle = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan NoTargetWait = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan GateRetry = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan VisitTick = TimeSpan.FromMilliseconds(100);
    public const int MovedTolerancePx = 4;

    private readonly IDesktopShellReader _reader;
    private readonly IconPlayCadence _cadence;
    private readonly IPrankClock _clock;
    private readonly Random _rng;

    private IconVisit? _visit;
    private IconTarget? _target;
    private PxPoint _initialPos;
    private bool _targetValid = true;
    private bool _targetAnnounced;
    private TimeSpan? _lastRead;
    private TimeSpan? _lastPosRead;
    private TimeSpan _retryAt;

    public IconPlayDirector(IDesktopShellReader reader, ShellHealth health, IconPlayCadence cadence, IPrankClock clock, Random rng)
    {
        _reader = reader;
        Health = health;
        _cadence = cadence;
        _clock = clock;
        _rng = rng;
    }

    public ShellHealth Health { get; }
    public DesktopSnapshot? LatestSnapshot { get; private set; }
    public bool VisitActive => _visit is not null;

    public IconPlayDirective Update(IconPlayInputs i)
    {
        _cadence.SetActivity(i.Activity);
        var now = _clock.Elapsed;
        return _visit is not null ? UpdateVisit(i, now) : TryStart(i, now);
    }

    private IconPlayDirective TryStart(IconPlayInputs i, TimeSpan now)
    {
        if (!Health.CanAttempt() || !_cadence.IsDue() || now < _retryAt) return IconPlayDirective.None;
        if (_lastRead is { } lr && now - lr < SnapshotThrottle) return IconPlayDirective.None;

        if (!i.MayPlay || i.Floor is null || i.FloorSurfaceId is not null || i.PetSizePx <= 0)
        {
            _retryAt = now + GateRetry; // due but not allowed: do not spin the loop
            return IconPlayDirective.None;
        }

        _lastRead = now;
        var r = _reader.ReadSnapshot();
        Health.Report(r);
        if (Health.NeedsInvalidate) _reader.Invalidate();
        if (!r.Ok) return IconPlayDirective.None;

        var snap = r.Snapshot!;
        LatestSnapshot = snap;
        if (snap.IconsHidden)
        {
            _retryAt = now + NoTargetWait;
            return IconPlayDirective.None;
        }

        var target = IconTargetPlanner.Pick(snap, i.Floor, i.Occluders, i.PetSizePx, i.Scale, _rng);
        if (target is null)
        {
            _retryAt = now + NoTargetWait;
            return IconPlayDirective.None;
        }

        var src = snap.Icons.First(x => x.NameHash == target.NameHash);
        _initialPos = new PxPoint(src.X, src.Y);
        _target = target;
        _targetValid = true;
        _targetAnnounced = false;
        _lastPosRead = now;
        _cadence.NoteStarted();
        // The pet walks right when it starts left of the icon (span centre when the pet x is not supplied).
        _visit = new IconVisit(target, petIsLeftOfIcon: (i.PetCx ?? (i.Floor.MinX + i.Floor.MaxX) / 2.0) <= target.CentreX, _rng);
        _visit.Step(now, new IconVisitInput(false, true, true)); // anchors the 30 s approach timeout
        return new IconPlayDirective(true, new PropTarget(target.CentreX, i.Floor.FeetY, null), null, null, false, false, false, false);
    }

    private IconPlayDirective UpdateVisit(IconPlayInputs i, TimeSpan now)
    {
        var visit = _visit!;
        var target = _target!;

        // Re-read this one icon at most once per second once the pet has arrived.
        bool afterApproach = _targetAnnounced || i.Arrived;
        if (afterApproach && Health.CanAttempt() && (_lastPosRead is null || now - _lastPosRead.Value >= PositionThrottle))
        {
            _lastPosRead = now;
            var p = _reader.ReadPosition(target.NameHash);
            if (!p.Ok)
            {
                _targetValid = false;
                if (p.Failure != ShellFailure.Refused) Health.Report(new ShellReadResult(p.Failure, null));
                if (Health.NeedsInvalidate) _reader.Invalidate();
            }
            else if (Math.Abs(p.Position!.Value.X - _initialPos.X) > MovedTolerancePx ||
                     Math.Abs(p.Position.Value.Y - _initialPos.Y) > MovedTolerancePx)
            {
                _targetValid = false;
            }
        }

        var step = visit.Step(now, new IconVisitInput(i.Arrived, _targetValid, i.MayPlay));

        if (step.ReleaseToPhysics || step.Phase == IconVisitPhase.Done)
        {
            Clear();
            return new IconPlayDirective(true, null, null, null, false, false, false, true);
        }

        if (step.Phase == IconVisitPhase.Approaching)
            return IconPlayDirective.None;

        _targetAnnounced = true;
        return new IconPlayDirective(false, null, step.GlideTo, step.Anim, step.FacingLeft, step.FastFrames, true, false);
    }

    /// <summary>Deadline for the loop slot: null when disabled until restart, small while a visit runs.</summary>
    public TimeSpan? UntilNext()
    {
        if (Health.UntilNextAttempt() is not { } health) return null;
        if (_visit is not null) return VisitTick;

        var now = _clock.Elapsed;
        var wait = _cadence.UntilNext() ?? TimeSpan.Zero;
        if (health > wait) wait = health;
        if (_retryAt - now > wait) wait = _retryAt - now;
        if (_lastRead is { } lr && lr + SnapshotThrottle - now > wait) wait = lr + SnapshotThrottle - now;
        return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
    }

    public void OnTaskbarCreated()
    {
        if (Health.State == ShellHealthState.DisabledUntilRestart) return;
        _reader.Invalidate();
        Health.OnTaskbarCreated();
        _ = Health.NeedsInvalidate; // consume the flag: Invalidate already done above
    }

    public void OnResume() => _cadence.NoteResume();

    /// <summary>Drops any visit silently (hide, pause, failure). The controller releases the agent.</summary>
    public void Reset()
    {
        Clear();
        _retryAt = _clock.Elapsed + GateRetry;
    }

    private void Clear()
    {
        _visit = null;
        _target = null;
        _targetValid = true;
        _targetAnnounced = false;
    }
}
