using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ClimbEligibilityTests
{
    private const int W = TestLayouts.BodyW;
    private const int S = TestLayouts.Size;

    [Fact]
    public void FindClimbableWall_left_right_and_none()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        var l = g.FindClimbableWall(100, 1032, W, S, 400);
        l.ShouldNotBeNull();
        l!.Value.Side.ShouldBe(WallSide.Left);
        l.Value.X.ShouldBe(0);
        l.Value.FloorY.ShouldBe(1032);
        l.Value.TopY.ShouldBe(0);

        var r = g.FindClimbableWall(1800, 1032, W, S, 400);
        r!.Value.Side.ShouldBe(WallSide.Right);
        r.Value.X.ShouldBe(1920);

        g.FindClimbableWall(960, 1032, W, S, 400).ShouldBeNull();
    }

    [Fact]
    public void FindClimbableWall_taskbar_left_wall()
    {
        var g = TestLayouts.Wg(new PxRect(48, 0, 1920, 1080));
        var w = g.FindClimbableWall(150, 1080, W, S, 400);
        w!.Value.X.ShouldBe(48);
    }

    [Fact]
    public void FindClimbableWall_adjoining_seam_not_climbable()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(1920, 0, 3840, 1080));
        g.FindClimbableWall(2000, 1080, W, S, 400).ShouldBeNull();
        g.FindClimbableWall(1800, 1080, W, S, 400).ShouldBeNull();
    }

    [Fact]
    public void FindClimbableWall_seam_with_higher_neighbour_floor_not_climbable()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(1920, 0, 3840, 1000));
        g.FindClimbableWall(1850, 1080, W, S, 400).ShouldBeNull();
    }

    [Fact]
    public void FindClimbableWall_gap_edge_is_climbable()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(2000, 0, 3920, 1080));
        var w = g.FindClimbableWall(1850, 1080, W, S, 400);
        w!.Value.Side.ShouldBe(WallSide.Right);
        w.Value.X.ShouldBe(1920);
    }

    [Fact]
    public void FindClimbableWall_too_low_returns_null()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 100));
        g.FindClimbableWall(100, 100, W, S, 400).ShouldBeNull();
    }

    [Fact]
    public void FreeRun_distances()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
        g.FreeRun(1700, 1032, W, S, 1, 600).ShouldBe(196);
        g.FreeRun(1700, 1032, W, S, 1, 100).ShouldBe(100);
        g.FreeRun(220, 1032, W, S, -1, 600).ShouldBe(196);
        g.FreeRun(220, 1032, W, S, 0, 600).ShouldBe(0);
    }

    [Fact]
    public void FreeRun_continues_across_seam()
    {
        var g = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080), new PxRect(1920, 0, 3840, 1080));
        g.FreeRun(1800, 1080, W, S, 1, 300).ShouldBe(300);
    }
}
