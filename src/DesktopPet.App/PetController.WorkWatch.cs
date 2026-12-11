using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Work;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// "React to how you work" (Settings, under Expressive animations; on by default). Fed only by the idle reading each pet's
/// input poll already takes (no new probe, timer or wakeup) and by the foreground-change event the app already handles. It keeps
/// in memory which recent seconds had input and how long the window in front (an opaque id) has been there; nothing is stored,
/// logged or sent, and no window title or program name is read. The decisions are pure Core classes (<see cref="WorkWatch"/>,
/// <see cref="PeekPlanner"/>); this file only gates them and carries them out with the agents' existing moves, poses and emotes.
/// Off, Expressive off, hidden, paused or locked: nothing here runs.
/// </summary>
public sealed partial class PetController
{
    private readonly WorkWatch _work = new();
    private bool _workOn = true;
    private bool _workFgKnown;
    private TimeSpan? _workPeekCheckAt;
    private readonly Dictionary<int, TimeSpan> _workRestSince = new();

    private static readonly TimeSpan s_workReadingNap = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan s_workClip = TimeSpan.FromSeconds(1.5);

    private bool WorkGatesOn => _workOn && _pets.Count > 0 && Primary._expr.Enabled;

    /// <summary>Live apply from <see cref="ApplySettings"/>. Turning it off ends a peek or a reading nap at once.</summary>
    private void ApplyWorkWatch(AppSettingsFile s)
    {
        _workOn = s.ReactToWork;
        if (WorkGatesOn) return;
        _work.Reset(_proc.Elapsed);
        _workRestSince.Clear();
        foreach (var p in _pets)
        {
            p.Agent.CancelVisit();
            p.Agent.EndWorkNap();
        }
    }

    /// <summary>From <see cref="OnForeground"/>: only an ordinary window counts (not the desktop, the taskbar or this app).</summary>
    private void NoteWorkForeground(long foregroundId, bool isDesktopShell)
    {
        _workFgKnown = true;
        _work.NoteForeground(_proc.Elapsed, isDesktopShell ? 0 : OrdinaryWindow(foregroundId));
    }

    private static long OrdinaryWindow(long id) =>
        id != 0 && WindowSurfaces.TryGetFacts(id, out var f) && WindowSurfaceFilter.IsFloorCandidate(f) ? id : 0;

    /// <summary>From each visible, unpaused pet's input poll (PetInstance.PollInput) with the idle reading it just took.</summary>
    internal void HostNoteWorkSample(TimeSpan now, uint idleMs)
    {
        if (_disposed) return;
        try
        {
            if (_pause.IsPaused) return;
            var gates = new WorkGates(WorkGatesOn, _activityLevel);
            if (gates.On && !_workFgKnown) NoteWorkForeground(WindowSurfaces.GetForegroundId(), false);
            var cue = _work.Sample(now, idleMs, gates);
            if (!gates.On) return;
            if (ToysOut) return; // toys out (PetController.Toys.cs): the peek and the reading nap wait, the pets are playing
            if (cue != WorkCue.None) RunWorkCues(cue, now);
            if (_workPeekCheckAt is { } at && now - at < WorkWatch.EvalInterval) return;
            _workPeekCheckAt = now;
            TrackResting(now);
            TryStartPeek(now);
        }
        catch (Exception ex)
        {
            ReportFailure("Work watch failed", ex);
        }
    }

    /// <summary>Awake: visible, unpaused, not in the house, not napping (away or reading), not held.</summary>
    private static bool WorkAwake(PetInstance p) =>
        !p._vis.IsHidden && !p._paused && !p._sleeping && !p._away.IsAway && !p._dragging && !p._drag.IsPressed
        && p.Agent.Activity != PetActivity.Napping && !p.Agent.WorkNapping;

    /// <summary>Resting calmly: idle or sitting, not eating, waiting, heading home, gliding, on an icon, mid-prank or climbing.</summary>
    private static bool WorkResting(PetInstance p)
    {
        var a = p.Agent;
        return WorkAwake(p) && !p._gliding && !p._iconHold && p._shakeStart is null
            && a.Phase == AgentPhase.Resting && a.Activity == PetActivity.None
            && a.CursorPrank is CursorPrankStage.None or CursorPrankStage.GaveUp
            && !a.HeadingHome && !a.WaitingByBowl && !a.Visiting && !a.RestingOnIcon;
    }

