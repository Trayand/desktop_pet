namespace DesktopPet.Core;

/// <summary>ADR-0018: the mouth <see cref="PetAgent.PinPrankMouth"/> expects for the pose about to be drawn.</summary>
public enum PrankPin { None, Frame, Steady }

/// <summary>Where the pet is in the cursor prank (see <see cref="PetAgent.BeginCursorPrank"/>).</summary>
public enum CursorPrankStage
{
    None,
    /// <summary>Walking (or running) so that its mouth ends at the cursor.</summary>
    Approach,
    /// <summary>Taskbar and windows only: a straight-up jump to a cursor above the mouth.</summary>
    Jump,
    /// <summary>Arrived with the mouth at the cursor, waiting a moment for the grab.</summary>
    Wait,
    /// <summary>Carrying the cursor: walking away with it.</summary>
    Carry,
    /// <summary>Carrying the cursor while in the air (a grab from a jump, or a step off an edge); the walk follows the landing.</summary>
    CarryAir,
    /// <summary>The carry walk is over; waiting for the prank to end.</summary>
    Done,
    /// <summary>The prank was given up or interrupted; normal behaviour already resumed.</summary>
    GaveUp,
}

/// <summary>
/// Owner feedback 2026-12-11: the cursor prank is the pet dragging the cursor, never the cursor moving on its own. This file holds
/// the pet's part: walk to the cursor (or, on the taskbar and windows, jump to it when it is above the mouth within jump reach),
/// wait for the grab, then walk away a few body lengths with the cursor in its mouth. The prank machine
/// (<see cref="Prank.CursorGrabMachine"/>) decides contact and moves the cursor; this class never touches the cursor.
/// Any other reaction (picked up, stunned, napping, frozen, mode switch) ends the prank through <see cref="ClearReactions"/>.
/// </summary>
public sealed partial class PetAgent
{
    /// <summary>Approach farther than this (art px) runs instead of walking; farther than the max is not attempted.</summary>
    public const double PrankRunFromArt = 150, PrankApproachMaxArt = 1200;

    /// <summary>The carry walk: speed, length in body widths, and the longest it may take (inside the 2 s carry cap).</summary>
    public const double PrankCarrySpeedArt = BehaviorSelector.RunSpeedArt, PrankCarryBodies = 3, PrankCarryMaxSeconds = 1.6;

    /// <summary>
    /// ADR-0012: the carry walk never goes faster than this on screen (physical px per second): 9 px per 33 ms prank tick, so the
    /// cursor (at most <see cref="Prank.CursorGrabMachine.PullStepPx"/> per tick) always keeps up with the mouth, with room left for
    /// the head's bob. Before 0.4.1 a large pet (200 % display scale with the 150 % pet size) or a fast species (the rabbit)
    /// walked away from the cursor it was carrying.
    /// </summary>
    public const double PrankCarryMaxPxPerSecond = 9 / 0.033;

    /// <summary>ADR-0012: after the grab the pet takes the run pose on the spot this long before it walks off with the cursor.</summary>
    public const double PrankGripSeconds = 0.15;

    /// <summary>The carry walk speed in art px per second for this pet's size and species pace (see <see cref="PrankCarryMaxPxPerSecond"/>).</summary>
    public double PrankCarrySpeedFor() =>
        Math.Min(PrankCarrySpeedArt, PrankCarryMaxPxPerSecond / Math.Max(1e-6, _sim.Scale * Math.Max(1e-6, _sim.SpeedScale)));

    /// <summary>Waits: for the grab after arriving, for the end after the carry walk, and the hold when there is no room to walk.</summary>
    public const double PrankWaitSeconds = 1.0, PrankDoneSeconds = 2.0, PrankHoldSeconds = 0.8, PrankCheerSeconds = 1.2;

    private CursorPrankStage _prankStage;
    private double _prankEnd;
    private bool _prankJump, _prankWalked, _prankHolding;
    private double _prankGoAt, _prankGoSpeed; // the carry walk waiting for the grip (speed 0: none pending)
    private double _mouthFwd = double.NaN, _mouthUp = double.NaN;

    /// <summary>ADR-0018: how fast the drawn pet eases back under its new mouth after the grip (screen px per second).</summary>
    public const double PrankPinEasePxPerSecond = 45;

    private enum PinStage { None, Gripping, Pinned }

