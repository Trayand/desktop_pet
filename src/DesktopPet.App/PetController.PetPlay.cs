using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Multi;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;

namespace DesktopPet.App;

/// <summary>
/// "Pets play together" (Settings, under Expressive animations; on by default). With two or more pets out, two awake, idle pets
/// that are fairly close now and then play: tag, a play-fight, grooming, or a cuddle nap beside a sleeping pet; two hungry pets
/// share the bowl. The rules are pure Core classes (<see cref="PetPlayPlanner"/>, <see cref="PetPlaySession"/>,
/// <see cref="BowlShare"/>); this file only gates them and carries the orders out through each agent's play entry points
/// (PetAgent.PetPlay.cs). It runs inside the existing tick: no timer and no wakeup of its own. Off, Expressive off, one pet,
/// suppressed (a toy is out), paused, hidden or locked: nothing here runs. While it is on, tag replaces the old one-way pet chase.
/// </summary>
public sealed partial class PetController
{
    private readonly Random _playRng = new();
    private PetPlayPlanner? _playPlanner;
    private PetPlaySession? _playSession;
    private bool _playOn = true;
    private bool _playSuppressed;
    private bool _reachWindows = true; // ADR 0026: the "Pets go up onto windows" switch

    private static readonly TimeSpan s_playEmote = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan s_playMood = TimeSpan.FromSeconds(8);

    private PetPlayPlanner PlayPlanner => _playPlanner ??= new PetPlayPlanner(_playRng);

    /// <summary>
    /// The suppression input: while true no interaction starts and bowl sharing stops (a toy is out, or anything else that
    /// wants the pets to itself). Setting it ends a running interaction at once.
    /// </summary>
    public bool PetPlaySuppressed
    {
        get => _playSuppressed;
        set
        {
            _playSuppressed = value;
            if (value) EndPetPlay();
        }
    }

    /// <summary>The switch and Expressive animations are on and at least two pets exist.</summary>
    private bool PetPlayOn => _playOn && _pets.Count >= 2 && Primary._expr.Enabled;

    /// <summary>While play is on, tag replaces the one-way pet chase (PetController.Chase.cs gives way).</summary>
    private bool PetPlayOwnsChase => PetPlayOn;

    /// <summary>Live apply from <see cref="ApplySettings"/>, after Expressive. Off ends a running interaction at once.</summary>
    private void ApplyPetPlay(AppSettingsFile s)
    {
        _playOn = s.PetsPlayTogether;
        if (!PetPlayOn) EndPetPlay();
    }

    private HouseGuest SpeciesOf(int id) => HouseGuests.ForSkin(SkinNameOf(id));

    /// <summary>
    /// Free to take part: visible, unpaused, not held or gliding, not in the house, not away, not on an icon, no cursor prank,
    /// not chasing the cursor, not peeking, reading-napping, heading home, waiting by or eating at the bowl.
    /// </summary>
    private bool PlayFree(PetInstance q)
    {
        var a = q.Agent;
        return !q._vis.IsHidden && !q._paused && !q._sleeping && !q._away.IsAway && !q._dragging && !q._drag.IsPressed
            && !q._gliding && !q._iconHold && q._shakeStart is null && !_prankInfo.NeedsFastTicks
            && a.Phase is not (AgentPhase.Held or AgentPhase.Frozen or AgentPhase.FlyUp or AgentPhase.GlideDown) && !a.Perched && !a.WindowClimbing
            && a.CursorPrank is CursorPrankStage.None or CursorPrankStage.GaveUp
            && !a.IsChasing && !a.Visiting && !a.WorkNapping && !a.HeadingHome && !a.WaitingByBowl && !a.RestingOnIcon
            && a.Activity is PetActivity.None or PetActivity.Napping
            && !_claims.HoldsBowl(q.Id) && !_claims.SharesBowl(q.Id);
    }

    private PlayPet PlaySnapshotOf(PetInstance q)
    {
        var free = PlayFree(q);
        return new PlayPet(q.Id, SpeciesOf(q.Id), q._sim.Cx, q._sim.FeetY, q._scale,
            Idle: free && q.Agent.CalmForPlay,
            AsleepOutside: free && q.Agent.AsleepOutside,
            Sleepy: q._needs.Current.Energy < NeedsThresholds.Tired + 10);
    }

    private PlayActor ActorOf(PetInstance q) =>
        new(q.Id, q._sim.Cx, q._sim.FeetY, q._scale, Ready: !q.Agent.PlayMoving && !q.Agent.PlayPosing,
            Usable: PlayFree(q), Asleep: q.Agent.AsleepOutside);

