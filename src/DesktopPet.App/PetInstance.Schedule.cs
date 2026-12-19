using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

internal sealed partial class PetInstance
{
    // Distinctly named wrapper (D-37a): the pinned signature stays private.
    internal void ScheduleNow() => ScheduleNext();

    private void ScheduleNext()
    {
        if (_disposed) return;
        LoopInputs inputs;
        if (_pause.IsPaused)
        {
            // D-31: a system pause schedules nothing, except the W-11 deadline (one extra deadline in the single slot).
            // No timer, no thread. The pranks request no wakeup here.
            var dl = _disconnectFallback.Deadline;
            if (dl is null)
            {
                _lastScheduledWait = null;
                _loop.Schedule(null);
                return;
            }
            var rem = dl.Value - _proc.Elapsed;
            inputs = new LoopInputs(false, null, null, rem < TimeSpan.Zero ? TimeSpan.Zero : rem, null, _diagOn, false);
        }
        else if (_vis.IsHidden)
        {
            // D-04: no frame, behaviour or struggle deadlines; only the debounce / revalidate pass.
            inputs = new LoopInputs(PropsMoving, null, null, UntilRevalidate(), null, _diagOn, _pause.IsPaused,
                UntilEffectEnd: _sleeping ? _needs.UntilSleepWake() : null, UntilPrankDue: UntilPrankDue());
        }
        else if (_sleeping)
        {
            // D-16: asleep in the house = no frame or behaviour deadlines; only revalidate and the sleep wake.
            inputs = new LoopInputs(PropsMoving, null, null, UntilRevalidate(), null, _diagOn, _pause.IsPaused,
                UntilEffectEnd: _needs.UntilSleepWake(), UntilPrankDue: UntilPrankDue());
        }
        else if (_gliding)
        {
            inputs = new LoopInputs(true, null, null, null, null, _diagOn, _pause.IsPaused, UntilPrankDue: UntilPrankDue());
        }
        else if (_iconHold && !_drag.IsPressed)
        {
            // Icon play hop/sit/push: treated as Moving (16 ms); the visit lasts about 10 s.
            inputs = new LoopInputs(true, null, null, UntilRevalidate(), null, _diagOn, _pause.IsPaused, UntilPrankDue: UntilPrankDue());
        }
        else if (_dragging)
        {
            // D-24 / D-11: a still hold costs one wake per burst boundary and nothing between.
            var moving = !_swing.IsSettled || _struggle.BurstActive || PropsMoving;
            inputs = new LoopInputs(moving, _expr.Enabled && !_paused ? GrabClipDeadline() : null, null, UntilRevalidate(), UntilStruggleChange: _struggle.UntilNextChange(_heldWatch.Elapsed), _diagOn, _pause.IsPaused, UntilPrankDue: UntilPrankDue(),
                UntilEmotionExpiry: _expr.Enabled && !_paused ? _expr.UntilEmotionExpiry(_proc.Elapsed) : null);
        }
        else if (_paused || _drag.IsPressed)
        {
            inputs = new LoopInputs((RideActive && !_drag.IsPressed) || PropsMoving, _expr.Enabled && !_paused ? GrabClipDeadline() : null, null, UntilRevalidate(), null, _diagOn, _pause.IsPaused,
                UntilEffectEnd: _fx.UntilNextExpiry(_proc.Elapsed), UntilPrankDue: UntilPrankDue(),
                UntilEmotionExpiry: _expr.Enabled && !_paused ? _expr.UntilEmotionExpiry(_proc.Elapsed) : null);
        }
        else
        {
            var view = _agent.View;
            TimeSpan? untilFrame = null;
            if (!view.Moving)
            {
                var cur = CurrentFrame();
                if (cur.Hold == HoldKind.None && cur.Frame is { Finished: false } fr) untilFrame = fr.UntilNext;
            }
            // The 1 s annoyed shake keeps the loop Moving (16 ms) until the Tick that clears it.
            var tnow = _proc.Elapsed;
            var untilInput = _nextInputCheckAt - tnow;
            if (untilInput < TimeSpan.Zero) untilInput = TimeSpan.Zero;
            inputs = new LoopInputs(view.Moving || RideActive || _shakeStart is not null || _agent.PrankPinActive || PropsMoving || _prankInfo.NeedsFastTicks, untilFrame, _agent.UntilBehaviourEnd, UntilRevalidate(), null, _diagOn, _pause.IsPaused,
                UntilCursorPoll: _cursorPolling ? untilInput : null,
                UntilInputCheck: _cursorPolling ? null : untilInput,
                UntilNeedsSave: NeedsSaveDelay(), UntilEffectEnd: _fx.UntilNextExpiry(tnow),
                UntilIconPlay: IconPlayDeadline(), // UntilIconPlay: the single loop slot, no timer of its own
                UntilPrankDue: UntilPrankDue(),
                UntilClip: _blend.UntilClip(_agent.Now), UntilFidget: _blend.UntilFidget(_agent.Now),
                UntilEmotionExpiry: _expr.UntilEmotionExpiry(tnow), // all null while Expressive is off
                UntilReactionBoundary: _react.UntilReactionBoundary(ReactionNow(), _reactSettings, _vis.IsHidden, _paused)); // REACT-01 D-20: null when OFF, hidden or paused
        }
        var wait = LoopPlanner.Decide(inputs);
        _lastScheduledWait = wait;
        _loop.Schedule(wait);
    }
}
