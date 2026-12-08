using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ThrowEstimatorTests
{
    private static ThrowEstimator Make(params (long t, int x, int y)[] s)
    {
        var e = new ThrowEstimator(1000);
        foreach (var (t, x, y) in s) e.Add(t, new PxPoint(x, y));
        return e;
    }

    [Fact]
    public void Fast_horizontal_clamps_to_max()
    {
        var e = Make((0, 0, 0), (10, 20, 0), (20, 40, 0), (30, 60, 0));
        var r = e.Estimate(35, 1);
        r.VxArt.ShouldBe(1500, 1e-6);
        r.VyArt.ShouldBe(0, 1e-6);
        r.IsThrow.ShouldBeTrue();
    }

    [Fact]
    public void Medium_speed_is_throw_and_scale_divides()
    {
        var e = Make((0, 0, 0), (10, 5, 0), (20, 10, 0), (30, 15, 0));
        e.Estimate(35, 1).VxArt.ShouldBe(500, 1e-6);
        e.Estimate(35, 1).IsThrow.ShouldBeTrue();
        e.Estimate(35, 2).VxArt.ShouldBe(250, 1e-6);
    }

    [Fact]
    public void Slow_motion_is_drop()
    {
        var e = Make((0, 0, 0), (10, 1, 0), (20, 2, 0), (30, 3, 0));
        var r = e.Estimate(35, 1);
        r.IsThrow.ShouldBeFalse();
        r.VxArt.ShouldBe(100, 1e-6);
    }

    [Fact]
    public void Stale_newest_sample_gives_zero()
    {
        var e = Make((0, 0, 0), (10, 20, 0), (20, 40, 0), (30, 60, 0));
        e.Estimate(90, 1).ShouldBe(new ThrowResult(0, 0, false));
    }

    [Fact]
    public void Samples_outside_window_are_excluded()
    {
        var e = Make((0, 0, 0), (10, 50, 0), (20, 100, 0), (30, 150, 0),
                     (120, 150, 0), (140, 150, 0), (160, 150, 0), (180, 150, 0), (200, 150, 0));
        var r = e.Estimate(205, 1);
        r.IsThrow.ShouldBeFalse();
        r.VxArt.ShouldBe(0, 1e-6);
    }

    [Fact]
    public void Single_sample_or_same_tick_returns_zero()
    {
        Make((0, 0, 0)).Estimate(5, 1).ShouldBe(new ThrowResult(0, 0, false));
        Make((10, 0, 0), (10, 50, 0)).Estimate(15, 1).ShouldBe(new ThrowResult(0, 0, false));
    }

    [Fact]
    public void Diagonal_clamp_preserves_direction()
    {
        var e = Make((0, 0, 0), (10, 30, 10), (20, 60, 20), (30, 90, 30));
        var r = e.Estimate(35, 1);
        Math.Sqrt(r.VxArt * r.VxArt + r.VyArt * r.VyArt).ShouldBe(1500, 1e-6);
        (r.VxArt / r.VyArt).ShouldBe(3, 1e-6);
    }

    [Fact]
    public void Clear_empties_and_overflow_is_safe()
    {
        var e = Make((0, 0, 0), (10, 20, 0), (20, 40, 0));
        e.Clear();
        e.Estimate(25, 1).ShouldBe(new ThrowResult(0, 0, false));

        for (int i = 0; i < ThrowEstimator.Capacity * 3; i++) e.Add(i, new PxPoint(i * 5, 0));
        var r = e.Estimate(ThrowEstimator.Capacity * 3, 1);
        r.VxArt.ShouldBe(1500, 1e-6); // 5000 px/s clamped
        r.IsThrow.ShouldBeTrue();
    }

    [Fact]
    public void Bad_scale_is_treated_as_one()
    {
        var e = Make((0, 0, 0), (10, 5, 0), (20, 10, 0));
        e.Estimate(25, 0).VxArt.ShouldBe(500, 1e-6);
    }
}