    private PinStage _pinStage;
    private double _pinFwd, _pinUp, _pinOffFwd, _pinOffUp, _pinGripEnd, _pinScale;

    /// <summary>
    /// ADR-0018: which mouth of the pose on screen the renderer must pass to <see cref="PinPrankMouth"/> before drawing. During the
    /// grip after contact it is the drawn frame's own mouth, so it stays exactly where the grab happened; once after the grip it
    /// is the strip's steady mouth, which the cursor rides from then on.
    /// </summary>
    public PrankPin PrankPinNeeded => !Carrying || _pinStage != PinStage.Gripping ? PrankPin.None
        : _now < _pinGripEnd ? PrankPin.Frame : PrankPin.Steady;

    private bool Carrying => _prankStage is CursorPrankStage.Carry or CursorPrankStage.CarryAir or CursorPrankStage.Done;

    /// <summary>
    /// ADR-0018: the pose about to be drawn has its mouth at this offset from the body (as in <see cref="SetPrankMouth"/>); the pet
    /// is drawn shifted so that it stays where the contact pose had it. Ignored when no pin is needed or the input is not finite.
    /// </summary>
    public void PinPrankMouth(double forwardPx, double upPx)
    {
        var need = PrankPinNeeded;
        if (need == PrankPin.None || !double.IsFinite(forwardPx) || !double.IsFinite(upPx)) return;
        _pinOffFwd = _pinFwd - forwardPx;
        _pinOffUp = _pinUp - upPx;
        if (need == PrankPin.Steady) _pinStage = PinStage.Pinned;
    }

    /// <summary>
    /// ADR-0018: add this to the body's top-left when drawing (screen px). It outlives the prank, easing to zero; a pick-up,
    /// freeze, movement mode or scale change drops it at once (<see cref="ClearPrankPin"/>).
    /// </summary>
    public (double X, double Y) PrankDrawOffset =>
        _pinStage != PinStage.None && _sim.Scale == _pinScale ? (_facingLeft ? -_pinOffFwd : _pinOffFwd, -_pinOffUp) : (0, 0);

    /// <summary>ADR-0018: true while the drawn pet is still shifted, so the loop must keep drawing it.</summary>
    public bool PrankPinActive => PrankDrawOffset != (0.0, 0.0);

    /// <summary>ADR-0018: draw the pet where its body is from now on (it is about to be placed or drawn some other way).</summary>
    public void ClearPrankPin() => _pinStage = PinStage.None;

    private void EasePrankPin(double dtSeconds)
    {
        if (_pinStage == PinStage.None || _now < _pinGripEnd) return;
        var length = Math.Sqrt(_pinOffFwd * _pinOffFwd + _pinOffUp * _pinOffUp);
        var left = Math.Max(0, length - PrankPinEasePxPerSecond * dtSeconds);
        var k = length > 0 ? left / length : 0;
        _pinOffFwd *= k;
        _pinOffUp *= k;
    }

    /// <summary>The pet's current cursor-prank stage (None when no prank).</summary>
    public CursorPrankStage CursorPrank => _prankStage;

    private bool InCursorPrank => _prankStage is CursorPrankStage.Approach or CursorPrankStage.Jump or CursorPrankStage.Wait
        or CursorPrankStage.Carry or CursorPrankStage.CarryAir or CursorPrankStage.Done;

    /// <summary>
    /// The mouth offset of the frame on screen: <paramref name="forwardPx"/> from the body centre toward the way the pet faces,
    /// <paramref name="upPx"/> above the feet (physical px). Non-finite input is ignored.
    /// </summary>
    public void SetPrankMouth(double forwardPx, double upPx)
    {
        if (!double.IsFinite(forwardPx) || !double.IsFinite(upPx)) return;
        _mouthFwd = forwardPx;
        _mouthUp = upPx;
    }

    private double MouthFwd => double.IsFinite(_mouthFwd) ? _mouthFwd : _sim.BodyWidthPx / 2.0;
    private double MouthUp => double.IsFinite(_mouthUp) ? _mouthUp : _sim.SizePx * 0.6;

