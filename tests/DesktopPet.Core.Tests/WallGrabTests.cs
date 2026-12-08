using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class WallGrabTests
{
    private static PetSimulation Sim(WorldGeometry w) => PhysicsStepTests.Sim(w);

    private static WorldGeometry Single() => TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));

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
    public void Fast_thrown_flight_at_mid_height_grabs_the_wall()
    {
        var s = Sim(Single());
        s.Place(1800, 500);
        s.Release(400, 0, true);
        var ev = Run(s, SimEvents.WallGrabbed | SimEvents.HitWall);
        ev.HasFlag(SimEvents.WallGrabbed).ShouldBeTrue();
        s.State.ShouldBe(MotionState.Climbing);
        s.Wall!.Value.Side.ShouldBe(WallSide.Right);
        s.Cx.ShouldBe(1920 - 24);
        s.Vx.ShouldBe(0);
        s.Vy.ShouldBe(0);
    }

    [Fact]
    public void Slow_throw_bounces_instead()
    {
        var s = Sim(Single());
        s.Place(1800, 500);
        s.Release(250, 0, true);
        var ev = Run(s, SimEvents.WallGrabbed | SimEvents.HitWall);
        ev.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        ev.HasFlag(SimEvents.WallGrabbed).ShouldBeFalse();
        s.Vx.ShouldBe(-150, 0.001);
        s.State.ShouldBe(MotionState.Airborne);
    }

    [Fact]
    public void Too_close_to_the_floor_bounces()
    {
        var s = Sim(Single());
        s.Place(1800, 1010);
        s.Release(400, 0, true);
        var ev = Run(s, SimEvents.WallGrabbed | SimEvents.HitWall);
        ev.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        ev.HasFlag(SimEvents.WallGrabbed).ShouldBeFalse();
    }

    [Fact]
    public void Non_thrown_flight_never_grabs()
    {
        var s = Sim(Single());
        s.Place(1800, 500);
        s.Release(600, 0, false);
        var ev = Run(s, SimEvents.WallGrabbed | SimEvents.HitWall);
        ev.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        ev.HasFlag(SimEvents.WallGrabbed).ShouldBeFalse();
    }

    [Fact]
    public void Seam_wall_with_a_higher_neighbour_floor_is_not_grabbed()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032), new PxRect(1920, 0, 3840, 700));
        var s = Sim(w);
        s.Place(1800, 950);
        s.Release(600, 0, true);
        var ev = Run(s, SimEvents.WallGrabbed | SimEvents.HitWall);
        ev.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        ev.HasFlag(SimEvents.WallGrabbed).ShouldBeFalse();
    }

    private static PetSimulation Climber(WorldGeometry w, double feet)
    {
        var s = Sim(w);
        s.Place(1896, feet);
        var wall = w.FindClimbableWall(1896, feet, 48, 64, 4);
        wall.ShouldNotBeNull();
        s.BeginClimb(wall.Value);
        return s;
    }

    [Fact]
    public void Climbing_moves_at_sixty_px_per_second()
    {
        var s = Climber(Single(), 800);
        s.SetClimbVelocity(-60);
        var ev = SimEvents.None;
        for (var i = 0; i < 180; i++) ev |= s.Step(1.0 / 60).Events;
        ev.ShouldBe(SimEvents.None);
        (800 - s.FeetY).ShouldBe(180, 1);
        s.Cx.ShouldBe(1896);
    }

    [Fact]
    public void Short_wall_hits_the_seventy_percent_cap_then_descends_to_the_floor()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 240));
        var s = Climber(w, 200);
        s.SetClimbVelocity(-60);
        var ev = SimEvents.None;
        for (var i = 0; i < 600 && !ev.HasFlag(SimEvents.ClimbCapReached); i++) ev |= s.Step(0.016).Events;
        ev.HasFlag(SimEvents.ClimbCapReached).ShouldBeTrue();
        s.FeetY.ShouldBe(72, 0.001);
        s.Vy.ShouldBe(0);

        s.SetClimbVelocity(60);
        ev = SimEvents.None;
        for (var i = 0; i < 600 && !ev.HasFlag(SimEvents.ClimbFloorReached); i++) ev |= s.Step(0.016).Events;
        ev.HasFlag(SimEvents.ClimbFloorReached).ShouldBeTrue();
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(240);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void End_climb_pushes_outward_then_falls_and_lands(bool rightWall)
    {
        var w = Single();
        var s = Sim(w);
        var x = rightWall ? 1896.0 : 24.0;
        s.Place(x, 600);
        s.BeginClimb(w.FindClimbableWall(x, 600, 48, 64, 4)!.Value);
        s.EndClimb(60);
        s.State.ShouldBe(MotionState.Airborne);
        s.Vx.ShouldBe(rightWall ? -60 : 60);
        s.Vy.ShouldBe(0);
        Run(s, SimEvents.Landed).HasFlag(SimEvents.Landed).ShouldBeTrue();
        s.FeetY.ShouldBe(1032);
    }
}
