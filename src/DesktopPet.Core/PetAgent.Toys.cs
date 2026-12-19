namespace DesktopPet.Core;

/// <summary>What the pet is doing with a toy (see <see cref="PetAgent.ToyMoveTo"/>).</summary>
public enum ToyPlayStage
{
    None,
    /// <summary>Running (or walking) to a toy point, or standing there (see <see cref="PetAgent.ToyArrived"/>).</summary>
    Move,
    /// <summary>Standing still, watching the toy.</summary>
    Watch,
    /// <summary>A pounce: a jump on the taskbar and windows, a pounce pose on the whole desktop.</summary>
    Pounce,
    /// <summary>Eating a treat, then a happy moment; ends by itself.</summary>
    Eat,
}

/// <summary>
/// Toys (0.3.0): the pet's part in the ball, laser and treat games. Like the cursor prank, toy play runs its own stages and skips
/// the normal phase handlers; the controller re-issues its order every tick. Orders renew a short lease: when they stop coming
/// (the toy was put away, the pet left the game) the pet goes back to its normal behaviour by itself. Any other reaction (picked
/// up, clicked, napping, frozen, mode switch) ends toy play through ClearReactions. No new clips: run, walk, jump, fall, idle, sit,
/// eat and happy only.
/// </summary>
public sealed partial class PetAgent
{
    /// <summary>Toy play ends this long after the last order.</summary>
    public const double ToyLeaseSeconds = 0.75;

    /// <summary>A toy point within this many art px counts as reached.</summary>
    public const double ToyArriveArt = 3;

    /// <summary>A free-roam goal is only re-aimed when the target moved more than this (art px), so arrival can latch.</summary>
    private const double ToyRetargetArt = 2;

    public const double ToyPounceSeconds = 0.6, ToyEatSeconds = 1.6, ToyHappySeconds = 1.2;

    private ToyPlayStage _toyStage;
    private double _toyLease;
    private bool _toyArrived;
    private double _toyPoseEnd;
    private double _toyHappyEnd;
    private double _toyGoalX = double.NaN, _toyGoalFeet = double.NaN;

    /// <summary>The pet's toy stage (None when it is not playing).</summary>
    public ToyPlayStage ToyPlay => _toyStage;

    /// <summary>The last move order ended: the point was reached, or an edge or wall stopped the walk.</summary>
    public bool ToyArrived => _toyStage == ToyPlayStage.Move && _toyArrived;

    /// <summary>The mouth offset (physical px) the toy moves use: forward from the body centre and up from the feet.</summary>
    public (double Forward, double Up) MouthOffset => (MouthFwd, MouthUp);

    /// <summary>
    /// Can the pet walk to a toy lying at (x, feetY)? Whole desktop: it lies in the pet's work area. Taskbar and windows: it lies on
    /// the pet's own floor or window top (same feet line, within a few px) with nothing in the way.
    /// </summary>
    public bool CanWalkToToy(double x, double feetY)
    {
        if (!double.IsFinite(x) || !double.IsFinite(feetY)) return false;
        if (FreeRoaming) return FreeRoam.SameArea(_sim.World, _sim.Cx, _sim.FeetY, x, feetY, _sim.SizePx);
        if (Math.Abs(feetY - _sim.FeetY) > SameFloorTolScale * _sim.Scale) return false;
        var gx = x - (x < _sim.Cx ? -1 : 1) * MouthFwd;
        return CanWalkTo(gx) || CanWalkTo(x);
    }

    /// <summary>Grounded, calm enough, not handled, not napping, eating or sleeping, not in a cursor prank.</summary>
    private bool ToyCanStart() => !_restOnly && !_frozen && _sim.State == MotionState.Grounded && Activity == PetActivity.None && _anim != "sleep"
        && !InCursorPrank && Phase is AgentPhase.Resting or AgentPhase.Walking or AgentPhase.Running or AgentPhase.Stunned;

    /// <summary>True when the pet can take a toy order now (it may already be playing).</summary>
    public bool ToyReady => _toyStage switch
    {
        ToyPlayStage.None => ToyCanStart(),
        ToyPlayStage.Move or ToyPlayStage.Watch => _sim.State == MotionState.Grounded && !_frozen,
        _ => false,
    };

