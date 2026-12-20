using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Playful;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows;
using DesktopPet.Platform.Windows.Prank;
using DesktopPet.Platform.Windows.Shell;

namespace DesktopPet.App;

internal sealed partial class PetInstance
{
    // D-37 access rules: coordinator members that have not moved yet are reached through members of the SAME NAME, so the
    // moved bodies below read exactly as they did in the controller. Plan 11-04b deletes the delegate members when the real
    // method moves in.
    private readonly Action _runTick;

    internal readonly PetVisibility _vis = new(); // D-21: this pet's EffectiveHidden predicate
    private SystemPauseGate _pause => _host.HostPause;
    private Stopwatch _proc => _host.HostProc;
    private WorldGeometry _world { get => _host.HostWorld; set => _host.HostWorld = value; }
    private IReadOnlyList<MonitorInfo> _monitors => _host.HostMonitors;
    private IReadOnlySet<int> _fsMonitors => _host.HostFsMonitors;
    internal readonly FullscreenGate _fsGate = new(); // D-25: this pet's own fullscreen hysteresis
    private PrankCoordinator _prank => _host.HostPrank;
    private TrayFreezeGate _trayGate => _host.HostTrayGate;
    private WindowTracker? _tracker => _host.HostTracker;
    private ActivityLevel _activityLevel => _host.HostActivityLevel;
    private bool _bubblesOn => _host.HostBubblesOn;
    private bool _disposed => _host.HostDisposed;
    private ref bool _hiShown => ref _host.HostHiShown;

    private void ReportFailure(string where, Exception ex) => _host.ReportFailure(where, ex);
    private void RefreshWorld(string reason) => _host.HostRefreshWorld(reason);
    private void AbortIconPlay(bool release) => _host.HostAbortIconPlay(release);
    private void OnPauseMaskChanged(PauseReason before, string what) => _host.HostOnPauseMaskChanged(before, what);
    private void RequestRevalidate(WorldEvent e) => _host.HostRequestRevalidate(e);
    private void ApplyScale(double scale, int size) => _host.HostApplyScale(this, scale, size);
    private double ScaleFor(int dpi) => _host.HostScaleFor(dpi);
    private int SizeFor(int dpi) => _host.HostSizeFor(dpi);
    private bool TryShowBubble(BubbleKey key, TimeSpan now, bool critical) => _host.HostTryShowBubble(this, key, now, critical);
    private bool RoutineBubbleBlocked() => _host.HostRoutineBubbleBlocked(this);
    private void PlayCue(SoundCue cue) => _host.HostPlayCue(this, cue);
    private bool _chaseOn => _host.HostChaseOn;
    private void ApplyNeedsMode() => _host.HostApplyNeedsMode();


    /// <summary>Wires the per-pet window events to this instance's own handlers. Never the broadcast world events (D-39).</summary>
    private void WireWindowEvents()
    {
        _window.LeftButtonDown += OnDown;
        _window.MouseMoved += OnMove;
        _window.LeftButtonUp += OnUp;
        _window.RightButtonUp += OnRightUp;
        _window.MouseEntered += OnHoverEnter;
        _window.MouseLeft += OnHoverLeave;
    }

    /// <summary>ADR 0010: a right-click shows this pet's name. No reaction, no drag, no sound; never throws into the WndProc.</summary>
    private void OnRightUp()
    {
        try { _host.HostShowNameBubble(this, _proc.Elapsed); }
        catch (Exception ex) { ReportFailure("Name bubble failed", ex); }
    }

    // ---------------------------------------------------------------- mouse and hover (moved verbatim from the controller)
    // Guarded entry points (plan 03-12): a handler exception is reported, never propagated into the WndProc frame.
    private void OnDown(PxPoint cursor)
    {
        if (_vis.IsHidden) return;
        try { OnDownCore(cursor); }
        catch (Exception ex) { ReportFailure("Mouse handler failed", ex); ResetDragAfterFailure(); }
    }

    private void OnMove(PxPoint cursor)
    {
        if (_vis.IsHidden) return;
        try { OnMoveCore(cursor); }
        catch (Exception ex) { ReportFailure("Mouse handler failed", ex); ResetDragAfterFailure(); }
    }

    private void OnUp(PxPoint cursor)
    {
        if (_vis.IsHidden) return;
        try { OnUpCore(cursor); }
        catch (Exception ex) { ReportFailure("Mouse handler failed", ex); ResetDragAfterFailure(); }
    }

