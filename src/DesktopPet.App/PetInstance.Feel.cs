using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

internal sealed partial class PetInstance
{
    // Phase 14 and 15 per-pet fields (D-29), declaration text unchanged from the controller.
    internal NeedsBias _rawBias = NeedsBias.Neutral;
    internal readonly AwayState _away = new();
    internal readonly CursorFollow _follow = new();
    private readonly AwayReturn _awayReturn = new();
    private readonly IdleLadder _idleLadder = new();
    private readonly LookPolicy _lookPolicy = new();
    private readonly ChasePlay _chasePlay = new();
    private bool _feelWasChasing;
    private bool FullscreenNow() => _fsMonitors.Count > 0 || _fsGate.IsHidden; // fullscreen-only
    internal bool _cursorPolling;
    internal bool _wasChasing;

    // D-37 forwarded read/write of the coordinator-owned input cadence deadline (text of the moved bodies unchanged).
    private TimeSpan _nextInputCheckAt
    {
        get => _host.HostNextInputCheckAt;
        set => _host.HostNextInputCheckAt = value;
    }

    // Distinctly named wrapper (D-37a): the pinned signature stays private.
    internal void PollInputNow(TimeSpan now) => PollInput(now);

    /// <summary>
    /// D-05 / D-06 / D-07: one hook-free input query. Updates the away state and, while the user is active, feeds the
    /// cursor look/chase decision. Paused, system-paused and hidden pets query nothing. Never stores or logs the
    /// cursor position or the idle duration.
    /// </summary>
    private void PollInput(TimeSpan now)
    {
        if (_disposed || _paused || _pause.IsPaused || _vis.IsHidden) return;
        if (!IdleProbe.TryGetIdleMs(out var idle)) idle = 0; // failure means active, never away
        _awayReturn.Observe(idle);
        _host.HostNoteWorkSample(now, idle); // "React to how you work": the same reading, no extra probe
        switch (_away.Update(idle, _expr.Enabled ? IdleLadder.NapAfterMs(_activityLevel) : AwayState.EnterAfterMs))
        {
            case AwayTransition.Entered:
                _expr.NoteAwayEntered(now);
                _agent.BeginNap();
                _fx.SetStateEmote(Emote.Zz);
                ApplyNeedsMode();
                LocalLog.Default.Write("INFO", "away on");
                break;
            case AwayTransition.Exited:
                _expr.NoteAwayExited(now);
                OnAwayExited(now);
                break;
        }
        if (_away.IsAway && _agent.Activity != PetActivity.Napping && !_dragging && !_drag.IsPressed && !_gliding)
            _agent.BeginNap(); // re-nap after a reset (hide/pause return) or an earlier refusal

        _cursorPolling = idle < InputIdle.ActiveWindowMs && !_away.IsAway;
        _nextInputCheckAt = now + InputIdle.NextCheck(idle);

        PxPoint? curRead = _cursorPolling || (!_away.IsAway && _chasePlay.NeedsCursor(now, idle)) ? IdleProbe.CursorPos() : null;
        FeedFeel(now, idle, curRead);

        if (!_cursorPolling)
        {
            _agent.SetCursor(0, null); // stale targets never persist
            _expr.NoteLook(0);
            return;
        }
        var cur = curRead!.Value;
        var petAnchor = new PxPoint((int)Math.Round(_sim.Cx), (int)Math.Round(_sim.FeetY - _size / 2.0));
        var petMon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, petAnchor)?.Index ?? -1;
        var curMon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, cur)?.Index ?? -2;
        var decision = _follow.Evaluate(
            new CursorInputs(cur, _sim.Cx, _sim.FeetY, petMon, curMon, _size, _scale, _away.IsAway,
                AllowAbove: _activityLevel != ActivityLevel.Calm, Chasing: _agent.IsChasing, ClimbChasing: _agent.IsClimbChase,
                FreeRoam: _agent.FreeRoaming), now);
        _agent.SetCursor(decision.LookDirection,
            _chaseOn && (decision.ChaseAllowed || decision.ChaseAbove)
                ? new CursorTarget(cur.X, true, decision.ChaseAbove ? cur.Y : decision.TargetY, decision.ChaseAbove)
                : null);
        _expr.NoteLook(decision.LookDirection);
    }

    /// <summary>W5: the one immediate wake. A click or hover ends the nap without waiting for the 15 s input check.</summary>
    private void WakeFromAway()
    {
        if (!_away.IsAway) return;
        _away.Reset();
        _expr.NoteAwayExited(_proc.Elapsed);
        OnAwayExited(_proc.Elapsed);
    }

    private void OnAwayExited(TimeSpan now)
    {
        if (_expr.Enabled) _agent.EndNap("fidget_stretch"); else _agent.EndNap(); // 1.5 s stretch
        _fx.ShowEmote(Emote.Exclaim, now, TimeSpan.FromSeconds(1.5));
        SoundWelcome();
        ApplyNeedsMode();
        _nextInputCheckAt = now; // re-evaluate the cursor cadence at the next tick
        LocalLog.Default.Write("INFO", "away off");

        // Input just resumed: release the idle ladder.
        _idleLadder.Reset();
        _expr.ClearMood(Emotion.Sleepy);
        _agent.SetSettled(false);
        if (!_expr.Enabled) { _awayReturn.Reset(); return; }
        var plan = _awayReturn.OnReturn(now, new ReturnGates(
            Held: _dragging || _drag.IsPressed,
            FullscreenHidden: FullscreenNow(),
            ActivityLow: _activityLevel == ActivityLevel.Calm,
            BubblesOn: _bubblesOn));
        if (plan.Happy) _expr.NoteMood(Emotion.Happy, now, ExpressionTuning.GreetHappyFor);
        if (plan.Excited) _expr.NoteMood(Emotion.Excited, now, ExpressionTuning.GreetExcitedFor);
        if (plan.WelcomeBubble && !RoutineBubbleBlocked()) TryShowBubble(BubbleKey.WelcomeBack, now, critical: false);
        if (plan.Affection) { _needs.Pet(DateTimeOffset.UtcNow); _needsDirty = true; }
    }

    /// <summary>
    /// Phase 14 feeder: idle ladder, chase pounce and invite, look toward the cursor. Runs from PollInput only, so it
    /// adds no timer or wake. Never logs or stores the idle duration or the cursor position.
    /// </summary>
    private void FeedFeel(TimeSpan now, uint idle, PxPoint? cursor)
    {
        if (!_expr.Enabled)
        {
            _ = _agent.TakeChaseArrival();
            _agent.ArmPounce(null);
            _idleLadder.Reset();
            _agent.SetSettled(false);
            return;
        }

        var restingIdle = _agent.Phase == AgentPhase.Resting && _agent.Activity == PetActivity.None;
        var blocked = !restingIdle || _dragging || _drag.IsPressed || _gliding || _iconHold || _vis.IsHidden
            || FullscreenNow()
            || _needs.Current.Hunger < NeedsThresholds.Hungry
            || _needs.Current.Energy < NeedsThresholds.Tired
            || _needs.Current.Happiness < NeedsThresholds.Sad;

        if (idle < InputIdle.ActiveWindowMs)
        {
            _idleLadder.Reset();
            _expr.ClearMood(Emotion.Sleepy);
            _agent.SetSettled(false);
        }
        else
        {
            var ev = _idleLadder.Update(idle, _activityLevel, blocked);
            if (ev == LadderEvent.Yawn)
                _agent.TryPlayClip(_pack.Manifest.Animations.ContainsKey("fidget_yawn") ? "fidget_yawn" : "sit", TimeSpan.FromSeconds(1.5));
            if (!blocked && (ev == LadderEvent.Drowsy || _idleLadder.Drowsy))
            {
                _expr.NoteMood(Emotion.Sleepy, now, ExpressionTuning.DrowsyRefreshFor);
                _agent.SetSettled(true);
            }
        }

        var chasing = _agent.IsChasing;
        if (chasing && !_feelWasChasing) _chasePlay.NoteChaseStarted();
        _feelWasChasing = chasing;
        var gates = new PlayGates(_chaseOn, true, FullscreenNow(),
            _dragging || _drag.IsPressed || _vis.IsHidden || _away.IsAway);
        var arrived = _agent.TakeChaseArrival();
        _agent.ArmPounce(_chasePlay.ShouldArmPounce(gates) ? (_pack.Manifest.Animations.ContainsKey("jump") ? "jump" : "happy") : null);
        if (arrived && _chasePlay.OnChaseArrival(now, gates) == PlayAction.Pounce)
        {
            _expr.NoteMood(Emotion.Excited, now, ExpressionTuning.PounceExcitedFor);
            SoundChaseCatch();
        }

        if (cursor is not { } c) return;
        var dx = c.X - _sim.Cx;
        switch (_chasePlay.Update(now, idle, Math.Abs(dx) / _scale, gates))
        {
            case PlayAction.Invite:
                _agent.SitFor(TimeSpan.FromSeconds(ChasePlay.InviteMaxSeconds));
                _expr.NoteMood(Emotion.Curious, now, ExpressionTuning.InviteCuriousFor);
                break;
            case PlayAction.GiveUp:
                _expr.ClearMood(Emotion.Curious);
                break;
        }

        if (!_cursorPolling) return;
        var hasLook = _pack.Manifest.Animations.ContainsKey("fidget_look");
        var skinHasLook = hasLook || _pack.Manifest.Animations.ContainsKey("turn");
        var restingAwake = restingIdle && !_away.IsAway;
        var d = _lookPolicy.Evaluate(new LookInputs(dx, skinHasLook, true, restingAwake,
            _activityLevel == ActivityLevel.Calm, _agent.View.FacingLeft ? -1 : 1), now);
        if (d.Face != 0) _agent.FaceToward(d.Face);
        if (d.Glance && hasLook) _agent.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1.0));
    }
}
