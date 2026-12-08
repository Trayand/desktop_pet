using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class StepTests
{
    private const double H = 1.0 / 120.0;

    private static PetSimulation Sim(WorldGeometry w) => PhysicsStepTests.Sim(w);

    private static SimEvents Run(PetSimulation s, SimEvents until, int maxSteps = 3000)
    {
        var all = SimEvents.None;
        for (var i = 0; i < maxSteps; i++)
        {
            all |= s.Step(0.016).Events;
            if ((all & until) != 0) break;
        }
        return all;
    }

    [Fact]
    public void Walking_into_right_screen_edge_stops_flush_on_the_body()
    {
        var s = Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        s.Place(1800, 1032);
        s.SetWalkIntent(45);
        var ev = Run(s, SimEvents.HitWall);
        ev.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        s.Vx.ShouldBe(0);
        Math.Abs(s.Cx + 24 - 1920).ShouldBeLessThanOrEqualTo(0.5);
        // The 64 px window may overhang the work area; the body may not.
        (s.TopLeft.X + 64).ShouldBeGreaterThan(1920);
    }

    [Fact]
    public void Walking_into_left_screen_edge_stops_flush_on_the_body()
    {
        var s = Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        s.Place(100, 1032);
        s.SetWalkIntent(-45);
        var r = SimEvents.None;
        WallSide? side = null;
        for (var i = 0; i < 3000 && !r.HasFlag(SimEvents.HitWall); i++)
        {
            var st = s.Step(0.016);
            r |= st.Events;
            if (st.Events.HasFlag(SimEvents.HitWall)) side = st.Wall;
        }
        r.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        side.ShouldBe(WallSide.Left);
        Math.Abs(s.Cx - 24).ShouldBeLessThanOrEqualTo(0.5);
    }

    private static WorldGeometry Seam(int bFloor) => TestLayouts.Wg(
        new PxRect(0, 0, 1920, 1080),
        new PxRect(1920, 0, 3840, bFloor));

    [Theory]
    [InlineData(1079, true)]
    [InlineData(1068, true)]
    [InlineData(1067, false)]
    public void Step_up_boundaries(int bFloor, bool stepsUp)
    {
        var s = Sim(Seam(bFloor));
        s.Place(1850, 1080);
        s.SetWalkIntent(150);
        var ev = Run(s, SimEvents.SteppedUp | SimEvents.HitWall);
        if (stepsUp)
        {
            ev.HasFlag(SimEvents.SteppedUp).ShouldBeTrue();
            s.FeetY.ShouldBe(bFloor);
            ev = Run(s, SimEvents.HitWall | SimEvents.FellOff, 200);
            ev.HasFlag(SimEvents.FellOff).ShouldBeFalse();
            s.State.ShouldBe(MotionState.Grounded);
        }
        else
        {
            ev.HasFlag(SimEvents.HitWall).ShouldBeTrue();
            ev.HasFlag(SimEvents.SteppedUp).ShouldBeFalse();
            s.FeetY.ShouldBe(1080);
        }
    }

    [Fact]
    public void Equal_floors_cross_without_events()
    {
        var s = Sim(Seam(1080));
        s.Place(1850, 1080);
        s.SetWalkIntent(150);
        var all = SimEvents.None;
        for (var i = 0; i < 100; i++) all |= s.Step(0.016).Events;
        s.Cx.ShouldBeGreaterThan(2000);
        all.ShouldBe(SimEvents.None);
        s.FeetY.ShouldBe(1080);
    }

    [Fact]
    public void Lower_neighbour_floor_is_walked_off_and_fallen()
    {
        var s = Sim(Seam(1180));
        s.Place(1850, 1080);
        s.SetWalkIntent(150);
        var ev = Run(s, SimEvents.FellOff);
        ev.HasFlag(SimEvents.FellOff).ShouldBeTrue();
        s.State.ShouldBe(MotionState.Airborne);
        ev |= Run(s, SimEvents.Landed);
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(1180);
    }

    [Fact]
    public void Vertical_stack_seam_is_not_a_floor()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(0, 1080, 1920, 2160));
        var s = Sim(w);
        s.Place(960, 1080);
        s.State.ShouldBe(MotionState.Airborne);
        Run(s, SimEvents.Landed);
        s.FeetY.ShouldBe(2160);
    }

    [Fact]
    public void Jump_into_a_low_ceiling_clamps_and_zeroes_vy()
    {
        var s = Sim(TestLayouts.Wg(new PxRect(0, 928, 1920, 1032)));
        s.Place(960, 1032);
        s.Jump(0).ShouldBeTrue();
        var all = SimEvents.None;
        var vyAfterHit = double.NaN;
        for (var i = 0; i < 600 && !all.HasFlag(SimEvents.Landed); i++)
        {
            var r = s.Step(H);
            all |= r.Events;
            if (r.Events.HasFlag(SimEvents.HitCeiling)) vyAfterHit = s.Vy;
            s.World.CoversBody(s.Cx, s.FeetY, 48, 64).ShouldBeTrue();
        }
        all.HasFlag(SimEvents.HitCeiling).ShouldBeTrue();
        vyAfterHit.ShouldBe(0);
        all.HasFlag(SimEvents.Landed).ShouldBeTrue();
    }

    [Fact]
    public void Throw_across_a_seam_continues_but_the_outer_edge_reflects()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032), new PxRect(1920, 0, 3840, 1032));
        var s = Sim(w);
        s.Place(1800, 500);
        s.Release(250, 0, true);
        var all = SimEvents.None;
        for (var i = 0; i < 120; i++) all |= s.Step(0.016).Events;
        s.Cx.ShouldBeGreaterThan(1950);
        all.HasFlag(SimEvents.HitWall).ShouldBeFalse();

        var edge = Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        edge.Place(1800, 500);
        edge.Release(250, 0, true);
        var hit = Run(edge, SimEvents.HitWall);
        hit.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        edge.Vx.ShouldBe(-150, 0.001);
    }

    [Theory]
    [InlineData(0.016)]
    [InlineData(0.05)]
    public void Maximum_speed_throw_never_leaves_the_union(double dt)
    {
        var s = Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        s.Place(1800, 500);
        s.Release(1500, 0, true);
        for (var i = 0; i < 400; i++)
        {
            s.Step(dt);
            s.World.CoversBody(s.Cx, s.FeetY, 48, 64).ShouldBeTrue();
        }
    }

    [Fact]
    public void Terminal_drop_lands_exactly_on_the_floor()
    {
        var s = Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        s.Place(960, 64);
        s.Release(0, 1500, false);
        Run(s, SimEvents.Landed);
        s.FeetY.ShouldBe(1032);
    }
}