    /// <summary>
    /// Starts the walk to the cursor at (<paramref name="cursorX"/>, <paramref name="cursorY"/>). Refused (false, nothing changes)
    /// when the pet is busy (held, frozen, airborne, napping, eating, heading to a prop) or cannot put its mouth on the cursor from
    /// here: on the taskbar and windows the cursor must be level with the mouth (within the grab radius) or above it within jump
    /// reach, along a walk on the pet's own floor or window top; on the whole desktop it must be in the pet's work area where the
    /// head can reach it.
    /// </summary>
    public bool BeginCursorPrank(double cursorX, double cursorY, double grabRadiusPx)
    {
        if (InCursorPrank || _restOnly || _frozen || _sim.State != MotionState.Grounded || Activity != PetActivity.None) return false;
        if (Phase is not (AgentPhase.Resting or AgentPhase.Walking or AgentPhase.Running or AgentPhase.Stunned)) return false;
        if (_eatPending || _homePending || _bowlWaitPending || WaitingByBowl || _homeNapSeconds > 0) return false;
        if (!double.IsFinite(cursorX) || !double.IsFinite(cursorY) || !double.IsFinite(grabRadiusPx)) return false;

        var radius = Math.Max(1, grabRadiusPx);
        var dx = cursorX - _sim.Cx;
        var face = Math.Abs(dx) < 1 ? (_facingLeft ? -1 : 1) : dx < 0 ? -1 : 1;
        double goalCx = cursorX - face * MouthFwd, goalFeet = _sim.FeetY;
        var jump = false;
        if (FreeRoaming)
        {
            if (!FreeRoam.SameArea(_sim.World, _sim.Cx, _sim.FeetY, cursorX, cursorY + _sim.SizePx / 2.0, _sim.SizePx)) return false;
            (goalCx, goalFeet) = _sim.ClampFree(goalCx, cursorY + MouthUp);
            if (Math.Abs(goalCx + face * MouthFwd - cursorX) > radius || Math.Abs(goalFeet - MouthUp - cursorY) > radius) return false;
        }
        else
        {
            var below = cursorY - (_sim.FeetY - MouthUp); // > 0: the cursor is lower than the mouth
            if (Math.Abs(below) > radius)
            {
                if (below > 0 || -below > ReachPlanner.HeightMargin * _sim.JumpHeightPx) return false;
                jump = true;
            }
            if (!CanWalkTo(goalCx)) return false;
        }

        var dist = Math.Sqrt((goalCx - _sim.Cx) * (goalCx - _sim.Cx) + (goalFeet - _sim.FeetY) * (goalFeet - _sim.FeetY));
        if (dist / _sim.Scale > PrankApproachMaxArt) return false;

        ClearReactions();
        _reachPending = false;
        _sim.SetWalkIntent(0);
        _pinStage = PinStage.None;
        _prankJump = jump;
        _prankWalked = false;
        _prankHolding = false;
        _prankStage = CursorPrankStage.Approach;
        _prankEnd = 0;
        _facingLeft = face < 0;
        if (dist < 1)
        {
            ArriveForPrank();
            return true;
        }

        var run = dist / _sim.Scale > PrankRunFromArt;
        var speed = run ? BehaviorSelector.RunSpeedArt : BehaviorSelector.WalkSpeedArt;
        _walkDir = goalCx < _sim.Cx ? -1 : 1; // may differ from the facing: a short step back to line the mouth up
        _target = goalCx;
        if (FreeRoaming) _sim.SetFreeGoal(goalCx, goalFeet, speed);
        else _sim.SetWalkIntent(_walkDir * speed);
        Phase = run ? AgentPhase.Running : AgentPhase.Walking;
        SetAnim(run ? "run" : "walk");
        return true;
    }

    /// <summary>Contact: the pet now carries the cursor. Ignored unless it is approaching, jumping or waiting.</summary>
    public void BeginPrankCarry()
    {
        if (_prankStage is not (CursorPrankStage.Approach or CursorPrankStage.Jump or CursorPrankStage.Wait)) return;
        // ADR-0018: the mouth that met the cursor (the last one reported) is where it stays through the grip.
        _pinStage = double.IsFinite(_mouthFwd) && double.IsFinite(_mouthUp) ? PinStage.Gripping : PinStage.None;
        (_pinFwd, _pinUp, _pinOffFwd, _pinOffUp) = (_mouthFwd, _mouthUp, 0, 0);
        _pinGripEnd = _now + PrankGripSeconds;
        _pinScale = _sim.Scale;
        _sim.Halt();
        if (_sim.State != MotionState.Grounded)
        {
            // A grab from a jump: the pet catches the cursor and stops in the air (ADR-0012: a mouth still rising at full jump
            // speed would leave the cursor behind), then floats down with it, no faster than the cursor may follow, then walks.
            if (_sim.State == MotionState.Airborne) _sim.Release(0, 0, false);
            _prankStage = CursorPrankStage.CarryAir;
            return;
        }
        StartCarryWalk();
    }

