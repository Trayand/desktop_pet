using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class RideTests
{
    [Fact]
    public void Translate_moves_grounded_pet()
    {
        var s = PhysicsStepTests.Sim(SurfaceLandingTests.WithSeg());
        s.Place(750, 600);
        s.Translate(40, 30).ShouldBeTrue();
        s.Cx.ShouldBe(790);
        s.FeetY.ShouldBe(630);
    }

    [Fact]
    public void Translate_refused_when_uncovered_or_not_grounded()
    {
        var s = PhysicsStepTests.Sim(SurfaceLandingTests.WithSeg());
        s.Place(750, 600);
        s.Translate(0, -2000).ShouldBeFalse();
        s.Cx.ShouldBe(750);
        s.FeetY.ShouldBe(600);
        var air = PhysicsStepTests.Sim(SurfaceLandingTests.WithSeg());
        air.Place(750, 300);
        air.Translate(1, 1).ShouldBeFalse();
    }

    [Fact]
    public void Ride_keeps_pet_grounded_on_same_surface()
    {
        var s = PhysicsStepTests.Sim(SurfaceLandingTests.WithSeg());
        s.Place(750, 600);
        s.Translate(100, 50).ShouldBeTrue();
        s.SetWorld(SurfaceLandingTests.WithSeg(700, 1000, 650));
        var ev = s.Step(0.016).Events;
        (ev & SimEvents.FellOff).ShouldBe(SimEvents.None);
        s.State.ShouldBe(MotionState.Grounded);
        s.SupportSurfaceId.ShouldBe(9L);
        s.FeetY.ShouldBe(650);
    }

    [Fact]
    public void Lost_support_falls()
    {
        var s = PhysicsStepTests.Sim(SurfaceLandingTests.WithSeg());
        s.Place(750, 600);
        s.SetWorld(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        (s.Step(0.016).Events & SimEvents.FellOff).ShouldNotBe(SimEvents.None);
        s.State.ShouldBe(MotionState.Airborne);
        for (var i = 0; i < 600 && s.State != MotionState.Grounded; i++) s.Step(0.016);
        s.FeetY.ShouldBe(1032);
    }
}
