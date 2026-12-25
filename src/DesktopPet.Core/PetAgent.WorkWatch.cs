using DesktopPet.Core.Packs;

namespace DesktopPet.Core;

/// <summary>
/// "React to how you work" entry points (additive, inert unless called): a peek visit (walk to a spot by the window in front and
/// sit there for a while, glancing now and then), a nap right where the pet is, and a two-clip pose (yawn then stretch). They use
/// the same walk, reach-hop and rest machinery as the bowl and the house; nothing here reads the clock or the desktop.
/// </summary>
public sealed partial class PetAgent
{
    /// <summary>A visit request lives this long while the pet cannot start it (busy, or still hopping toward the spot).</summary>
    public const double VisitRequestSeconds = 20;
    public const double VisitSitMinSeconds = 5, VisitSitMaxSeconds = 120;
    public const double VisitGlanceSeconds = 1.2, VisitGlanceGapMinSeconds = 5, VisitGlanceGapMaxSeconds = 10;
    public const double WorkNapMinSeconds = 10, WorkNapMaxSeconds = 600;

    private PropTarget? _visitSpot;
    private double _visitRequestEnds;
    private double _visitSitSeconds;
    private int _visitFace;
    private string _visitGlance = "idle";
    private bool _visitPending;
    private bool _visitSitting;
    private bool _visitFlying; // ADR 0028: flying up to the window top to peek from there
    private double _visitGlanceAt;
    private double _visitGlanceEnd;
    private bool _workNap;
    private string? _nextClip;
    private double _nextClipSeconds;

    /// <summary>True from the request until the visit's sit ends (walking there, hopping there, or sitting).</summary>
    public bool Visiting => _visitSpot is not null || _visitPending || _visitSitting || _visitFlying;

    /// <summary>True while the pet sits at its visit spot.</summary>
    public bool AtVisit => _visitSitting && Phase == AgentPhase.Resting;

    /// <summary>True while the pet naps where it is because of reading mode.</summary>
    public bool WorkNapping => _workNap && Phase == AgentPhase.Resting && _anim == "sleep";

    /// <summary>
    /// Asks the pet to walk (or hop) to <paramref name="spot"/> and sit there for <paramref name="sit"/>, facing
    /// <paramref name="face"/> (-1, +1, 0 = keep) and playing <paramref name="glanceAnim"/> now and then. Refused unless the pet
    /// rests calmly right now and can reach the spot. The request expires after <see cref="VisitRequestSeconds"/>.
    /// </summary>
    public bool RequestVisit(PropTarget spot, TimeSpan sit, int face, string glanceAnim)
    {
        if (Finite(spot) is not { } s || !CanPlay()) return false;
        var reach = CanReachProp(s);
        // ADR 0028: a flyer that cannot hop onto the window's top flies up to it instead.
        if (!reach && !CanFlyToPeek(s)) return false;
        _visitSitSeconds = Math.Clamp(double.IsFinite(sit.TotalSeconds) ? sit.TotalSeconds : 0, VisitSitMinSeconds, VisitSitMaxSeconds);
        _visitFace = Math.Sign(face);
        _visitGlance = ActionNames.IsAction(glanceAnim) ? glanceAnim : "idle";
        if (!reach) return BeginVisitFlight(s);
        _visitSpot = s;
        _visitRequestEnds = _now + VisitRequestSeconds;
        TryVisit();
        return true;
    }

    /// <summary>Drops a pending or running visit; a sitting pet chooses again.</summary>
    public void CancelVisit()
    {
        var sitting = AtVisit;
        ClearVisit();
        if (sitting && !_frozen)
        {
            _restEnd = _now;
            if (_perch is not null) _perchUntil = _now; // a peeking flyer glides down now
        }
    }

    /// <summary>Reading mode: a nap right where the pet rests (the ordinary sleep pose), for 10 s..10 min. Calm resting only.</summary>
    public bool NapHere(TimeSpan duration)
    {
        var s = duration.TotalSeconds;
        if (!double.IsFinite(s) || !CanPlay()) return false;
        _sim.SetWalkIntent(0);
        EnterRest("sleep", Math.Clamp(s, WorkNapMinSeconds, WorkNapMaxSeconds));
        _workNap = true;
        return true;
    }

    /// <summary>Ends a reading-mode nap with <paramref name="anim"/> (a short stretch); false when not in one.</summary>
    public bool EndWorkNap(string anim = "idle")
    {
        if (!WorkNapping) return false;
        _workNap = false;
        BeginStun(NapStretchSeconds, ActionNames.IsAction(anim) ? anim : "idle");
        return true;
    }