    /// <summary>Once per tick, after the claim pass and the pair chase, before the per-pet ticks.</summary>
    private void UpdatePetPlay(TimeSpan now)
    {
        foreach (var p in _pets) p.Agent.FlightsAllowed = !ToysActive && !_prankInfo.NeedsFastTicks; // ADR 0023
        foreach (var p in _pets) p.Agent.ReachWindows = _reachWindows; // ADR 0026
        // Toys own the pets while one is out (0.3.0 plan): pet-to-pet play stands aside and resumes when they are put away.
        if (ToysActive != _playSuppressed) PetPlaySuppressed = ToysActive;
        if (_playSession is { } s)
        {
            var a = FindPet(s.A);
            var b = FindPet(s.B);
            if (a is null || b is null || !PetPlayOn || _playSuppressed || s.Mode != _movement || (s.Kind == PlayKind.Tag && !_chaseOn))
            {
                EndPetPlay();
                return;
            }
            var step = s.Update(ActorOf(a), ActorOf(b), now);
            Carry(a, step.ForA, now);
            Carry(b, step.ForB, now);
            if (step.Done)
            {
                // Ended early with no last orders (a pet picked up, a partner woke): the other pet stops walking to a stale spot.
                if (step.ForA.Kind == PlayOrderKind.Keep && step.ForB.Kind == PlayOrderKind.Keep)
                {
                    EndPetPlay();
                    return;
                }
                _playSession = null;
                PlayPlanner.NoteEnded(now);
            }
            return;
        }
        if (!PetPlayOn || _playSuppressed) return;
        if (!PlayPlanner.Due(now)) return; // a few-second cadence: nothing is built on the ticks in between
        var snaps = new List<PlayPet>(_pets.Count);
        foreach (var q in _pets) snaps.Add(PlaySnapshotOf(q));
        var gates = new PetPlayGates(_playOn, Primary._expr.Enabled, _playSuppressed, _chaseOn, _activityLevel, _movement);
        if (PlayPlanner.Evaluate(snaps, gates, now) is not { } pick) return;
        _playSession = new PetPlaySession(pick, _movement, _playRng, SpeciesOf(pick.A), SpeciesOf(pick.B));
        UpdatePetPlay(now); // the first orders go out on this tick
    }

    /// <summary>Ends a running interaction: a pet still walking to its play spot stops and chooses again; poses run out.</summary>
    private void EndPetPlay()
    {
        if (_playSession is not { } s) return;
        _playSession = null;
        FindPet(s.A)?.Agent.EndPlay();
        FindPet(s.B)?.Agent.EndPlay();
        PlayPlanner.NoteEnded(_proc.Elapsed);
    }

    /// <summary>Carries one order out through the agent's play entry points, with its emote, mood or sound.</summary>
    private void Carry(PetInstance p, PlayOrder o, TimeSpan now)
    {
        var ok = o.Kind switch
        {
            PlayOrderKind.MoveTo => p.Agent.PlayMoveTo(o.X, o.FeetY, o.Run),
            PlayOrderKind.Pose => p.Agent.PlayPose(o.Anim, TimeSpan.FromSeconds(o.Seconds), o.Face),
            PlayOrderKind.Nap => p.Agent.PlayNap(TimeSpan.FromSeconds(o.Seconds), o.Face),
            _ => false,
        };
        if (!ok) return;
        switch (o.Cue)
        {
            case PlayCue.Excited:
                p._expr.NoteMood(Emotion.Excited, now, s_playMood);
                break;
            case PlayCue.Exclaim:
                p._fx.ShowEmote(Emote.Exclaim, now, s_playEmote);
                break;
            case PlayCue.Catch:
                p._expr.NoteMood(Emotion.Excited, now, s_playMood);
                p._fx.ShowEmote(Emote.Exclaim, now, s_playEmote);
                HostPlayCue(p, SoundCue.ChaseCatch);
                break;
            case PlayCue.Heart:
                p._expr.NoteMood(Emotion.Happy, now, s_playMood);
                p._fx.ShowEmote(Emote.Heart, now, s_playEmote);
                break;
            case PlayCue.Zz:
                p._fx.ShowEmote(Emote.Zz, now, TimeSpan.FromSeconds(3));
                break;
        }
    }

    // ---------------------------------------------------------------- bowl sharing

    /// <summary>From the claim pass: names a second hungry pet to eat beside the claimant (none while play is off or suppressed).</summary>
    private void UpdateBowlShare(IReadOnlyList<PetSnapshot> snaps)
    {
        if (!PetPlayOn || _playSuppressed || !_bowl.HasFood || _claims.BowlClaimant is not { } c)
        {
            _claims.SetBowlPartner(null);
            return;
        }
        var eating = FindPet(c)?.Agent.Activity == PetActivity.Eating;
        _claims.SetBowlPartner(BowlShare.PickPartner(snaps, c, SpeciesOf, eating, _claims.BowlPartner));
    }

    /// <summary>The food target for <paramref name="p"/>: the bowl itself, or a spot beside the claimant for the sharing partner.</summary>
    internal PropTarget? HostFoodTargetFor(PetInstance p, PropTarget? bowl)
    {
        if (bowl is not { } t || !_claims.SharesBowl(p.Id) || _claims.BowlClaimant is not { } c || FindPet(c) is not { } claimant) return bowl;
        return BowlShare.PartnerTarget(t, p._sim.Cx, claimant._sim.Cx, p._bodyWidthPx);
    }
}