    private bool EnterToy()
    {
        if (!ToyReady) return false;
        if (_toyStage == ToyPlayStage.None)
        {
            ClearReactions();
            _reachPending = false;
            _toyGoalX = double.NaN;
            _toyGoalFeet = double.NaN;
        }
        _toyLease = _now + ToyLeaseSeconds;
        return true;
    }

    /// <summary>
    /// Moves toward (x, y). With <paramref name="mouthAt"/> the MOUTH goes there (to pick a ball up, to reach the laser dot), else
    /// the feet. Taskbar and windows: along the pet's own floor, so only x counts. Run or walk. Refused (false) while busy.
    /// </summary>
    public bool ToyMoveTo(double x, double y, bool mouthAt, bool run)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !EnterToy()) return false;
        _toyStage = ToyPlayStage.Move;

        // Facing: toward the target, except when it is already within mouth reach (then keep facing, step back to line up).
        var dx0 = x - _sim.Cx;
        var face = mouthAt && Math.Abs(dx0) < MouthFwd * 1.2 ? (_facingLeft ? -1 : 1) : dx0 < 0 ? -1 : 1;
        var gx = mouthAt ? x - face * MouthFwd : x;
        var gy = FreeRoaming ? (mouthAt ? y + MouthUp : y) : _sim.FeetY;
        if (FreeRoaming) (gx, gy) = _sim.ClampFree(gx, gy);

        var dx = gx - _sim.Cx;
        var dy = FreeRoaming ? gy - _sim.FeetY : 0;
        var arrive = ToyArriveArt * _sim.Scale;
        _facingLeft = face < 0;
        if (Math.Sqrt(dx * dx + dy * dy) <= arrive)
        {
            ToyStand("idle");
            _toyArrived = true;
            return true;
        }

        var speed = run ? BehaviorSelector.RunSpeedArt : BehaviorSelector.WalkSpeedArt;
        if (FreeRoaming)
        {
            var moved = !double.IsFinite(_toyGoalX) || Math.Abs(gx - _toyGoalX) > ToyRetargetArt * _sim.Scale
                || Math.Abs(gy - _toyGoalFeet) > ToyRetargetArt * _sim.Scale;
            if (moved || !_sim.HasFreeGoal)
            {
                if (!moved && _toyArrived) { ToyStand("idle"); return true; } // already there; the goal was latched
                _sim.SetFreeGoal(gx, gy, speed);
                _toyGoalX = gx;
                _toyGoalFeet = gy;
            }
        }
        else
        {
            _walkDir = dx < 0 ? -1 : 1;
            _target = gx;
            _sim.SetWalkIntent(_walkDir * speed);
        }
        _toyArrived = false;
        Phase = run ? AgentPhase.Running : AgentPhase.Walking;
        SetAnim(run ? "run" : "walk");
        return true;
    }

    /// <summary>Stands still facing <paramref name="dir"/> (-1 left, +1 right, 0 keep) in a calm pose (idle or sit).</summary>
    public bool ToyWatch(int dir, string anim = "idle")
    {
        if (!EnterToy()) return false;
        _toyStage = ToyPlayStage.Watch;
        if (dir != 0) _facingLeft = dir < 0;
        ToyStand(anim is "sit" or "happy" ? anim : "idle");
        return true;
    }

    /// <summary>
    /// A pounce toward <paramref name="dir"/> (0 = straight up). Taskbar and windows: a real jump; whole desktop: a short pounce
    /// pose on the spot. Refused while busy or when the jump is impossible.
    /// </summary>
    public bool ToyPounce(int dir)
    {
        if (!EnterToy()) return false;
        _sim.SetWalkIntent(0);
        if (dir != 0) _facingLeft = dir < 0;
        if (FreeRoaming)
        {
            _toyStage = ToyPlayStage.Pounce;
            _toyPoseEnd = _now + ToyPounceSeconds;
            _toyLease = _toyPoseEnd + ToyLeaseSeconds;
            ToyPose("jump", _toyPoseEnd);
            return true;
        }
        if (!JumpFromTakeoff(dir)) { ToyStand("idle"); _toyStage = ToyPlayStage.Watch; return false; }
        _toyStage = ToyPlayStage.Pounce;
        _toyLease = _now + 3; // the flight ends the pounce; the lease only guards a stuck flight
        Phase = AgentPhase.Jumping;
        SetAnim("jump");
        return true;
    }

    /// <summary>Eats a treat (eat pose), then a short happy pose, then normal behaviour. Refused while busy.</summary>
    public bool ToyEat()
    {
        if (!EnterToy()) return false;
        _sim.SetWalkIntent(0);
        _toyStage = ToyPlayStage.Eat;
        _toyPoseEnd = _now + ToyEatSeconds;
        _toyHappyEnd = _toyPoseEnd + ToyHappySeconds;
        _toyLease = _toyHappyEnd + ToyLeaseSeconds;
        ToyPose("eat", _toyPoseEnd);
        return true;
    }

    /// <summary>Ends toy play now and resumes normal behaviour (no-op when not playing).</summary>
    public void EndToyPlay()
    {
        if (_toyStage == ToyPlayStage.None) return;
        _toyStage = ToyPlayStage.None;
        _toyArrived = false;
        _sim.SetWalkIntent(0);
        if (_frozen || Phase is AgentPhase.Held or AgentPhase.Frozen) return;
        if (_sim.State != MotionState.Grounded) { EnterFalling(); return; }
        _save = true;
        StartNext();
    }

    private void ToyStand(string anim)
    {
        _sim.SetWalkIntent(0); // also drops a free-roam goal
        ToyPose(anim, _now + ToyLeaseSeconds);
    }

    /// <summary>A still pose. Stunned (not Resting), so idle fidgets and looks cannot start over it; the end is always finite.</summary>
    private void ToyPose(string anim, double until)
    {
        _stunEnd = until;
        Phase = AgentPhase.Stunned;
        SetAnim(anim);
    }

    /// <summary>Runs the toy stages; true when this tick was handled here (the normal phase handlers are skipped).</summary>
    private bool TickToy(StepResult r)
    {
        if (_now > _toyLease)
        {
            EndToyPlay();
            return true;
        }
        switch (_toyStage)
        {
            case ToyPlayStage.Move:
                if (_sim.State != MotionState.Grounded)
                {
                    _toyStage = ToyPlayStage.None; // walked off an edge: an ordinary fall
                    EnterFalling();
                    return true;
                }
                if (Phase == AgentPhase.Stunned)
                {
                    _stunEnd = Math.Max(_stunEnd, _now + 0.1); // standing at the point until the next order
                    return true;
                }
                if ((r.Events & SimEvents.HitWall) != 0 || Reached())
                {
                    _toyArrived = true;
                    ToyStand("idle");
                }
                return true;
            case ToyPlayStage.Watch:
                if (_sim.State != MotionState.Grounded) { _toyStage = ToyPlayStage.None; EnterFalling(); return true; }
                _stunEnd = Math.Max(_stunEnd, _now + 0.1);
                return true;
            case ToyPlayStage.Pounce:
                if (FreeRoaming)
                {
                    if (_now >= _toyPoseEnd) { _toyStage = ToyPlayStage.Watch; ToyStand("idle"); }
                    return true;
                }
                if (_sim.State == MotionState.Climbing) _sim.EndClimb(0);
                if (FellPastTakeoff) { _toyStage = ToyPlayStage.None; EnterFalling(); return true; } // ADR 0023: glide
                if (_sim.State == MotionState.Airborne)
                {
                    if (_sim.Vy > 0) SetAnim("fall");
                    return true;
                }
                _toyStage = ToyPlayStage.Watch; // landed: stand until the next order
                _toyLease = _now + ToyLeaseSeconds;
                ToyStand("idle");
                return true;
            case ToyPlayStage.Eat:
                if (_now >= _toyHappyEnd) { EndToyPlay(); return true; }
                if (_now >= _toyPoseEnd && _anim != "happy") ToyPose("happy", _toyHappyEnd);
                return true;
            default:
                return false;
        }
    }
}