    /// <summary>
    /// Two short poses in a row (yawn, then stretch), each clamped to 0.1..3 s, then normal selection. Allowed whenever a
    /// reaction is (grounded and resting, walking or stunned); a walk stops for it.
    /// </summary>
    public bool PlayTwoClips(string first, TimeSpan firstFor, string second, TimeSpan secondFor)
    {
        if (!ActionNames.IsAction(first) || !ActionNames.IsAction(second) || !CanReact()
            || !TryClampSeconds(firstFor, ClipMaxSeconds, out var a) || !TryClampSeconds(secondFor, ClipMaxSeconds, out var b)) return false;
        ClearReactions();
        BeginStun(a, first);
        _nextClip = second;
        _nextClipSeconds = b;
        return true;
    }

    private void ClearVisit()
    {
        _visitSpot = null;
        _visitPending = false;
        _visitSitting = false;
        _visitFlying = false;
    }

    /// <summary>Called every tick while a request is open: start the walk, or a hop toward the spot's surface.</summary>
    private void TryVisit()
    {
        if (_visitSpot is not { } spot || _visitPending) return;
        if (_now >= _visitRequestEnds) { ClearVisit(); return; }
        if (!CanInterrupt()) return;
        var saved = _home;
        _home = spot;
        ApproachHint hint;
        try { hint = BuildContext().Home; }
        finally { _home = saved; }
        if (!hint.Available) return;
        if (hint.ViaReach)
        {
            // A hop onto the spot's window top first; the request stays open and the walk starts after landing.
            Force(new BehaviorPlan(Behavior.Reach, hint.Direction, hint.DistanceArt, TimeSpan.Zero), run: false);
            return;
        }
        _sim.SetWalkIntent(0);
        _walkDir = hint.Direction < 0 ? -1 : 1;
        _facingLeft = _walkDir < 0;
        _target = _sim.Cx + _walkDir * hint.DistanceArt * _sim.Scale;
        _visitPending = true;
        if (hint.DistanceArt * _sim.Scale < 1) { ArriveAtVisit(); return; }
        _sim.SetWalkIntent(_walkDir * BehaviorSelector.WalkSpeedArt);
        if (FreeRoaming) GoToProp(spot, HomeStandOffArt, BehaviorSelector.WalkSpeedArt);
        Phase = AgentPhase.Walking;
        SetAnim("walk");
    }

    /// <summary>Walking to the visit spot: a wall or a lost floor ends it silently; arrival starts the sit.</summary>
    private void TickApproachVisit(StepResult r)
    {
        if ((r.Events & SimEvents.HitWall) != 0)
        {
            ClearVisit();
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        if (Reached()) ArriveAtVisit();
    }

    private void ArriveAtVisit()
    {
        _visitSpot = null;
        _visitPending = false;
        _sim.SetWalkIntent(0);
        _save = true;
        if (_visitFace != 0) _facingLeft = _visitFace < 0;
        _visitSitting = true;
        _previous = Behavior.Sit;
        EnterRest("sit", _visitSitSeconds);
        _visitGlanceAt = _now + VisitGlanceGapMinSeconds * 0.5;
        _visitGlanceEnd = 0;
    }

    /// <summary>While sitting at the visit spot: glance now and then, back to the sit pose in between.</summary>
    private void TickVisitSit()
    {
        if (!_visitSitting || Phase != AgentPhase.Resting) return;
        if (_anim == "sit" && _now >= _visitGlanceAt)
        {
            SetAnim(_visitGlance);
            _visitGlanceEnd = _now + VisitGlanceSeconds;
        }
        else if (_anim != "sit" && _now >= _visitGlanceEnd)
        {
            SetAnim("sit");
            _visitGlanceAt = _now + VisitGlanceGapMinSeconds + _rng.NextDouble() * (VisitGlanceGapMaxSeconds - VisitGlanceGapMinSeconds);
        }
    }

    /// <summary>The next glance change while sitting at a visit, for the loop deadline; null otherwise.</summary>
    private double? VisitPoseChangeAt() =>
        _visitSitting && Phase == AgentPhase.Resting ? (_anim == "sit" ? _visitGlanceAt : _visitGlanceEnd) : null;

    /// <summary>At the end of a stun: the queued second clip, if any. True when it started.</summary>
    private bool TakeNextClip()
    {
        if (_nextClip is not { } clip) return false;
        _nextClip = null;
        BeginStun(_nextClipSeconds, clip);
        return true;
    }

    /// <summary>A new choice (or any reaction) ends the visit sit, the work nap and a queued clip; an open request stays.</summary>
    private void EndWorkStates(bool keepRequest)
    {
        _visitPending = false;
        _visitSitting = false;
        _visitFlying = false; // a flight only reaches StartNext when it failed
        _workNap = false;
        if (!keepRequest) _visitSpot = null;
    }
}
