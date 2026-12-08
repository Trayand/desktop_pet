using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ReachPlannerTests
{
    private const int W = 48;

    private static WorldGeometry Floor600() => TestLayouts.Wg(new PxRect(0, 0, 1920, 600));

    private static ReachTarget? Pick(SurfaceSegment[] segs, double cx = 100, double feet = 600, long? cur = null, double scale = 1)
    {
        var sim = PhysicsStepTests.Sim(Floor600(), scale);
        return ReachPlanner.Pick(segs, cx, feet, cur, W * scale, scale, sim);
    }

    [Fact]
    public void Jump_height_and_travel()
    {
        PhysicsStepTests.Sim(Floor600()).JumpHeightPx.ShouldBe(81, 1e-9);
        PhysicsStepTests.Sim(Floor600(), 2).JumpHeightPx.ShouldBe(162, 1e-9);
        var s = PhysicsStepTests.Sim(Floor600());
        s.JumpTravelPx(double.NaN).ShouldBeNull();
        s.JumpTravelPx(-1).ShouldBeNull();
        s.JumpTravelPx(82).ShouldBeNull();
        s.JumpTravelPx(0)!.Value.ShouldBe(150 * 0.6, 1e-9);
        s.JumpTravelPx(81)!.Value.ShouldBe(150 * 0.3, 1e-9);
    }

    [Fact]
    public void Empty_and_non_finite_return_null()
    {
        Pick([]).ShouldBeNull();
        var sim = PhysicsStepTests.Sim(Floor600());
        ReachPlanner.Pick(null, 100, 600, null, W, 1, sim).ShouldBeNull();
        var seg = new[] { new SurfaceSegment(5, 200, 600, 560) };
        Pick(seg, double.NaN).ShouldBeNull();
        Pick(seg, 100, double.PositiveInfinity).ShouldBeNull();
    }

    [Fact]
    public void Reachable_from_left_and_right()
    {
        var r = Pick([new SurfaceSegment(5, 200, 600, 560)]);
        r.ShouldNotBeNull();
        r!.Value.Direction.ShouldBe(1);
        r.Value.SurfaceId.ShouldBe(5);
        double.IsFinite(r.Value.ApproachPx).ShouldBeTrue();
        r.Value.ApproachPx.ShouldBeLessThanOrEqualTo(ReachPlanner.MaxApproachArt);

        var l = Pick([new SurfaceSegment(5, 500, 900, 560)], cx: 1000);
        l.ShouldNotBeNull();
        l!.Value.Direction.ShouldBe(-1);
    }

    [Theory]
    [InlineData(510)]   // rise 90, above 85 percent of 81
    [InlineData(593)]   // rise 7, under the minimum
    [InlineData(600)]   // level
    [InlineData(620)]   // below the feet
    public void Not_reachable_by_height(int y)
    {
        Pick([new SurfaceSegment(5, 200, 600, y)]).ShouldBeNull();
    }

    [Fact]
    public void Too_far_returns_null()
    {
        Pick([new SurfaceSegment(5, 700, 1100, 560)]).ShouldBeNull();
    }

    [Fact]
    public void Under_or_inside_returns_null()
    {
        Pick([new SurfaceSegment(5, 200, 600, 560)], cx: 400).ShouldBeNull();
    }

    [Fact]
    public void Current_surface_excluded()
    {
        Pick([new SurfaceSegment(5, 200, 600, 560)], cur: 5).ShouldBeNull();
    }

    [Fact]
    public void Narrow_segment_skipped()
    {
        Pick([new SurfaceSegment(5, 200, 250, 560)]).ShouldBeNull();
    }

    [Fact]
    public void Nearest_wins()
    {
        var r = Pick([new SurfaceSegment(1, 400, 800, 560), new SurfaceSegment(2, 200, 600, 560)]);
        r!.Value.SurfaceId.ShouldBe(2);
    }

    [Fact]
    public void Scale_two_uses_physical_px()
    {
        var sim = PhysicsStepTests.Sim(Floor600(), 2);
        var r = ReachPlanner.Pick([new SurfaceSegment(7, 300, 900, 500)], 100, 600, null, 96, 2, sim);
        r.ShouldNotBeNull();
        r!.Value.SurfaceId.ShouldBe(7);
    }

    [Theory]
    [InlineData(100, 1.0, 200, 600, 560)]
    [InlineData(1000, 1.0, 500, 900, 560)]
    [InlineData(100, 1.5, 300, 700, 550)]
    [InlineData(1000, 1.0, 500, 900, 535)]
    public void Closed_loop_lands_on_target(double cx, double scale, int x0, int x1, int y)
    {
        var world = Floor600().WithSurfaces([new SurfaceSegment(9, x0, x1, y)]);
        var sim = PhysicsStepTests.Sim(world, scale);
        sim.Place(cx, 600);
        sim.State.ShouldBe(MotionState.Grounded);
        var t = ReachPlanner.Pick(world.Surfaces, sim.Cx, sim.FeetY, sim.SupportSurfaceId, sim.BodyWidthPx, scale, sim);
        t.ShouldNotBeNull();

        sim.SetWalkIntent(t!.Value.Direction * 45);
        var start = sim.Cx;
        for (var i = 0; i < 2000 && Math.Abs(sim.Cx - start) < t.Value.ApproachPx; i++) sim.Step(0.016);
        sim.SetWalkIntent(0);
        sim.Jump(t.Value.Direction).ShouldBeTrue();
        var landed = false;
        for (var i = 0; i < 600 && !landed; i++) landed = (sim.Step(0.016).Events & SimEvents.Landed) != 0;
        landed.ShouldBeTrue();
        sim.State.ShouldBe(MotionState.Grounded);
        sim.SupportSurfaceId.ShouldBe(9L);
    }
}