    private void TrackResting(TimeSpan now)
    {
        foreach (var p in _pets)
        {
            if (!WorkResting(p)) _workRestSince.Remove(p.Id);
            else if (!_workRestSince.ContainsKey(p.Id)) _workRestSince[p.Id] = now;
        }
    }

    private PetInstance? LongestRestingPet() =>
        WorkPetPicker.LongestResting(_pets.Where(WorkResting).Select(p => (p.Id, _workRestSince.TryGetValue(p.Id, out var t) ? t : (TimeSpan?)null)))
            is { } id ? _pets.FirstOrDefault(p => p.Id == id) : null;

    private bool HasClip(PetInstance p, string clip) => p._pack.Manifest.Animations.ContainsKey(clip);

    /// <summary>Peek: one pet (the one resting longest) walks to the window in front and sits by it for a while.</summary>
    private void TryStartPeek(TimeSpan now)
    {
        if (_work.Peek.Due(now) is not { } window) return;
        if (_pets.Any(p => p.Agent.Visiting)) return; // one pet at a time
        if (LongestRestingPet() is not { } pet) return; // nobody resting: try again next second
        _work.Peek.MarkDone(now, window); // also when no spot is reachable, so it is not retried every second
        if (!WindowSurfaces.TryGetFacts(window, out var facts) || !WindowSurfaceFilter.IsFloorCandidate(facts)) return;
        var spots = PeekPlanner.Candidates(facts.Frame, window, pet.Agent.MovementMode, pet._sim.World.Surfaces,
            _world.WorkAreas, pet._size, pet._bodyWidthPx);
        var glance = HasClip(pet, "fidget_look") ? "fidget_look" : "idle";
        var sit = TimeSpan.FromSeconds(30 + Random.Shared.NextDouble() * 15);
        foreach (var spot in spots)
        {
            if (!pet.Agent.RequestVisit(spot.Target, sit, spot.Face, glance)) continue;
            _workRestSince.Remove(pet.Id);
            pet._expr.NoteMood(Emotion.Curious, now, sit);
            return;
        }
    }

    private void RunWorkCues(WorkCue cue, TimeSpan now)
    {
        if ((cue & WorkCue.BusyStarted) != 0)
            foreach (var p in _pets)
                if (p.Agent.EndWorkNap(HasClip(p, "fidget_stretch") ? "fidget_stretch" : "idle")) p._expr.ClearMood(Emotion.Sleepy);

        if ((cue & WorkCue.Excited) != 0)
        {
            foreach (var p in _pets.Where(WorkAwake))
            {
                p._expr.NoteMood(Emotion.Excited, now, TimeSpan.FromSeconds(6));
                p._fx.ShowEmote(Emote.Exclaim, now, s_workClip);
            }
        }

        if ((cue & WorkCue.Cheer) != 0)
        {
            foreach (var p in _pets.Where(WorkAwake))
            {
                p._expr.NoteMood(Emotion.Happy, now, TimeSpan.FromSeconds(8));
                p.Agent.TryPlayClip(HasClip(p, "happy") ? "happy" : "idle", s_workClip);
                p._fx.ShowEmote(Emote.Heart, now, s_workClip);
            }
        }

        if ((cue & WorkCue.ReadingNap) != 0 && LongestRestingPet() is { } sleeper && sleeper.Agent.NapHere(s_workReadingNap))
        {
            _workRestSince.Remove(sleeper.Id);
            sleeper._expr.NoteMood(Emotion.Sleepy, now, s_workReadingNap);
            sleeper._fx.ShowEmote(Emote.Zz, now, TimeSpan.FromSeconds(3));
        }

        if ((cue & WorkCue.BreakNudge) != 0)
        {
            foreach (var p in _pets.Where(WorkAwake))
            {
                p.Agent.PlayTwoClips(HasClip(p, "fidget_yawn") ? "fidget_yawn" : "sit", s_workClip,
                    HasClip(p, "fidget_stretch") ? "fidget_stretch" : "idle", s_workClip);
                p._fx.ShowEmote(Emote.Zz, now, TimeSpan.FromSeconds(3));
            }
        }
    }
}
