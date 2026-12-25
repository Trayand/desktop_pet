using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows;
using DesktopPet.Platform.Windows.Shell;

namespace DesktopPet.App;

internal sealed partial class PetInstance
{
    // Distinctly named wrappers (D-37a): the pinned signatures stay private.
    internal IReadOnlyList<PxRect> OccludersForPrank() => PrankOccluders();

    private static bool IsRequired(string anim) => Array.IndexOf(PackLimits.RequiredAnimations, anim) >= 0;

    /// <summary>
    /// D-25 / D-07: a broken optional animation plays its BASE variant (the AnimationChains.For result of the action that
    /// produced it), never idle frame 0 unless that is the base; with Expressive off it is idle exactly as in Phase 8.
    /// </summary>
    private (string Anim, int Index) BrokenFallback(string anim, int index)
    {
        if (_expr.Enabled)
        {
            var b = _expr.BaseFor(_pack, anim);
            if (!_brokenAnims.Contains(b.Animation))
            {
                var n = _frames.FrameCount(b.Animation);
                return (b.Animation, b.Hold == HoldKind.FirstFrame || n < 1 ? 0 : index % n);
            }
        }
        return ("idle", index % _frames.FrameCount("idle"));
    }

    internal void Show(string anim, int index, bool mirror, PxPoint pos)
    {
        if (_sleeping) return; // nothing may re-show the pet while it sleeps in the house
        if (_brokenAnims.Contains(anim))
        {
            (anim, index) = BrokenFallback(anim, index);
        }
        // Pitfall: compare the frame index and mirror too, or animations freeze after frame 0.
        if (_hasShown && anim == _shownAnim && index == _shownIndex && mirror == _shownMirror
            && pos == _shownPos && _scale == _shownScale && _fx.EmoteVersion == _shownEmoteVersion) return;

        FrameBuffer frame;
        try
        {
            frame = _frames.Get(anim, index, mirror, _scale);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            if (IsRequired(anim))
            {
                // WR-01: required animations are never marked broken; keep the last frame on screen.
                LogOnce($"Animation '{anim}' failed to decode", ex);
                return;
            }
            // D-07: an optional animation that fails its lazy decode is broken for the session; play idle instead.
            _brokenAnims.Add(anim);
            LocalLog.Default.Write("ERROR", $"Animation '{anim}' failed to decode; using idle for this session", ex);
            (anim, index) = BrokenFallback(anim, index);
            frame = _frames.Get(anim, index, mirror, _scale);
        }

        // D-10: emotes are composited into the pet frame (cached per frame+emote, so no per-tick allocation).
        frame = _fx.ApplyEmote(frame, _proc.Elapsed);
        var emoteVersion = _fx.EmoteVersion;

        if (_diagOn)
        {
            var t0 = Stopwatch.GetTimestamp();
            _window.Present(frame, pos);
            _lastFrameMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            _presentStamps.Enqueue(Stopwatch.GetTimestamp());
            _lastFrame = frame;
        }
        else
        {
            _window.Present(frame, pos);
        }

        _shownAnim = anim;
        _shownIndex = index;
        _shownMirror = mirror;
        _shownPos = pos;
        _shownScale = _scale;
        _shownEmoteVersion = emoteVersion;
        _hasShown = true;
        if (!_firstPresentedRaised && !_vis.IsHidden && !_disposed)
        {
            _host.HostRaiseFirstPresented();
        }
        if (_diagOn) RaiseDiagnostics();
    }

