using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class SurfaceLandingTests
{
    internal static WorldGeometry WithSeg(int x0 = 600, int x1 = 900, int y = 600, long id = 9) =>
        TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)).WithSurfaces(new[] { new SurfaceSegment(id, x0, x1, y) });

    [Fact]
    public void Default_world_has_no_surfaces()
    {
        TestLayouts.Wg(new PxRect(0, 0, 100, 100)).Surfaces.Count.ShouldBe(0);
        TestLayouts.Wg(new PxRect(0, 0, 100, 100)).SurfaceFloorBelow(5, 0, 2).ShouldBeNull();
    }

    [Fact]
    public void WithSurfaces_returns_new_world_original_unchanged()
    {
        var a = TestLayouts.Wg(new PxRect(0, 0, 100, 100));
        var b = a.WithSurfaces(new[] { new SurfaceSegment(1, 0, 10, 50) });
        a.Surfaces.Count.ShouldBe(0);
        b.Surfaces.Count.ShouldBe(1);
        b.WorkAreas.Count.ShouldBe(1);
    }

    [Fact]
    public void SurfaceFloorBelow_basic_rules()
    {
        var w = WorldGeometry.FromWorkAreas(new[] { new PxRect(0, 0, 1000, 1000) })
            .WithSurfaces(new[] { new SurfaceSegment(7, 100, 300, 500) });
        var hit = w.SurfaceFloorBelow(200, 400, 2);
        hit.ShouldNotBeNull();
        hit!.Value.Y.ShouldBe(500);
        hit.Value.Id.ShouldBe(7);
        w.SurfaceFloorBelow(200, 600, 2).ShouldBeNull();
        w.SurfaceFloorBelow(300, 400, 2).ShouldBeNull();
        w.SurfaceFloorBelow(99.9, 400, 2).ShouldBeNull();
    }

    [Fact]
    public void SurfaceFloorBelow_returns_nearest_of_overlapping()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1000, 1000)).WithSurfaces(new[]
        {
            new SurfaceSegment(1, 0, 300, 700), new SurfaceSegment(2, 0, 300, 500),
        });
        w.SurfaceFloorBelow(10, 400, 2)!.Value.Id.ShouldBe(2);
    }

    [Fact]
    public void SurfaceFloorBelow_tolerance_above_feet()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1000, 1000)).WithSurfaces(new[] { new SurfaceSegment(3, 0, 300, 499) });
        w.SurfaceFloorBelow(10, 500, 2)!.Value.Id.ShouldBe(3);
        w.SurfaceFloorBelow(10, 502, 2).ShouldBeNull();
    }

    private static SimEvents StepUntil(PetSimulation s, SimEvents ev)
    {
        var seen = SimEvents.None;
        for (var i = 0; i < 600; i++)
        {
            seen |= s.Step(0.016).Events;
            if ((seen & ev) != 0) break;
        }
        return seen;
    }

    [Fact]
    public void Falling_pet_lands_on_segment()
    {
        var s = PhysicsStepTests.Sim(WithSeg());
        s.Place(750, 400);
        s.State.ShouldBe(MotionState.Airborne);
        var seen = StepUntil(s, SimEvents.Landed);
        (seen & SimEvents.Landed).ShouldNotBe(SimEvents.None);
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(600);
        s.SupportSurfaceId.ShouldBe(9L);
    }

    [Fact]
    public void Pet_outside_segment_falls_to_work_floor()
    {
        var s = PhysicsStepTests.Sim(WithSeg());
        s.Place(1000, 400);
        StepUntil(s, SimEvents.Landed);
        s.FeetY.ShouldBe(1032);
        s.SupportSurfaceId.ShouldBeNull();
    }

    [Fact]
    public void Walking_off_segment_end_falls_without_wall()
    {
        var s = PhysicsStepTests.Sim(WithSeg());
        s.Place(850, 600);
        s.State.ShouldBe(MotionState.Grounded);
        s.SetWalkIntent(100);
        var seen = StepUntil(s, SimEvents.FellOff);
        (seen & SimEvents.FellOff).ShouldNotBe(SimEvents.None);
        (seen & SimEvents.HitWall).ShouldBe(SimEvents.None);
        s.State.ShouldBe(MotionState.Airborne);
        s.SetWalkIntent(0);
        var seen2 = StepUntil(s, SimEvents.Landed);
        (seen2 & SimEvents.HitWall).ShouldBe(SimEvents.None);
        s.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void Support_is_centre_only()
    {
        var s = PhysicsStepTests.Sim(WithSeg());
        s.Place(905, 600);
        s.State.ShouldBe(MotionState.Airborne);
        s.SupportSurfaceId.ShouldBeNull();
    }

    [Fact]
    public void Work_area_floor_wins_over_coincident_segment()
    {
        var s = PhysicsStepTests.Sim(WithSeg(y: 1032));
        s.Place(750, 1032);
        s.State.ShouldBe(MotionState.Grounded);
        s.SupportSurfaceId.ShouldBeNull();
    }

    [Fact]
    public void SupportSurfaceId_null_unless_grounded()
    {
        var s = PhysicsStepTests.Sim(WithSeg());
        s.Place(750, 600);
        s.SupportSurfaceId.ShouldBe(9L);
        s.Jump(1);
        s.SupportSurfaceId.ShouldBeNull();
    }
}