    /// <summary>
    /// The prank is over. With <paramref name="cheer"/> (the cursor was carried and let go normally) the pet shows a short happy
    /// pose; otherwise it just carries on with its normal choices. A pet that already gave up is left alone.
    /// </summary>
    public void EndCursorPrank(bool cheer)
    {
        var was = _prankStage;
        _prankStage = CursorPrankStage.None;
        if (was is CursorPrankStage.None or CursorPrankStage.GaveUp) return;
        _prankHolding = false;
        _sim.SetWalkIntent(0);
        if (_frozen || Phase is AgentPhase.Held or AgentPhase.Frozen) return;
        if (_sim.State == MotionState.Climbing) _sim.EndClimb(DetachPushArt);
        if (_sim.State != MotionState.Grounded) { EnterFalling(); return; }
        _save = true;
        if (cheer) BeginStun(PrankCheerSeconds, "happy");
        else StartNext();
    }

    /// <summary>Runs the prank stages; true when this tick was handled here (the normal phase handlers are skipped).</summary>
    private bool TickCursorPrank(StepResult r)
    {
        switch (_prankStage)
        {
            case CursorPrankStage.Approach:
                if (_sim.State != MotionState.Grounded || (r.Events & SimEvents.HitWall) != 0) return GiveUpPrank();
                if (Reached()) ArriveForPrank();
                return true;
            case CursorPrankStage.Jump:
                // Landed (or caught a wall) without the grab: the cursor was missed.
                if (_sim.State != MotionState.Airborne || FellPastTakeoff) return GiveUpPrank();
                if (_sim.Vy > 0) SetAnim("fall");
                return true;
            case CursorPrankStage.Wait:
                if (_sim.State != MotionState.Grounded || _now >= _prankEnd) return GiveUpPrank();
                return true;
            case CursorPrankStage.CarryAir:
                if (_sim.State == MotionState.Climbing) _sim.EndClimb(0);
                if (_sim.State != MotionState.Grounded)
                {
                    if (_sim.Vy > 0) SetAnim("fall");
                    return true;
                }
                if (_prankWalked) FinishCarry();
                else StartCarryWalk();
                return true;
            case CursorPrankStage.Carry:
                if (_sim.State != MotionState.Grounded)
                {
                    _sim.SetWalkIntent(0);
                    _prankStage = CursorPrankStage.CarryAir; // stepped off an edge: falls with the cursor, then lets go
                    Phase = AgentPhase.Jumping;
                    SetAnim("fall");
                    return true;
                }
                if (_prankGoSpeed > 0 && _now >= _prankGoAt)
                {
                    // The grip is done: off it goes with the cursor.
                    if (FreeRoaming) _sim.SetFreeGoal(_target, _sim.FeetY, _prankGoSpeed);
                    else _sim.SetWalkIntent(_walkDir * _prankGoSpeed);
                    _prankGoSpeed = 0;
                    return true;
                }
                if (_now >= _prankEnd || (!_prankHolding && _prankGoSpeed <= 0 && (Reached() || (r.Events & SimEvents.HitWall) != 0))) FinishCarry();
                return true;
            case CursorPrankStage.Done:
                if (_now >= _prankEnd) return GiveUpPrank(); // the end never came: resume normally
                return true;
            default:
                return false;
        }
    }

    private void ArriveForPrank()
    {
        _sim.SetWalkIntent(0);
        if (_prankJump)
        {
            if (JumpFromTakeoff(0))
            {
                _prankStage = CursorPrankStage.Jump;
                Phase = AgentPhase.Jumping;
                SetAnim("jump");
            }
            else GiveUpPrank();
            return;
        }
        _prankStage = CursorPrankStage.Wait;
        _prankEnd = _now + PrankWaitSeconds;
        PrankPose("idle", _prankEnd);
    }