    /// <summary>D-09 / D-33: per pet (the coordinator enumerates once): build top segments from the BASE world and give the simulation base + segments.</summary>
    internal void RefreshPetSurfaces()
    {
        if (_vis.IsHidden) return; // frozen and invisible: keep the old surfaces, compute nothing
        _agent.SetOccluders(PrankOccluders());
        var minWidth = _bodyWidthPx + (int)Math.Round(16 * _scale);
        var fresh = SurfaceGeometry.TopSegments(_facts, _monitors, _baseWorld, _bodyWidthPx, _size, minWidth);
        _surfaces = ApplySupportPolicy(fresh, _proc.Elapsed, out var glideToFloor);
        _world = _baseWorld.WithSurfaces(_surfaces);
        _sim.SetWorld(_world);
        _agent.RevalidateWindowRest(); // whole desktop: a window that moved, closed or was covered ends a rest on its top
        _agent.RevalidateFlight(); // ADR 0023: the same for a flight towards a window
        if (_agent.CanWindowClimb) { _agent.SetWindowEdges(WindowEdges.Compute(_facts)); _agent.RevalidateWindowClimb(); } // ADR 0029: window sides, only for climbers
        if (glideToFloor) GlideToFloor();
    }

    private IReadOnlyList<PxRect> PrankOccluders()
    {
        var list = new List<PxRect>();
        foreach (var f in _facts)
            if (WindowSurfaceFilter.IsOccluder(f)) list.Add(f.Frame);
        return list;
    }

    /// <summary>D-04: freeze and hide. Releases any press/glide first; the next Tick after return re-syncs the ridden window.</summary>
    internal void EnterHidden(string label)
    {
        try { _sound.Stop(); } catch { }
        AbortIconPlay(release: false); // a visit never survives a hide (the agent is frozen below)
        if (_gliding) EndGlide();
        if (_drag.IsPressed || _dragging)
        {
            _drag.Up(_lastCursor);
            _dragging = false;
            _expr.NoteHeld(false, TimeSpan.Zero);
            _swing.Reset();
            _agent.Release(0, 0, false);
        }
        _glideCancelled = false;
        _throw.Clear();
        _tracker?.SetRiddenWindow(null);
        _ridden = null;
        _ghost = Array.Empty<SurfaceSegment>();
        _support.Reset();
        _topmost.Clear();
        _agent.SetFrozen(true);
        _host.ReleaseClaimsOnHide(this); // D-24, Pitfall 10: a hidden pet never keeps a prop claim
        _schedule.Clear();
        _window.SetVisible(false);
        _fx.HideAll(silentQuitAbort: true);
        _hover.Reset();
        _shakeStart = null;
        _hasShown = false; // the first Show after return must redraw
        ScheduleNext();
        LocalLog.Default.Write("INFO", label);
    }

    /// <summary>D-04: runs after the visibility aggregate reports not hidden. Same position, instant recovery, no focus steal.</summary>
    internal void ExitHidden(string label)
    {
        RefreshWorld("fullscreen-exit");
        _agent.SetFrozen(false);
        if (_trayGate.IsFrozen) _agent.SetFrozen(true); // Explorer restart still in progress
        _clock.Reset();
        PollInput(_proc.Elapsed); // refresh the away state before the next tick
        if (_sleeping)
        {
            ScheduleNext(); // asleep in the house: the pet window stays hidden until WakePet
            LocalLog.Default.Write("INFO", label);
            return;
        }
        _hasShown = false;
        _window.SetVisible(true); // SW_SHOWNOACTIVATE
        RecoverIfInvalid(animate: false);
        if (_paused) ShowPaused(); else PresentView();
        ScheduleNext();
        LocalLog.Default.Write("INFO", label);
    }

