using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ReleaseResolverTests
{
    private const int W = 48, S = 64;
    private static WorldGeometry Single() => TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));

    [Fact]
    public void Covered_throw_falls_with_estimate_velocity()
    {
        var d = ReleaseResolver.Resolve(Single(), 500, 600, W, S, new ThrowResult(800, -200, true));
        d.Kind.ShouldBe(ReleaseKind.Fall);
        d.VxArt.ShouldBe(800);
        d.VyArt.ShouldBe(-200);
        d.Thrown.ShouldBeTrue();
    }

    [Fact]
    public void Covered_non_throw_drops_with_zero_velocity()
    {
        var d = ReleaseResolver.Resolve(Single(), 500, 600, W, S, new ThrowResult(100, 20, false));
        d.Kind.ShouldBe(ReleaseKind.Fall);
        d.VxArt.ShouldBe(0);
        d.VyArt.ShouldBe(0);
        d.Thrown.ShouldBeFalse();
    }

    [Fact]
    public void Offscreen_position_recovers_and_discards_velocity()
    {
        var d = ReleaseResolver.Resolve(Single(), 5000, 600, W, S, new ThrowResult(900, 0, true));
        d.Kind.ShouldBe(ReleaseKind.Recover);
        d.VxArt.ShouldBe(0);
        d.Thrown.ShouldBeFalse();
        Single().CoversBody(d.TargetCx, d.TargetFeetY, W, S).ShouldBeTrue();
    }

    [Fact]
    public void Monitor_gap_recovers()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1000, 1000), new PxRect(1500, 0, 2500, 1000));
        var d = ReleaseResolver.Resolve(w, 1250, 500, W, S, new ThrowResult(0, 0, false));
        d.Kind.ShouldBe(ReleaseKind.Recover);
        w.CoversBody(d.TargetCx, d.TargetFeetY, W, S).ShouldBeTrue();
    }

    [Fact]
    public void Empty_world_does_not_throw()
    {
        var w = TestLayouts.Wg();
        Should.NotThrow(() => ReleaseResolver.Resolve(w, 100, 100, W, S, new ThrowResult(500, 0, true)));
    }

    [Fact]
    public void Non_finite_estimate_is_a_drop()
    {
        var d = ReleaseResolver.Resolve(Single(), 500, 600, W, S, new ThrowResult(double.NaN, 0, true));
        d.Kind.ShouldBe(ReleaseKind.Fall);
        d.Thrown.ShouldBeFalse();
        d.VxArt.ShouldBe(0);
        d.VyArt.ShouldBe(0);
    }
}
