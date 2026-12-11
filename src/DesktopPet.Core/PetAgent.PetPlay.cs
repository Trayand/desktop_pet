using DesktopPet.Core.Packs;

namespace DesktopPet.Core;

/// <summary>
/// "Pets play together" entry points (additive, inert unless called): a walk or run to a spot next to another pet, a held pose
/// facing it, and a nap beside it. They reuse the ordinary walk, stun-pose and rest machinery; after a move or a pose the pet
/// stands idle for <see cref="PlayHoldSeconds"/> so the next step of the game can follow without the pet wandering off, then
/// chooses normally. Any reaction (held, thrown, a fall, a freeze, a new choice) ends the play state. Nothing here reads a
/// clock or the desktop, and no new phase is added.
/// </summary>
public sealed partial class PetAgent
{
    public const double PlayHoldSeconds = 2.5, PlayPoseMaxSeconds = 8, PlayNapMinSeconds = 10, PlayNapMaxSeconds = 180;

    private bool _playMove;
    private bool _playPose;
    private double _playPoseEnd;

    /// <summary>True while walking or running to a play spot.</summary>
    public bool PlayMoving => _playMove && Phase is AgentPhase.Walking or AgentPhase.Running;

    /// <summary>True while a play pose is still showing (not during the idle hold after it).</summary>
    public bool PlayPosing => _playPose && Phase == AgentPhase.Stunned && _now < _playPoseEnd;

    /// <summary>True from a play move or pose until the idle hold after it ends.</summary>
    public bool InPlay => PlayMoving || (_playPose && Phase == AgentPhase.Stunned);

    /// <summary>Awake, grounded and resting calmly with nothing else going on (not asleep, eating, peeking or reading-napping).</summary>
    public bool CalmForPlay => CanPlay() && _anim != "sleep" && !WaitingByBowl && _homeNapSeconds <= 0;

    /// <summary>Sleeping where it stands (an ordinary sleep or a nap), never the house or a reading nap.</summary>
    public bool AsleepOutside => !_frozen && _sim.State == MotionState.Grounded && Phase == AgentPhase.Resting && !_workNap && !_visitSitting
        && (Activity == PetActivity.Napping || (Activity == PetActivity.None && _anim == "sleep"));

    /// <summary>
    /// Walks (or runs) to <paramref name="cx"/>, <paramref name="feetY"/>: on the whole desktop straight there (clamped into the
    /// work area), in taskbar mode along the current floor to that x. While a play move runs, a new call only retargets it.
    /// Otherwise it starts only when a reaction could (grounded; resting, walking or stunned) and nothing else is going on.
    /// A wall, a ledge or the arrival ends it; arrival starts the idle hold.
    /// </summary>
    public bool PlayMoveTo(double cx, double feetY, bool run)
    {
        if (!double.IsFinite(cx) || !double.IsFinite(feetY) || _frozen || _sim.State != MotionState.Grounded) return false;
        if (!PlayMoving)
        {
            if (!CanReact() || Activity != PetActivity.None || _visitSitting || _workNap) return false;
            ClearReactions();
        }
        _playMove = true;
        _playPose = false;
        _nextClip = null;
        var speed = run ? BehaviorSelector.RunSpeedArt : BehaviorSelector.WalkSpeedArt;
        if (FreeRoaming)
        {
            var (gx, gy) = _sim.ClampFree(cx, feetY);
            var dx = gx - _sim.Cx;
            var dy = gy - _sim.FeetY;
            if (Math.Sqrt(dx * dx + dy * dy) < 1) { ArrivePlayMove(); return true; }
            GoTo(gx, gy, speed);
        }
        else
        {
            var dx = cx - _sim.Cx;
            if (Math.Abs(dx) < 1) { ArrivePlayMove(); return true; }
            var dir = dx < 0 ? -1 : 1;
            _walkDir = dir;
            _facingLeft = dir < 0;
            _target = cx;
            _sim.SetWalkIntent(dir * speed);
        }
        Phase = run ? AgentPhase.Running : AgentPhase.Walking;
        SetAnim(run ? "run" : "walk");
        return true;
    }

    /// <summary>
    /// Holds the logical action <paramref name="anim"/> (struggle, jump, happy, eat, sit, ...) for the duration (clamped to
    /// 0.1..8 s), facing -1 left, +1 right or 0 as it is; then the idle hold. Allowed when a reaction is and nothing else runs.
    /// </summary>
    public bool PlayPose(string anim, TimeSpan duration, int face)
    {
        if (!ActionNames.IsAction(anim) || !TryClampSeconds(duration, PlayPoseMaxSeconds, out var seconds)) return false;
        if (!CanReact() || Activity != PetActivity.None || _visitSitting || _workNap) return false;
        ClearReactions();
        if (face != 0) _facingLeft = face < 0;
        BeginStun(seconds, anim);
        _playPose = true;
        _playPoseEnd = _now + seconds;
        _nextClip = "idle";
        _nextClipSeconds = PlayHoldSeconds;
        return true;
    }

    /// <summary>
    /// Sleeps where it stands for the duration (clamped to 10 s..3 min), facing <paramref name="face"/>. A pet already asleep
    /// outside sleeps on for at least that long (a nap keeps its own end); an awake pet must be free to react.
    /// </summary>
    public bool PlayNap(TimeSpan duration, int face)
    {
        var s = duration.TotalSeconds;
        if (!double.IsFinite(s)) return false;
        s = Math.Clamp(s, PlayNapMinSeconds, PlayNapMaxSeconds);
        if (AsleepOutside)
        {
            if (face != 0) _facingLeft = face < 0;
            if (Activity == PetActivity.None) _restEnd = Math.Max(_restEnd, _now + s);
            return true;
        }
        if (!CanReact() || Activity != PetActivity.None || _visitSitting || _workNap) return false;
        ClearReactions();
        _sim.SetWalkIntent(0);
        if (face != 0) _facingLeft = face < 0;
        _previous = Behavior.Sleep;
        _save = true;
        EnterRest("sleep", s);
        return true;
    }

    /// <summary>Ends a play move at once (the pet then chooses normally); a pose or nap simply runs out.</summary>
    public void EndPlay()
    {
        if (PlayMoving && !_frozen)
        {
            _sim.SetWalkIntent(0);
            StartNext();
            return;
        }
        _playMove = false;
    }

    private void TickPlayMove(StepResult r)
    {
        if ((r.Events & SimEvents.HitWall) != 0 || Reached()) ArrivePlayMove();
    }

    private void ArrivePlayMove()
    {
        _playMove = false;
        _sim.SetWalkIntent(0);
        _save = true;
        _previous = Behavior.Idle;
        BeginStun(PlayHoldSeconds, "idle");
        _playPose = true;
        _playPoseEnd = _now; // the hold, not a pose
    }

    /// <summary>Called from every reaction and every new choice.</summary>
    private void EndPlayStates()
    {
        _playMove = false;
        _playPose = false;
    }
}