    /// <summary>D-08: hover heart (30 s cooldown). Blocked while pressed, dragging, hidden or paused.</summary>
    private void OnHoverEnter()
    {
        try
        {
            if (_disposed) return;
            WakeFromAway(); // W5: a hover over the pet wakes it at once
            _expr.NoteHover();
            var blocked = _drag.IsPressed || _dragging || _vis.IsHidden || _paused || _pause.IsPaused;
            var now = _proc.Elapsed;
            if (!_hover.OnEnter(now, blocked)) return;
            _fx.ShowEmote(Emote.Heart, now, TimeSpan.FromSeconds(1.5));
            SoundHappy();
            if (!_gliding) PresentCurrent();
            ScheduleNext(); // the heart's expiry wakes the loop
        }
        catch (Exception ex) { ReportFailure("Hover handler failed", ex); }
    }

    private void OnHoverLeave()
    {
        try { _hover.OnLeave(); }
        catch (Exception ex) { ReportFailure("Hover handler failed", ex); }
    }

    private void PresentCurrent()
    {
        if (_paused) ShowPaused(); else PresentView();
    }

    /// <summary>A paused pet stands in its idle frame. ADR 0023: one paused in mid-flight keeps its wings out (first frame of the
    /// clip it was playing) instead of hanging in the air standing.</summary>
    private void ShowPaused()
    {
        if (_agent.Phase is not (AgentPhase.FlyUp or AgentPhase.GlideDown))
        {
            Show(IdleName(), 0, false, TopLeft);
            return;
        }
        var (anim, _, mirror, _, _) = CurrentFrame();
        Show(anim, 0, mirror, TopLeft);
    }

    /// <summary>Best-effort: a half-finished press must not wedge the pet. Each step is individually guarded.</summary>
    private void ResetDragAfterFailure()
    {
        try { _drag.Up(_lastCursor); } catch { }
        _dragging = false;
        _expr.NoteHeld(false, TimeSpan.Zero);
        _glideCancelled = false;
        try { _swing.Reset(); } catch { }
        try { _agent.Release(0, 0, false); } catch { }
    }

    /// <summary>D-11: pets pass through each other, so z-order follows the last interaction. This pet's own window only; the same
    /// one-shot topmost re-assert the coordinator uses (no activation, no new Win32 call, no loop over the roster).</summary>
    private void RaiseOwnWindow()
    {
        if (_vis.IsHidden) return;
        _window.ReassertTopmost();
    }

    private void OnDownCore(PxPoint cursor)
    {
        _pressSnapshot = CaptureDodgeSnapshot(); // D-16: flags only, BEFORE WakeFromAway and Hold
        WakeFromAway(); // W5: a click wakes the pet at once
        if (_pause.IsPaused)
        {
            // A click on the pet proves the desktop is visible: guards against a missed unlock/resume event.
            var before = _pause.Mask;
            _pause.ClearAll();
            OnPauseMaskChanged(before, "System pause cleared by click");
            RequestRevalidate(WorldEvent.SessionUnlock);
        }
        RefreshWorld("press");
        _clock.Reset();
        AbortIconPlay(release: false); // a grab ends any icon visit; Hold() below takes over
        // Grabbing the pet mid-glide cancels the glide where it is (a plain click resumes it).
        if (_gliding)
        {
            _gliding = false;
            _glideCancelled = true;
            _glideWatch.Reset();
            _agent.SetFrozen(false);
        }
        _drag.Down(cursor, TopLeft);
        RaiseOwnWindow(); // D-11: the pet last interacted with is on top
        _agent.Hold();
        _ridden = null; // a grabbed pet receives no ride translations; the next Tick after release re-syncs
        _tracker?.SetRiddenWindow(null);

        // D-25: stamp with Stopwatch at arrival (never the message-queue time).
        var stamp = Stopwatch.GetTimestamp();
        _throw.Clear();
        _swing.Reset();
        _throw.Add(stamp, cursor);
        _lastCursor = cursor;
        _lastMoveStamp = stamp;
        _swingStamp = stamp;
        _cursorVx = 0;
        _lastMoveSign = 1;
        _lastPresentedOffsetPx = 0;
    }