    /// <summary>
    /// MOVE-04 / D-10 / D-06: loss of support is debounced. While the verdict is Pending (or a Win+D hold is active) the
    /// pet's last segment stays in the world as a ghost and a follow-up enumeration is requested; only a Lost verdict
    /// drops it so the normal Phase 3 fall plays. An expired hold asks the caller for a glide to the floor instead.
    /// </summary>
    private IReadOnlyList<SurfaceSegment> ApplySupportPolicy(IReadOnlyList<SurfaceSegment> fresh, TimeSpan now, out bool glideToFloor)
    {
        glideToFloor = false;
        var hold = _showDesktop.Evaluate(now); // once per call; clears a stale hold
        var id = _sim.SupportSurfaceId;
        if (id is not { } sid)
        {
            _support.Reset();
            _ghost = Array.Empty<SurfaceSegment>();
            return fresh;
        }

        var floorTolPx = PhysicsTuning.Default.FloorTolArt * _scale;
        if (SurfaceGeometry.SupportsAt(fresh, sid, _sim.Cx, _sim.FeetY, floorTolPx))
        {
            _support.Reset();
            _ghost = Array.Empty<SurfaceSegment>();
            return fresh;
        }

        if (hold == HoldState.Expired)
        {
            // The windows did not come back: glide to the floor (180 ms SnapGlide) instead of plunging.
            _ghost = Array.Empty<SurfaceSegment>();
            _support.Reset();
            glideToFloor = true;
            return fresh;
        }

        var pending = hold == HoldState.Holding;
        if (!pending)
        {
            var verdict = _support.Observe(false, now);
            if (verdict == SupportVerdict.Lost)
            {
                _ghost = Array.Empty<SurfaceSegment>();
                _support.Reset();
                return fresh; // no floor: the next Step reports FellOff and the pet falls
            }
            pending = true;
        }

        _ghost = _surfaces.Where(s => s.Id == sid).ToArray();
        var delay = hold == HoldState.Holding
            ? _showDesktop.UntilHoldEnd(now) ?? SupportDebounce.AbsentWindow
            : SupportDebounce.AbsentWindow;
        _tracker?.RequestAfter(now, delay);
        return fresh.Concat(_ghost).ToArray();
    }

    /// <summary>D-06: the Win+D hold expired with the support still gone; glide to the floor below with the Phase 3 SnapGlide.</summary>
    private void GlideToFloor()
    {
        if (_gliding || _drag.IsPressed || _dragging) return;
        var f = _baseWorld.FloorBelow(_sim.Cx, _sim.FeetY, PhysicsTuning.Default.FloorTolArt * _scale);
        if (f is double floorY) StartGlide(TopLeft, TopLeftOf(_sim.Cx, floorY));
        else RecoverIfInvalid(animate: false);
    }

    private static readonly TimeSpan s_shakeDuration = TimeSpan.FromSeconds(ShakeOffset.DurationSeconds);

    /// <summary>The frame to draw for the agent's current view (D-07): chain choice, frame index, facing mirror.</summary>
    private (string Anim, int Index, bool Mirror, AnimationFrame? Frame, HoldKind Hold) CurrentFrame()
    {
        var view = _agent.View;
        if (_expr.Enabled && _blend.Enabled)
        {
            // LIFE-04: a presentation clip (anticipation, settle, turn, fidget) replaces the frame; null keeps the 09-10 path.
            var bv = new BlendView(view.Anim, view.FacingLeft, view.Moving, RestingIdleForBlend(view), view.AnimStart);
            if (_blend.Update(_agent.Now, bv, _pack, _expr, _brokenAnims) is { } bf)
                return (bf.Animation, bf.Index, Facing.NeedsMirror(view.FacingLeft, _pack.Manifest.FacesLeft), null, HoldKind.None);
        }
        var choice = _expr.Enabled
            ? _expr.Resolve(_pack, view.Anim, view.AnimStart, _brokenAnims) ?? AnimationChains.For(_pack, view.Anim)
            : AnimationChains.For(_pack, view.Anim);
        var def = _pack.Manifest.Animations[choice.Animation];
        var count = _frames.FrameCount(choice.Animation);
        var mirror = Facing.NeedsMirror(view.FacingLeft, _pack.Manifest.FacesLeft);
        switch (choice.Hold)
        {
            case HoldKind.FirstFrame: return (choice.Animation, 0, mirror, null, choice.Hold);
            case HoldKind.LastFrame: return (choice.Animation, Math.Max(0, count - 1), mirror, null, choice.Hold);
        }
        var f = AnimationPlayer.FrameAt(_agent.Now - view.AnimStart, count, def.Fps * choice.FpsMultiplier, def.Loop);
        return (choice.Animation, f.Index, mirror, f, choice.Hold);
    }

