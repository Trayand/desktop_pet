using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class CursorFollowAboveTests
{
    // feet 520, PetCx 1000, size 100: level band top edge is y 370; y 100 is above, y 700 below.
    private static CursorInputs In(int cx, int cy = 100, int petMon = 0, int curMon = 0, double scale = 1.0,
        bool nap = false, bool allowAbove = true, bool chasing = false, bool climbChasing = false, double feet = 520) =>
        new(new PxPoint(cx, cy), 1000, feet, petMon, curMon, 100, scale, nap, allowAbove, chasing, climbChasing);

    private static readonly TimeSpan T0 = TimeSpan.FromSeconds(100);

    [Fact]
    public void Above_cursor_gives_ChaseAbove_not_ChaseAllowed()
    {
        var d = new CursorFollow().Evaluate(In(1300), T0);
        d.ChaseAbove.ShouldBeTrue();
        d.ChaseAllowed.ShouldBeFalse();
        d.LookDirection.ShouldBe(1);
    }

    [Fact]
    public void AllowAbove_false_or_omitted_never_gives_ChaseAbove()
    {
        new CursorFollow().Evaluate(In(1300, allowAbove: false), T0).ChaseAbove.ShouldBeFalse();
        // Legacy 8-argument constructor: defaults reproduce the old behaviour.
        var legacy = new CursorInputs(new PxPoint(1300, 100), 1000, 520, 0, 0, 100, 1.0, false);
        var d = new CursorFollow().Evaluate(legacy, T0);
        d.ChaseAbove.ShouldBeFalse();
        d.ChaseAllowed.ShouldBeFalse();
        d.LookDirection.ShouldBe(1);
    }

    [Theory]
    [InlineData(370, false)]
    [InlineData(369, true)]
    [InlineData(500, false)]
    [InlineData(700, false)]
    public void Band_boundary(int y, bool expectAbove)
    {
        new CursorFollow().Evaluate(In(1300, cy: y), T0).ChaseAbove.ShouldBe(expectAbove);
    }

    [Fact]
    public void Other_monitor_and_napping()
    {
        var d = new CursorFollow().Evaluate(In(1300, curMon: 1), T0);
        d.ChaseAbove.ShouldBeFalse();
        d.LookDirection.ShouldBe(1);
        new CursorFollow().Evaluate(In(1300, nap: true), T0).ShouldBe(new CursorDecision(0, false, 0, 0, false));
    }

    [Fact]
    public void Directly_above_still_chases_above_with_no_look()
    {
        var d = new CursorFollow().Evaluate(In(1003), T0);
        d.ChaseAbove.ShouldBeTrue();
        d.LookDirection.ShouldBe(0);
        d.ChaseAllowed.ShouldBeFalse();
    }

    [Fact]
    public void Cooldown_blocks_above_until_60s_and_reset_clears()
    {
        var f = new CursorFollow();
        f.NoteChaseStarted(T0);
        f.Evaluate(In(1300), T0 + TimeSpan.FromSeconds(59)).ChaseAbove.ShouldBeFalse();
        f.Evaluate(In(1300), T0 + TimeSpan.FromSeconds(60)).ChaseAbove.ShouldBeTrue();
        f.Evaluate(In(1300), T0 + TimeSpan.FromSeconds(1)).ChaseAbove.ShouldBeFalse();
        f.Reset();
        f.Evaluate(In(1300), T0 + TimeSpan.FromSeconds(1)).ChaseAbove.ShouldBeTrue();
    }

    [Fact]
    public void Scale_does_not_change_above_decision()
    {
        new CursorFollow().Evaluate(In(1300, scale: 2.0), T0).ChaseAbove.ShouldBeTrue();
        new CursorFollow().Evaluate(In(1300, cy: 370, scale: 2.0), T0).ChaseAbove.ShouldBeFalse();
    }

    [Fact]
    public void ClimbChasing_hysteresis_relaxes_the_start_band()
    {
        var f = new CursorFollow();
        // feet 200: cursor y 100 is only 100 above; strict start needs y < 50, so false without ClimbChasing.
        f.Evaluate(In(1300, feet: 200), T0).ChaseAbove.ShouldBeFalse();
        f.Evaluate(In(1300, feet: 200, climbChasing: true), T0).ChaseAbove.ShouldBeTrue();
        // cursor at or below the feet: false even with ClimbChasing.
        f.Evaluate(In(1300, feet: 100, climbChasing: true), T0).ChaseAbove.ShouldBeFalse();
        // AllowAbove false wins over ClimbChasing.
        f.Evaluate(In(1300, allowAbove: false, climbChasing: true), T0).ChaseAbove.ShouldBeFalse();
    }

    [Fact]
    public void ClimbChasing_bypasses_the_cooldown()
    {
        var f = new CursorFollow();
        f.NoteChaseStarted(T0);
        var t1 = T0 + TimeSpan.FromSeconds(1);
        f.Evaluate(In(1300), t1).ChaseAbove.ShouldBeFalse();
        f.Evaluate(In(1300, climbChasing: true), t1).ChaseAbove.ShouldBeTrue();
    }

    [Fact]
    public void Chasing_keeps_level_chase_alive_through_cooldown()
    {
        var f = new CursorFollow();
        f.NoteChaseStarted(T0);
        var t1 = T0 + TimeSpan.FromSeconds(1);
        f.Evaluate(In(1300, cy: 500), t1).ChaseAllowed.ShouldBeFalse();
        var d = f.Evaluate(In(1300, cy: 500, chasing: true), t1);
        d.ChaseAllowed.ShouldBeTrue();
        d.ChaseDirection.ShouldBe(1);
    }

    [Fact]
    public void Chasing_relaxes_stop_short_band_and_clamps_distance()
    {
        var f = new CursorFollow();
        f.Evaluate(In(1044, cy: 500), T0).ChaseAllowed.ShouldBeFalse();
        var d = f.Evaluate(In(1044, cy: 500, chasing: true), T0);
        d.ChaseAllowed.ShouldBeTrue();
        d.ChaseDistanceArt.ShouldBe(4);
        var d2 = f.Evaluate(In(1010, cy: 500, chasing: true), T0);
        d2.ChaseAllowed.ShouldBeTrue();
        d2.ChaseDistanceArt.ShouldBe(0);
    }

    [Fact]
    public void Chasing_does_not_bypass_monitor_level_or_dead_zone()
    {
        var f = new CursorFollow();
        f.Evaluate(In(1300, cy: 500, curMon: 1, chasing: true), T0).ChaseAllowed.ShouldBeFalse();
        f.Evaluate(In(1300, cy: 700, chasing: true), T0).ChaseAllowed.ShouldBeFalse();
        f.Evaluate(In(1003, cy: 500, chasing: true), T0).ChaseAllowed.ShouldBeFalse();
    }

    [Fact]
    public void Chasing_above_cooldown_and_AllowAbove()
    {
        var f = new CursorFollow();
        f.NoteChaseStarted(T0);
        var t1 = T0 + TimeSpan.FromSeconds(1);
        f.Evaluate(In(1300), t1).ChaseAbove.ShouldBeFalse();
        f.Evaluate(In(1300, chasing: true), t1).ChaseAbove.ShouldBeTrue();
        f.Evaluate(In(1300, chasing: true, allowAbove: false), t1).ChaseAbove.ShouldBeFalse();
    }

    [Fact]
    public void Chasing_never_extends_past_napping()
    {
        new CursorFollow().Evaluate(In(1300, cy: 500, nap: true, chasing: true), T0)
            .ShouldBe(new CursorDecision(0, false, 0, 0, false));
    }

    [Fact]
    public void Moving_feet_loop_hysteresis_keeps_signal_alive()
    {
        var f = new CursorFollow();
        bool climb = false;
        for (double feet = 520; feet >= 150; feet -= 8)
        {
            var d = f.Evaluate(In(1300, feet: feet, climbChasing: climb), T0);
            d.ChaseAbove.ShouldBeTrue($"feet {feet}");
            climb = true;
        }

        var g = new CursorFollow();
        bool dropped = false;
        for (double feet = 520; feet >= 150; feet -= 8)
        {
            var d = g.Evaluate(In(1300, feet: feet), T0);
            if (feet - 150 > 100) d.ChaseAbove.ShouldBeTrue($"feet {feet}");
            else { d.ChaseAbove.ShouldBeFalse($"feet {feet}"); dropped = true; }
        }
        dropped.ShouldBeTrue();
    }
}
