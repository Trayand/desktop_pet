using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class LoopPlannerTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);
    private static LoopInputs In(bool moving = false, double? frame = null, double? end = null, double? pass = null,
        double? struggle = null, bool diag = false, bool paused = false) =>
        new(moving, frame is { } f ? Ms(f) : null, end is { } e ? Ms(e) : null,
            pass is { } p ? Ms(p) : null, struggle is { } s ? Ms(s) : null, diag, paused);

    [Fact]
    public void SystemPaused_wins() => LoopPlanner.Decide(In(moving: true, diag: true, paused: true)).ShouldBeNull();

    [Fact]
    public void Moving_is_active() => LoopPlanner.Decide(In(moving: true, frame: 200, end: 5)).ShouldBe(Ms(16));

    [Fact]
    public void Resting_frame_change() => LoopPlanner.Decide(In(frame: 200, end: 5000)).ShouldBe(Ms(200));

    [Fact]
    public void Resting_behaviour_end_sooner() => LoopPlanner.Decide(In(frame: 200, end: 50)).ShouldBe(Ms(50));

    [Fact]
    public void Resting_revalidate_pass_sooner() => LoopPlanner.Decide(In(frame: 200, end: 5000, pass: 30)).ShouldBe(Ms(30));

    [Fact]
    public void Resting_struggle_sooner() => LoopPlanner.Decide(In(frame: 200, end: 5000, struggle: 10)).ShouldBe(Ms(10));

    [Fact]
    public void Sleeping_pet_wakes_at_end() => LoopPlanner.Decide(In(frame: null, end: 30000)).ShouldBe(Ms(30000));

    [Fact]
    public void Nothing_pending_is_null() => LoopPlanner.Decide(In()).ShouldBeNull();

    [Fact]
    public void Nothing_pending_with_diagnostics_is_250() => LoopPlanner.Decide(In(diag: true)).ShouldBe(Ms(250));

    [Fact]
    public void Diagnostics_caps_long_deadline() => LoopPlanner.Decide(In(end: 5000, diag: true)).ShouldBe(Ms(250));

    [Fact]
    public void Negative_deadline_is_zero() => LoopPlanner.Decide(In(end: -5)).ShouldBe(TimeSpan.Zero);

    private static LoopInputs Ext(bool moving = false, bool paused = false, double? poll = null, double? check = null,
        double? save = null, double? effect = null) =>
        new(moving, null, null, null, null, false, paused,
            poll is { } a ? Ms(a) : null, check is { } b ? Ms(b) : null,
            save is { } c ? Ms(c) : null, effect is { } d ? Ms(d) : null);

    [Fact]
    public void Cursor_poll_matches_idle_wait() =>
        LoopPlanner.Decide(Ext(poll: 200)).ShouldBe(LoopScheduler.NextWait(LoopMode.Idle, Ms(200), false));

    [Fact]
    public void New_fields_minimum_wins() => LoopPlanner.Decide(Ext(check: 15000, effect: 3000)).ShouldBe(Ms(3000));

    [Fact]
    public void New_fields_do_not_override_moving() => LoopPlanner.Decide(Ext(moving: true, poll: 200)).ShouldBe(Ms(16));

    [Fact]
    public void New_fields_do_not_override_paused() => LoopPlanner.Decide(Ext(paused: true, poll: 200)).ShouldBeNull();

    [Fact]
    public void New_field_negative_is_zero() => LoopPlanner.Decide(Ext(save: -5)).ShouldBe(TimeSpan.Zero);

    private static LoopInputs P7(bool moving = false, bool paused = false, double? icon = null, double? prank = null,
        double? end = null) =>
        new(moving, null, end is { } e ? Ms(e) : null, null, null, false, paused,
            UntilIconPlay: icon is { } a ? Ms(a) : null, UntilPrankDue: prank is { } b ? Ms(b) : null);

    [Fact]
    public void Phase7_inputs_default_to_unchanged_decision() =>
        LoopPlanner.Decide(In(frame: 200, end: 5000)).ShouldBe(LoopPlanner.Decide(P7(end: 5000) with { UntilFrameChange = Ms(200) }));

    [Fact]
    public void Icon_play_and_prank_due_take_minimum() =>
        (LoopPlanner.Decide(P7(icon: 5000, end: 60000)), LoopPlanner.Decide(P7(icon: 5000, prank: 2000, end: 60000)))
            .ShouldBe((LoopScheduler.NextWait(LoopMode.Idle, Ms(5000), false), LoopScheduler.NextWait(LoopMode.Idle, Ms(2000), false)));

    [Fact]
    public void Phase7_inputs_do_not_override_paused_or_moving()
    {
        LoopPlanner.Decide(P7(paused: true, icon: 10, prank: 10)).ShouldBeNull();
        LoopPlanner.Decide(P7(moving: true, icon: 10000)).ShouldBe(Ms(16));
    }

    [Fact]
    public void Phase7_negative_values_clamp_to_zero()
    {
        LoopPlanner.Decide(P7(icon: -5)).ShouldBe(TimeSpan.Zero);
        LoopPlanner.Decide(P7(prank: -5)).ShouldBe(TimeSpan.Zero);
    }

    // ---- 09-11 D-32: the dragging branch with a settled swing and no burst

    private static LoopInputs Drag(double? frame, double? struggle) =>
        new(false, frame is { } f ? Ms(f) : null, null, null, struggle is { } s ? Ms(s) : null, false, false);

    [Fact]
    public void Settled_drag_with_animated_dangling_wakes_on_the_frame_deadline()
    {
        LoopPlanner.Decide(Drag(250, 4000)).ShouldBe(Ms(250));
        LoopPlanner.Decide(Drag(250, null)).ShouldBe(Ms(250));
    }

    [Fact]
    public void Settled_drag_without_deadline_or_struggle_change_is_paused_old_behaviour()
    {
        LoopPlanner.Decide(Drag(null, null)).ShouldBeNull();
        LoopPlanner.Decide(Drag(null, 4000)).ShouldBe(Ms(4000));
    }

    [Fact]
    public void Hidden_sleeping_gliding_and_paused_shapes_are_unchanged()
    {
        // hidden / sleeping: revalidate (or sleep wake) only
        LoopPlanner.Decide(new LoopInputs(false, null, null, Ms(1000), null, false, false)).ShouldBe(Ms(1000));
        LoopPlanner.Decide(new LoopInputs(false, null, null, Ms(1000), null, false, false, UntilEffectEnd: Ms(500))).ShouldBe(Ms(500));
        // gliding: Moving
        LoopPlanner.Decide(new LoopInputs(true, null, null, null, null, false, false)).ShouldBe(Ms(16));
        // user pause / pressed: revalidate only, no frame deadline, nothing else = revalidate wait
        LoopPlanner.Decide(new LoopInputs(false, null, null, Ms(2000), null, false, false)).ShouldBe(Ms(2000));
        // system pause
        LoopPlanner.Decide(new LoopInputs(false, null, null, Ms(2000), null, false, true)).ShouldBeNull();
    }

    // ---- 09-12: UntilClip, UntilFidget, UntilEmotionExpiry (trailing optional fields)

    private static LoopInputs Rest(double? clip = null, double? fidget = null, double? emotion = null, bool moving = false, bool paused = false) =>
        new(moving, null, null, null, null, false, paused,
            UntilClip: clip is { } c ? Ms(c) : null,
            UntilFidget: fidget is { } f ? Ms(f) : null,
            UntilEmotionExpiry: emotion is { } e ? Ms(e) : null);

    [Fact]
    public void Clip_fidget_and_emotion_expiry_together_decide_the_minimum()
        => LoopPlanner.Decide(Rest(clip: 80, fidget: 30000, emotion: 5000)).ShouldBe(Ms(80));

    [Fact]
    public void Each_new_deadline_alone_is_honoured()
    {
        LoopPlanner.Decide(Rest(clip: 80)).ShouldBe(Ms(80));
        LoopPlanner.Decide(Rest(fidget: 30000)).ShouldBe(Ms(30000));
        LoopPlanner.Decide(Rest(emotion: 5000)).ShouldBe(Ms(5000));
    }

    [Fact]
    public void Negative_new_deadlines_clamp_to_zero()
    {
        LoopPlanner.Decide(Rest(clip: -5)).ShouldBe(TimeSpan.Zero);
        LoopPlanner.Decide(Rest(fidget: -1, emotion: 50)).ShouldBe(TimeSpan.Zero);
        LoopPlanner.Decide(Rest(emotion: -10)).ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Moving_still_wins_and_system_pause_still_returns_null_with_the_new_fields()
    {
        LoopPlanner.Decide(Rest(clip: 80, fidget: 10, emotion: 10, moving: true)).ShouldBe(Ms(16));
        LoopPlanner.Decide(Rest(clip: 80, fidget: 10, emotion: 10, paused: true)).ShouldBeNull();
    }

    // ---- 10-11: UntilReactionBoundary (last optional field)
    private static LoopInputs Boundary(double? boundary, double? frame = null, double? end = null, bool moving = false, bool paused = false) =>
        new(moving, frame is { } f ? Ms(f) : null, end is { } e ? Ms(e) : null, null, null, false, paused,
            UntilReactionBoundary: boundary is { } b ? Ms(b) : null);

    [Fact]
    public void Reaction_boundary_alone_waits_exactly_that_long() =>
        LoopPlanner.Decide(Boundary(300000)).ShouldBe(LoopScheduler.NextWait(LoopMode.Idle, Ms(300000), false));

    [Fact]
    public void Reaction_boundary_takes_part_in_the_minimum()
    {
        LoopPlanner.Decide(Boundary(300000, end: 3000)).ShouldBe(Ms(3000));
        LoopPlanner.Decide(Boundary(2000, frame: 5000)).ShouldBe(Ms(2000));
    }

    [Fact]
    public void Reaction_boundary_does_not_override_moving_or_system_pause()
    {
        LoopPlanner.Decide(Boundary(2000, moving: true)).ShouldBe(Ms(16));
        LoopPlanner.Decide(Boundary(2000, paused: true)).ShouldBeNull();
    }

    [Fact]
    public void Reaction_boundary_negative_is_clamped_to_zero() =>
        LoopPlanner.Decide(Boundary(-5)).ShouldBe(TimeSpan.Zero);

    [Fact]
    public void Inputs_with_the_new_fields_null_decide_exactly_what_they_did_before()
    {
        LoopPlanner.Decide(Rest()).ShouldBeNull();
        LoopPlanner.Decide(new LoopInputs(false, Ms(200), Ms(900), Ms(1000), null, false, false)).ShouldBe(Ms(200));
        LoopPlanner.Decide(new LoopInputs(false, null, null, Ms(1000), null, false, false, UntilEffectEnd: Ms(500))).ShouldBe(Ms(500));
        LoopPlanner.Decide(new LoopInputs(true, null, null, null, null, false, false)).ShouldBe(Ms(16));
        LoopPlanner.Decide(new LoopInputs(false, null, null, Ms(2000), null, false, true)).ShouldBeNull();
    }
}