    /// <summary>LIFE-02: fidgets belong to the Idle state only (resting on idle, awake, not held, not away, not paused).</summary>
    private bool RestingIdleForBlend(AgentView view) =>
        _agent.Phase == AgentPhase.Resting && view.Anim == "idle" && !view.Moving
        && _agent.Activity == PetActivity.None && _sim.State == MotionState.Grounded
        && !_dragging && !_drag.IsPressed && !_paused && !_away.IsAway && !_iconHold && !_gliding && !_sleeping;

    internal void PresentView()
    {
        var (anim, index, mirror, _, _) = CurrentFrame();
        var pos = PrankPinned(anim, index, mirror, TopLeft);
        if (_shakeStart is { } s)
        {
            // Window translation only: never added to _sim or to saved positions.
            var el = _proc.Elapsed - s;
            if (el < s_shakeDuration) pos = new PxPoint(pos.X + (int)Math.Round(ShakeOffset.OffsetPx(el, _scale)), pos.Y);
        }
        Show(anim, index, mirror, pos);
    }


    /// <summary>
    /// D-32: wake time for an animated grab clip while held, so a settled dangle does not freeze the loop (Expressive ON only).
    /// Resolves the clip exactly as <see cref="RenderHeld"/> does (the pick is cached per hold). Null when not holding, or when
    /// the clip is a still (Hold set, one frame) and no grabbed-to-dangling switch is pending. The 0.6 s switch adds one wake.
    /// </summary>
    private TimeSpan? GrabClipDeadline()
    {
        if (!_dragging) return null;
        var held = _heldWatch.Elapsed;
        var burst = _struggle.BurstActive;
        var choice = _expr.ResolveHeld(_pack, GrabState.Action(held, burst), _holdStartProc, _brokenAnims)
            ?? AnimationChains.For(_pack, burst ? "struggle" : "held");
        TimeSpan? until = GrabState.UntilGrabbedEnds(held);
        if (choice.Hold == HoldKind.None && _pack.Manifest.Animations.TryGetValue(choice.Animation, out var def))
        {
            var count = _frames.FrameCount(choice.Animation);
            if (count > 1)
            {
                var f = AnimationPlayer.FrameAt(held, count, def.Fps * choice.FpsMultiplier, def.Loop);
                if (!f.Finished && (until is null || f.UntilNext < until)) until = f.UntilNext;
            }
        }
        return until;
    }

    /// <summary>Per tick for this pet: expire effects, refresh the state emote, hungry bubble (11-11b: moved from the coordinator, one pass per pet).</summary>
    internal void TickPetEffects(TimeSpan now)
    {
        if (_shakeStart is { } s && now - s >= s_shakeDuration) _shakeStart = null;
        _fx.Tick(now);
        _fx.SetStateEmote(EmotePicker.State(_needs.Current, napping: _away.IsAway, sleeping: false));
        var hungry = _needs.Current.Hunger < NeedsThresholds.Hungry;
        if (!hungry) _wasHungry = false;
        else if (!_wasHungry && !RoutineBubbleBlocked() && TryShowBubble(BubbleKey.Hungry, now, critical: false)) _wasHungry = true;
    }

    private void AfterMainPresent(TimeSpan now)
    {
        if (_welcomeBackPending && _hasShown)
        {
            _welcomeBackPending = false;
            if (_bubblesOn) TryShowBubble(BubbleKey.WelcomeBack, now, critical: true); // D-11
        }
        if (_fx.HasBubbleWindow || _fx.QuitPromptActive)
        {
            var petRect = PxRect.FromTopLeft(TopLeft, _size, _size);
            var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, petRect.Center);
            if (mon is not null) _fx.Reposition(petRect, mon.WorkArea);
        }
    }
}
