using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class RecoveryTests
{
    private const int W = TestLayouts.BodyW;
    private const int S = TestLayouts.Size;

    [Fact]
    public void Inside_returns_input()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        g.NearestValidPlacement(500, 900, W, S).ShouldBe((500.0, 900.0));
    }

    [Fact]
    public void Off_right_lands_inside_rightmost_area()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        var (cx, fy) = g.NearestValidPlacement(5000, 900, W, S);
        g.CoversBody(cx, fy, W, S).ShouldBeTrue();
        cx.ShouldBe(1920 - W / 2.0);
    }

    [Fact]
    public void Below_taskbar_snaps_to_floor()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        var (_, fy) = g.NearestValidPlacement(500, 1070, W, S);
        fy.ShouldBe(1032);
    }

    [Fact]
    public void Gap_placement_is_covered()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(2000, 0, 3920, 1080));
        var (cx, fy) = g.NearestValidPlacement(1960, 1000, W, S);
        g.CoversBody(cx, fy, W, S).ShouldBeTrue();
    }

    [Fact]
    public void Empty_areas_return_input()
    {
        var g = TestLayouts.Wg();
        g.NearestValidPlacement(10, 20, W, S).ShouldBe((10.0, 20.0));
        g.FloorBelow(10, 20, 2).ShouldBeNull();
        g.FreeRun(10, 20, W, S, 1, 100).ShouldBe(0);
        g.FindClimbableWall(10, 20, W, S, 400).ShouldBeNull();
    }

    [Fact]
    public void RestoreFeetCentre_null_saved_equals_first_launch()
    {
        var m = new[] { TestLayouts.Mon(0, TestLayouts.Full, new PxRect(0, 0, 1920, 1032), 96, true) };
        var tl = MonitorLayoutMath.FirstLaunchPosition(m);
        var (cx, fy, mon) = MonitorLayoutMath.RestoreFeetCentre(m, null);
        cx.ShouldBe(tl.X + S / 2.0);
        fy.ShouldBe(tl.Y + S);
        mon.ShouldNotBeNull();
    }

    [Fact]
    public void RestoreFeetCentre_saved_on_monitor()
    {
        var m = new[] { TestLayouts.Mon(0, TestLayouts.Full, new PxRect(0, 0, 1920, 1032), 96, true) };
        var (cx, fy, mon) = MonitorLayoutMath.RestoreFeetCentre(m, new PxPoint(300, 400));
        cx.ShouldBe(300 + S / 2.0);
        fy.ShouldBe(400 + S);
        mon!.Index.ShouldBe(0);
    }

    [Fact]
    public void RestoreFeetCentre_off_screen_falls_back_and_empty_is_zero()
    {
        var m = new[] { TestLayouts.Mon(0, TestLayouts.Full, new PxRect(0, 0, 1920, 1032), 96, true) };
        var tl = MonitorLayoutMath.FirstLaunchPosition(m);
        var (cx, fy, _) = MonitorLayoutMath.RestoreFeetCentre(m, new PxPoint(9000, 9000));
        cx.ShouldBe(tl.X + S / 2.0);
        fy.ShouldBe(tl.Y + S);

        var (c0, f0, m0) = MonitorLayoutMath.RestoreFeetCentre(Array.Empty<MonitorInfo>(), null);
        (c0, f0).ShouldBe((0.0, 0.0));
        m0.ShouldBeNull();
    }
}