    /// <summary>Walks away with the cursor: on along the way it faces, or (no room ahead) backing up while still facing it.</summary>
    private void StartCarryWalk()
    {
        _prankWalked = true;
        _prankHolding = false;
        _prankGoSpeed = 0;
        _prankStage = CursorPrankStage.Carry;
        _prankEnd = _now + PrankCarryMaxSeconds;
        var face = _facingLeft ? -1 : 1;
        var speedArt = PrankCarrySpeedFor();
        var want = Math.Min(PrankCarryBodies * _sim.BodyWidthPx, speedArt * _sim.Scale * _sim.SpeedScale * PrankCarryMaxSeconds * 0.9);
        var dir = face;
        var room = CarryRoom(dir, want);
        if (room < _sim.BodyWidthPx)
        {
            var back = CarryRoom(-face, want);
            if (back > room) { dir = -face; room = back; }
        }
        if (room < Math.Max(1, _sim.BodyWidthPx / 2.0))
        {
            // Nowhere to go: hold it a moment where it is.
            _prankHolding = true;
            _prankEnd = _now + PrankHoldSeconds;
            PrankPose("happy", _prankEnd);
            return;
        }
        _walkDir = dir;
        _target = _sim.Cx + dir * room;
        // ADR-0012: the grip. The pet takes the run pose on the spot first, so the cursor settles into the new pose's mouth
        // (in bounded steps) before the walk adds its own motion; the walk starts PrankGripSeconds later in TickCursorPrank.
        _sim.SetWalkIntent(0);
        _prankGoAt = _now + PrankGripSeconds;
        _prankGoSpeed = speedArt;
        Phase = AgentPhase.Running;
        SetAnim("run");
    }

    private void FinishCarry()
    {
        _sim.SetWalkIntent(0);
        _prankHolding = false;
        _prankStage = CursorPrankStage.Done;
        _prankEnd = _now + PrankDoneSeconds;
        PrankPose("idle", _prankEnd);
    }

    /// <summary>A still pose during the prank. Stunned (not Resting), so idle fidgets and looks cannot start over it.</summary>
    private void PrankPose(string anim, double until)
    {
        _stunEnd = until;
        Phase = AgentPhase.Stunned;
        SetAnim(anim);
    }

    /// <summary>Ends the pet's part early and resumes normal behaviour; the machine sees the pet gone and releases.</summary>
    private bool GiveUpPrank()
    {
        _prankStage = CursorPrankStage.GaveUp;
        _prankHolding = false;
        _sim.SetWalkIntent(0);
        if (_sim.State == MotionState.Climbing) _sim.EndClimb(DetachPushArt);
        if (_sim.State != MotionState.Grounded) EnterFalling();
        else StartNext();
        return true;
    }

    /// <summary>Taskbar and windows: the goal is on the same floor or window top, with nothing in the way.</summary>
    private bool CanWalkTo(double goalCx)
    {
        var d = goalCx - _sim.Cx;
        if (Math.Abs(d) < 1) return true;
        var dir = d < 0 ? -1 : 1;
        if (_sim.World.FreeRun(_sim.Cx, _sim.FeetY, _sim.BodyWidthPx, _sim.SizePx, dir, Math.Abs(d)) < Math.Abs(d) - 2) return false;
        return SupportSpan() is not { } s || (goalCx >= s.Lo && goalCx <= s.Hi);
    }

    /// <summary>Room for the carry walk in <paramref name="dir"/>, at most <paramref name="want"/> px, staying on the support.</summary>
    private double CarryRoom(int dir, double want)
    {
        if (FreeRoaming)
        {
            var (gx, _) = _sim.ClampFree(_sim.Cx + dir * want, _sim.FeetY);
            return Math.Max(0, dir * (gx - _sim.Cx));
        }
        var room = _sim.World.FreeRun(_sim.Cx, _sim.FeetY, _sim.BodyWidthPx, _sim.SizePx, dir, want);
        if (SupportSpan() is { } s) room = Math.Min(room, Math.Max(0, dir > 0 ? s.Hi - _sim.Cx : _sim.Cx - s.Lo));
        return room;
    }

    /// <summary>The x range of the window top the pet stands on (null on a floor, where FreeRun already bounds the walk).</summary>
    private (double Lo, double Hi)? SupportSpan()
    {
        if (_sim.SupportSurfaceId is not long id) return null;
        foreach (var s in _sim.World.Surfaces)
            if (s.Id == id) return (s.X0, s.X1 - 1);
        return null;
    }
}
