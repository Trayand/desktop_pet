using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class BehaviorSelectorChaseRouteTests
{
    private static SelectionContext Ctx(ApproachHint chase) =>
        new(300, 300, 0, 0, true, null, Chase: chase);

    [Fact]
    public void Via_reach_hint_gives_chase_plans_with_via_reach_only()
    {
        var sel = new BehaviorSelector(new Random(11));
        var n = 0;
        for (var i = 0; i < 3000; i++)
        {
            var p = sel.Next(Ctx(new ApproachHint(true, -1, 120, ViaReach: true)));
            if (p.Kind != Behavior.Chase) continue;
            n++;
            p.ViaReach.ShouldBeTrue();
            p.ViaWall.ShouldBeFalse();
            p.Direction.ShouldBe(-1);
            p.DistanceArt.ShouldBe(120);
        }
        n.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Via_wall_hint_gives_chase_plans_with_via_wall_only()
    {
        var sel = new BehaviorSelector(new Random(12));
        var n = 0;
        for (var i = 0; i < 3000; i++)
        {
            var p = sel.Next(Ctx(new ApproachHint(true, 1, 80, ViaWall: true)));
            if (p.Kind != Behavior.Chase) continue;
            n++;
            p.ViaWall.ShouldBeTrue();
            p.ViaReach.ShouldBeFalse();
            p.Direction.ShouldBe(1);
            p.DistanceArt.ShouldBe(80);
        }
        n.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Legacy_chase_hint_keeps_both_flags_false()
    {
        var sel = new BehaviorSelector(new Random(13));
        var n = 0;
        for (var i = 0; i < 3000; i++)
        {
            var p = sel.Next(Ctx(new ApproachHint(true, 1, 55)));
            if (p.Kind != Behavior.Chase) continue;
            n++;
            p.ViaReach.ShouldBeFalse();
            p.ViaWall.ShouldBeFalse();
            p.DistanceArt.ShouldBe(55);
        }
        n.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Chase_frequency_is_unchanged_and_absent_without_hint()
    {
        var sel = new BehaviorSelector(new Random(7));
        var n = 0;
        const int draws = 6000;
        for (var i = 0; i < draws; i++)
            if (sel.Next(Ctx(new ApproachHint(true, 1, 80, ViaWall: true))).Kind == Behavior.Chase) n++;
        const double expected = BehaviorSelector.WeightChase / (100 + BehaviorSelector.WeightChase);
        ((double)n / draws).ShouldBe(expected, 0.02);

        var none = new BehaviorSelector(new Random(8));
        for (var i = 0; i < 3000; i++) none.Next(Ctx(default)).Kind.ShouldNotBe(Behavior.Chase);

        Enum.GetValues<Behavior>().Length.ShouldBe(13);
    }

    [Fact]
    public void Cursor_target_old_form_still_compiles_with_defaults()
    {
        var t = new CursorTarget(5, true);
        t.Y.ShouldBeNull();
        t.Above.ShouldBeFalse();
        t.ShouldBe(new CursorTarget(5, true, null, false));
    }
}
