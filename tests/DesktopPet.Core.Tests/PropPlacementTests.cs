using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PropPlacementTests
{
    private const int W = TestLayouts.BodyW;
    private const int S = TestLayouts.Size;
    private static WorldGeometry Flat() => TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));

    [Fact]
    public void Snap_flat_floor()
    {
        var p = PropPlacement.Snap(Flat(), 500, 1000, W, S);
        p.FeetY.ShouldBe(1032);
        p.SurfaceId.ShouldBeNull();
    }

    [Fact]
    public void Snap_window_top_within_tolerance()
    {
        var g = Flat().WithSurfaces([new SurfaceSegment(7, 400, 800, 600)]);
        var p = PropPlacement.Snap(g, 500, 597, W, S);
        p.FeetY.ShouldBe(600);
        p.SurfaceId.ShouldBe(7);
    }

    [Fact]
    public void Snap_in_taskbar_band_stays_on_work_area_floor()
    {
        var g = Flat();
        var p = PropPlacement.Snap(g, 500, 1060, W, S);
        p.FeetY.ShouldBeLessThanOrEqualTo(1032);
        p.SurfaceId.ShouldBeNull();
        g.CoversBody(p.Cx, p.FeetY, W, S).ShouldBeTrue();
    }

    [Fact]
    public void Snap_far_outside_returns_valid_placement()
    {
        var g = Flat();
        var p = PropPlacement.Snap(g, 99999, 99999, W, S);
        g.CoversBody(p.Cx, p.FeetY, W, S).ShouldBeTrue();
    }

    [Fact]
    public void FirstRun_house_left_bowl_right_same_floor()
    {
        var g = Flat();
        var h = PropPlacement.FirstRun(PropKind.House, g, 1000, 1032, 1.0, W, S);
        var b = PropPlacement.FirstRun(PropKind.Bowl, g, 1000, 1032, 1.0, W, S);
        h.Cx.ShouldBe(860);
        b.Cx.ShouldBe(1110);
        h.FeetY.ShouldBe(1032);
        b.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void IsOrphaned_cases()
    {
        var g = Flat().WithSurfaces([new SurfaceSegment(7, 400, 800, 600)]);
        PropPlacement.IsOrphaned(g, new PropSupport(500, 1032, null)).ShouldBeFalse();
        PropPlacement.IsOrphaned(g, new PropSupport(500, 600, 7)).ShouldBeFalse();
        PropPlacement.IsOrphaned(g, new PropSupport(500, 600, 99)).ShouldBeTrue();
        PropPlacement.IsOrphaned(g, new PropSupport(900, 600, 7)).ShouldBeTrue();
    }

    [Fact]
    public void GlideTarget_orphan_goes_to_work_area_floor()
    {
        var t = PropPlacement.GlideTarget(Flat(), new PropSupport(500, 600, 7), W, S);
        t.SurfaceId.ShouldBeNull();
        t.Cx.ShouldBe(500);
        t.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void GlideTarget_orphan_uncovered_x_uses_nearest_valid()
    {
        var g = Flat();
        var t = PropPlacement.GlideTarget(g, new PropSupport(5000, 600, 7), W, S);
        t.SurfaceId.ShouldBeNull();
        g.CoversBody(t.Cx, t.FeetY, W, S).ShouldBeTrue();
    }

    [Fact]
    public void GlideTarget_supported_prop_unchanged()
    {
        var s = new PropSupport(500, 1032, null);
        PropPlacement.GlideTarget(Flat(), s, W, S).ShouldBe(s);
    }
}