    private void OnMoveCore(PxPoint cursor)
    {
        if (!_drag.IsPressed) return;
        var stamp = Stopwatch.GetTimestamp();
        _throw.Add(stamp, cursor);
        var dtMove = Math.Max(Stopwatch.GetElapsedTime(_lastMoveStamp, stamp).TotalSeconds, 0.001);
        var dx = cursor.X - _lastCursor.X;
        _cursorVx = dx / dtMove;
        if (dx != 0) _lastMoveSign = dx > 0 ? 1 : -1;
        _lastCursor = cursor;
        _lastMoveStamp = stamp;

        var u = _drag.Move(cursor);
        // A sub-threshold press never shows the held frame.
        if (!u.IsDragging) return;
        if (!_dragging)
        {
            _dragging = true;
        }
        if (u.JustStarted)
        {
            RaiseOwnWindow(); // D-11: a dragged pet is on top
            SoundPickUp();
            _heldWatch.Restart();
            _holdStartProc = _proc.Elapsed;
            _thrownPending = false;
            _struggle.Begin();
            _swingStamp = stamp;
        }

        var tl = u.TopLeft;
        var anchor = MonitorLayoutMath.FindMonitorForAnchor(_monitors, PxRect.FromTopLeft(tl, _size, _size).Center);
        if (anchor is not null)
        {
            var newScale = ScaleFor(anchor.Dpi);
            if (newScale != _scale)
            {
                // Candidate rect at the new scale (rescaled grab offset + new size). Commit only if its own
                // center is on the target monitor, otherwise straddling the seam would ping-pong.
                var ratio = newScale / _scale;
                var newSize = SizeFor(anchor.Dpi);
                var candTl = _drag.Preview(cursor, ratio);
                if (MonitorLayoutMath.AcceptsScaleSwitch(anchor, PxRect.FromTopLeft(candTl, newSize, newSize)))
                {
                    _drag.Rescale(ratio);
                    _scale = newScale;
                    _size = newSize;
                    _fx.Scale = _scale;
                    _frames.Preload(_scale);
                    _bodyWidthPx = BodyWidthFor(_scale, _size);
                    _sim.SetScale(_scale, _size, _bodyWidthPx);
                    tl = candTl;
                }
            }
        }
        _heldTl = tl;
        // The simulation sees the un-offset position so release uses the true grab position.
        _sim.SetHeldFeet(tl.X + _size / 2.0, tl.Y + _size);
        StepHeld();
        RenderHeld();
        ScheduleNext(); // swing and struggle keep the loop awake only while they move
    }

    /// <summary>Advances the swing spring and the struggle schedule to now.</summary>
    private void StepHeld()
    {
        var now = Stopwatch.GetTimestamp();
        var dt = Math.Clamp(Stopwatch.GetElapsedTime(_swingStamp, now).TotalSeconds, 0, 0.05);
        _swingStamp = now;
        var stale = Stopwatch.GetElapsedTime(_lastMoveStamp, now).TotalMilliseconds > 60;
        _swing.Step(dt, stale ? 0 : _cursorVx, _size);
        _struggle.Update(_heldWatch.Elapsed);
        // LIFE-03: the emotion model only steps in the default tick branch, so feed and step it during the hold too
        // (a long hold makes the pet Scared). No-ops while Expressive is OFF.
        _expr.NoteHeld(true, _heldWatch.Elapsed);
        _expr.Step(_needs.Current, _away.IsAway, _proc.Elapsed);
    }

    /// <summary>D-23 / PR-30 / D-24: swing and struggle jitter are a window translation, never a sprite-internal shift.</summary>
    private void RenderHeld()
    {
        var held = _heldWatch.Elapsed;
        var burst = _struggle.BurstActive;
        var desired = _swing.OffsetPx + _struggle.JitterOffsetArt(held, _lastMoveSign) * _scale;
        var cx = _heldTl.X + _size / 2.0;
        var feetY = _heldTl.Y + _size;
        var offset = _world.ClampHorizontalOffset(cx, feetY, _bodyWidthPx, _size, desired);
        _lastPresentedOffsetPx = offset;

        var facingLeft = _swing.FacingLeft ^ (burst && _struggle.MirrorFlipped(held));
        var mirror = Facing.NeedsMirror(facingLeft, _pack.Manifest.FacesLeft);

        // LIFE-03: grabbed (first 0.6 s), dangling, struggle through ExpressionState (Scared re-picks at once);
        // Expressive OFF keeps the exact Phase 8 line (D-07, D-03).
        var choice = _expr.Enabled
            ? _expr.ResolveHeld(_pack, GrabState.Action(held, burst), _holdStartProc, _brokenAnims) ?? AnimationChains.For(_pack, burst ? "struggle" : "held")
            : AnimationChains.For(_pack, burst ? "struggle" : "held");
        var index = 0;
        if (choice.Hold == HoldKind.LastFrame)
        {
            index = Math.Max(0, _frames.FrameCount(choice.Animation) - 1);
        }
        else if (choice.Hold != HoldKind.FirstFrame)
        {
            var def = _pack.Manifest.Animations[choice.Animation];
            index = AnimationPlayer.FrameAt(held, _frames.FrameCount(choice.Animation), def.Fps * choice.FpsMultiplier, def.Loop).Index;
        }
        // Size and position change in one UpdateLayeredWindow call.
        Show(choice.Animation, index, mirror, new PxPoint(_heldTl.X + (int)Math.Round(offset), _heldTl.Y));
    }

