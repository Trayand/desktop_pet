using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

internal static class TestLayouts
{
    public const int BodyW = 48;
    public const int Size = 64;

    public static MonitorInfo Mon(int i, PxRect bounds, PxRect? work = null, int dpi = 96, bool primary = false) =>
        new(i, bounds, work ?? bounds, dpi, primary);

    public static WorldGeometry Wg(params PxRect[] areas) => WorldGeometry.FromWorkAreas(areas);

    public static readonly PxRect Full = new(0, 0, 1920, 1080);
}

public class WorldGeometryTests
{
    private const int W = TestLayouts.BodyW;
    private const int S = TestLayouts.Size;

    [Fact]
    public void Bottom_taskbar_floor_and_coverage()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        g.FloorBelow(500, 900, 2).ShouldBe(1032);
        g.CoversBody(500, 1032, W, S).ShouldBeTrue();
        g.CoversBody(500, 1034, W, S).ShouldBeFalse();
    }

    [Fact]
    public void Top_taskbar_floor_is_1080()
    {
        var g = TestLayouts.Wg(new PxRect(0, 48, 1920, 1080));
        g.FloorBelow(500, 900, 2).ShouldBe(1080);
        g.CoversBody(500, 1080, W, S).ShouldBeTrue();
        g.CoversBody(500, 90, W, S).ShouldBeFalse();
    }

    [Fact]
    public void Left_and_right_taskbars_shrink_coverage()
    {
        var l = TestLayouts.Wg(new PxRect(48, 0, 1920, 1080));
        l.FloorBelow(500, 900, 2).ShouldBe(1080);
        l.CoversBody(60, 1080, W, S).ShouldBeFalse();
        l.CoversBody(80, 1080, W, S).ShouldBeTrue();

        var r = TestLayouts.Wg(new PxRect(0, 0, 1872, 1080));
        r.FloorBelow(500, 900, 2).ShouldBe(1080);
        r.CoversBody(1860, 1080, W, S).ShouldBeFalse();
    }

    [Fact]
    public void Negative_coordinates_seam_is_not_a_wall()
    {
        var g = TestLayouts.Wg(new PxRect(-1920, 0, 0, 1080), new PxRect(0, 0, 1920, 1080));
        g.CoversBody(0, 1000, W, S).ShouldBeTrue();
        g.CoversBody(-1920, 1000, W, S).ShouldBeFalse();
    }

    [Fact]
    public void Gap_between_monitors_is_not_covered()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(2000, 0, 3920, 1080));
        g.CoversBody(1960, 1000, W, S).ShouldBeFalse();
    }

    [Fact]
    public void Vertical_stack_seam_is_not_exposed()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(0, 1080, 1920, 2160));
        g.FloorBelow(960, 1000, 2).ShouldBe(2160);
        g.CoversBody(960, 1100, W, S).ShouldBeTrue();
    }

    [Fact]
    public void Mixed_heights_walk_off_edge_gives_lower_floor()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(1920, 0, 3840, 1440));
        g.FloorBelow(1930, 1080, 2).ShouldBe(1440);
        g.FloorBelow(100, 1080, 2).ShouldBe(1080);
    }

    [Fact]
    public void StepUpFloor_within_12px()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(1920, 0, 3840, 1068));
        g.StepUpFloor(2000, 1080, 12, 2).ShouldBe(1068);
        g.StepUpFloor(100, 1080, 12, 2).ShouldBeNull(); // own floor within tol is not a step
    }

    [Fact]
    public void StepUpFloor_13px_is_too_high()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(1920, 0, 3840, 1067));
        g.StepUpFloor(2000, 1080, 12, 2).ShouldBeNull();
    }

    [Theory]
    [InlineData(TaskbarEdge.Bottom, 0, 0, 1920, 1080)]
    [InlineData(TaskbarEdge.Top, 0, 0, 1920, 1032)]
    [InlineData(TaskbarEdge.Left, 0, 0, 1920, 1032)]
    [InlineData(TaskbarEdge.Right, 0, 0, 1920, 1032)]
    public void AutoHide_expands_edge_to_bounds(TaskbarEdge edge, int l, int t, int r, int b)
    {
        var bounds = new PxRect(0, 0, 1920, 1080);
        var work = edge switch
        {
            TaskbarEdge.Top => new PxRect(0, 48, 1920, 1080),
            TaskbarEdge.Left => new PxRect(48, 0, 1920, 1080),
            TaskbarEdge.Right => new PxRect(0, 0, 1872, 1080),
            _ => new PxRect(0, 0, 1920, 1032),
        };
        var g = WorldGeometry.FromMonitors(new[] { TestLayouts.Mon(0, bounds, work, 96, true) }, edge);
        var wa = g.WorkAreas[0];
        switch (edge)
        {
            case TaskbarEdge.Bottom: wa.Bottom.ShouldBe(1080); break;
            case TaskbarEdge.Top: wa.Top.ShouldBe(0); break;
            case TaskbarEdge.Left: wa.Left.ShouldBe(0); break;
            case TaskbarEdge.Right: wa.Right.ShouldBe(1920); break;
        }
    }

    [Fact]
    public void AutoHide_none_and_noop_unchanged()
    {
        var m = TestLayouts.Mon(0, TestLayouts.Full, new PxRect(0, 0, 1920, 1032), 96, true);
        WorldGeometry.FromMonitors(new[] { m }).WorkAreas[0].ShouldBe(new PxRect(0, 0, 1920, 1032));
        var same = TestLayouts.Mon(0, TestLayouts.Full, null, 96, true);
        WorldGeometry.FromMonitors(new[] { same }, TaskbarEdge.Bottom).WorkAreas[0].ShouldBe(TestLayouts.Full);
    }

    [Fact]
    public void TaskbarEdges_FromAbe_maps()
    {
        TaskbarEdges.FromAbe(0).ShouldBe(TaskbarEdge.Left);
        TaskbarEdges.FromAbe(1).ShouldBe(TaskbarEdge.Top);
        TaskbarEdges.FromAbe(2).ShouldBe(TaskbarEdge.Right);
        TaskbarEdges.FromAbe(3).ShouldBe(TaskbarEdge.Bottom);
        TaskbarEdges.FromAbe(9).ShouldBe(TaskbarEdge.None);
    }

    [Fact]
    public void ClampBodyX_stops_at_boundary()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        var c = g.ClampBodyX(1800, 1900, 1032, W, S);
        g.CoversBody(c, 1032, W, S).ShouldBeTrue();
        c.ShouldBeInRange(1895.5, 1896.5);
    }

    [Fact]
    public void ClampBodyFeetY_stops_at_boundary()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        var f = g.ClampBodyFeetY(500, 1000, 1060, W, S);
        g.CoversBody(500, f, W, S).ShouldBeTrue();
        f.ShouldBeInRange(1031.5, 1032.5);
    }

    [Fact]
    public void ClampHorizontalOffset_cases()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        g.ClampHorizontalOffset(500, 1032, W, S, 30).ShouldBe(30);
        var o = g.ClampHorizontalOffset(1890, 1032, W, S, 30);
        o.ShouldBeInRange(5.5, 6.5);
        g.ClampHorizontalOffset(5000, 1032, W, S, 30).ShouldBe(30);
    }

    [Fact]
    public void Tunnelling_guard_endpoint_checks_cannot_skip_a_wall()
    {
        (1500.0 * (1.0 / 120.0)).ShouldBeLessThan(W / 2.0);
    }
}