    // Reached from both WM_LBUTTONUP and WM_CAPTURECHANGED.
    private void OnUpCore(PxPoint cursor)
    {
        if (!_drag.IsPressed) return;
        // D-25: capture the estimate before anything else and without adding a release sample,
        // so the 50 ms stale rule can trigger.
        var releaseStamp = Stopwatch.GetTimestamp();
        var est = _throw.Estimate(releaseStamp, _scale);
        var r = _drag.Up(cursor);
        _clock.Reset();
        RefreshWorld("release");
        if (!r.WasDrag)
        {
            if (_glideCancelled)
            {
                // Click without drag on a pet whose glide was cancelled by the press: resume the glide.
                _glideCancelled = false;
                StartGlide(TopLeft, _glideTo);
            }
            else
            {
                _agent.Cancel(); // D-22: a plain click returns to idle
                if (!TryDodge(cursor)) HandlePlainClick(cursor);
            }
            _runTick();
            return;
        }
        _dragging = false;
        _glideCancelled = false;
        _swing.Reset();

        // A drop on another monitor takes that monitor's scale before the placement is checked.
        var tl = r.TopLeft;
        var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, PxRect.FromTopLeft(tl, _size, _size).Center);
        if (mon is not null && ScaleFor(mon.Dpi) != _scale)
        {
            ApplyScale(ScaleFor(mon.Dpi), SizeFor(mon.Dpi));
            _lastPresentedOffsetPx = 0;
            _heldTl = tl; // size changed: the stored follow position is stale
        }

        // Release from the PRESENTED (swung) position so there is no visible snap.
        var relTopLeftX = _heldTl.X + (int)Math.Round(_lastPresentedOffsetPx);
        var cx = relTopLeftX + _size / 2.0;
        var feetY = _heldTl.Y + _size;
        _lastPresentedOffsetPx = 0;
        var d = ReleaseResolver.Resolve(_world, cx, feetY, _bodyWidthPx, _size, est);
        _sim.SetHeldFeet(cx, feetY);
        _expr.NoteHeld(false, TimeSpan.Zero);
        if (d.Kind == ReleaseKind.Fall)
        {
            _thrownPending = d.Thrown && _expr.Enabled;
            _agent.Release(d.VxArt, d.VyArt, d.Thrown);
        }
        else
        {
            // D-20 has priority: released off-screen or over a gap; glide to the nearest valid placement, then fall.
            StartGlide(new PxPoint(relTopLeftX, _heldTl.Y), TopLeftOf(d.TargetCx, d.TargetFeetY));
        }
        _runTick();
    }

    /// <summary>D-16: flags-only eligibility snapshot from existing members. No policy call, no randomness, no agent side effects.</summary>
    private DodgeEligibility CaptureDodgeSnapshot()
    {
        return new DodgeEligibility(
            Grounded: _sim.State == MotionState.Grounded,
            PhaseAllowsDodge: _agent.Phase is AgentPhase.Resting or AgentPhase.Walking or AgentPhase.Running or AgentPhase.Stunned,
            Chasing: _agent.IsChasing,
            PressedOrDragging: _drag.IsPressed || _dragging,
            PrankBusy: _prank.Active is not null || _prank.CursorGrabActive || _prank.RestorePending,
            PanicLatched: _vis.IsPanicLatched,
            Fullscreen: _fsMonitors.Count > 0 || _fsGate.IsHidden, // fullscreen-only
            Hidden: _vis.IsHidden,
            Paused: _paused || _pause.IsPaused,
            Away: _away.IsAway,
            NappingOrSleepingOrEating: _sleeping || _agent.Activity != PetActivity.None,
            IconHold: _iconHold,
            Gliding: _gliding,
            Frozen: _trayGate.IsFrozen,
            AlreadyDodging: _proc.Elapsed < _dodgeBusyUntil);
    }

    /// <summary>
    /// D-16 / D-14: decide the dodge at plain-click release. Any uncertainty (no snapshot, exception, agent refusal) returns false
    /// so the click succeeds. Presents only the run itself: no bubble, no emote, no click counting.
    /// </summary>
    private bool TryDodge(PxPoint cursor)
    {
        try
        {
            var atPress = _pressSnapshot;
            _pressSnapshot = null;
            if (atPress is not { } press) return false;
            var live = CaptureDodgeSnapshot();
            var now = _proc.Elapsed;
            var runPx = BehaviorSelector.RunSpeedArt * DodgeTuning.RunSeconds * _scale;
            var left = _world.FreeRun(_sim.Cx, _sim.FeetY, _bodyWidthPx, _size, -1, runPx);
            var right = _world.FreeRun(_sim.Cx, _sim.FeetY, _bodyWidthPx, _size, 1, runPx);
            var d = _dodge.Decide(now, _dodgeOn, _activityLevel, press, live, left, right, _scale, cursor.X < _sim.Cx, _dodgeRng);
            if (!d.Dodge) return false;
            if (!_agent.Dodge(d.Direction, TimeSpan.FromSeconds(DodgeTuning.RunSeconds))) return false;
            _dodge.Commit(now);
            _dodgeBusyUntil = now + TimeSpan.FromSeconds(4);
            _expr.NoteDodged();
            LocalLog.Default.Write("INFO", "React: dodge");
            return true;
        }
        catch (Exception ex)
        {
            ReportFailure("Dodge failed", ex);
            return false;
        }
    }

    /// <summary>D-09: pet (heart, +happiness, happy stun, first-of-session Hi) or annoyed (shake, run away). Guarded; never logs.</summary>
    private void HandlePlainClick(PxPoint cursor)
    {
        try
        {
            var now = _proc.Elapsed;
            switch (_clicks.OnPlainClick(now))
            {
                case ClickOutcome.Pet:
                    _expr.NotePetted();
                    _needs.Pet(DateTimeOffset.UtcNow);
                    _needsDirty = true;
                    _fx.ShowEmote(Emote.Heart, now, TimeSpan.FromSeconds(1.5));
                    _agent.Stun(TimeSpan.FromSeconds(1.0), "happy");
                    PlayCue(SoundCue.Petting);
                    if (!_hiShown && !RoutineBubbleBlocked())
                    {
                        _hiShown = true;
                        TryShowBubble(BubbleKey.Hi, now, critical: false);
                    }
                    break;
                case ClickOutcome.Annoyed:
                    _expr.NoteAnnoyed();
                    _fx.ShowEmote(Emote.Exclaim, now, TimeSpan.FromSeconds(1.0));
                    var dir = cursor.X < _sim.Cx ? 1 : -1; // run away from the cursor
                    if (_agent.Annoy(TimeSpan.FromSeconds(1), dir, TimeSpan.FromSeconds(2)))
                        _shakeStart = now;
                    break; // annoyed never changes needs
            }
        }
        catch (Exception ex) { ReportFailure("Click reaction failed", ex); }
    }

    // ---------------------------------------------------------------- glide (D-20)

    // D-20: 180 ms SnapGlide to the nearest valid placement while the agent is frozen; the pet then falls.
    internal void StartGlide(PxPoint from, PxPoint to)
    {
        AbortIconPlay(release: false); // the glide freezes the agent anyway
        _agent.SetFrozen(true);
        _glideLeft =Facing.IsMovingLeft(from, to, _glideLeft);
        _gliding = true;
        _glideFrom = from;
        _glideTo = to;
        _glideWatch.Restart();
    }

    internal void TickGlide()
    {
        var elapsed = _glideWatch.Elapsed;
        var pos = SnapGlide.PositionAt(_glideFrom, _glideTo, elapsed);
        _sim.SetHeldFeet(pos.X + _size / 2.0, pos.Y + _size);
        var choice = AnimationChains.For(_pack, "walk");
        var def = _pack.Manifest.Animations[choice.Animation];
        var wf = AnimationPlayer.FrameAt(elapsed, _frames.FrameCount(choice.Animation), def.Fps * choice.FpsMultiplier, def.Loop);
        Show(choice.Animation, wf.Index, Facing.NeedsMirror(_glideLeft, _pack.Manifest.FacesLeft), pos);
        if (elapsed >= SnapGlide.Duration) EndGlide();
    }

    internal void EndGlide()
    {
        _gliding = false;
        _glideWatch.Reset();
        _sim.SetHeldFeet(_glideTo.X + _size / 2.0, _glideTo.Y + _size);
        _clock.Reset();
        _agent.SetFrozen(false); // resets selection; Airborne above a floor means the pet falls
        if (_trayGate.IsFrozen) _agent.SetFrozen(true); // Explorer restart still in progress (PR-27)
    }

    internal PxPoint TopLeftOf(double cx, double feetY) => new(
        (int)Math.Round(cx - _size / 2.0, MidpointRounding.AwayFromZero),
        (int)Math.Round(feetY - _size, MidpointRounding.AwayFromZero));

    internal string IdleName() => AnimationChains.For(_pack, "idle").Animation;
}
