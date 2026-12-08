using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class MonitorLayoutMathTests
{
    private static MonitorInfo Mon(int i, PxRect b, PxRect? w = null, int dpi = 96, bool primary = false) =>
        new(i, b, w ?? b, dpi, primary);

    private static readonly MonitorInfo Primary1080 =
        Mon(0, new PxRect(0, 0, 1920, 1080), new PxRect(0, 0, 1920, 1032), 96, true);

    [Fact]
    public void FindMonitor_negative_coordinates()
    {
        var left = Mon(1, new PxRect(-1920, 0, 0, 1080));
        var m = new[] { Primary1080, left };
        MonitorLayoutMath.FindMonitorForAnchor(m, new PxPoint(-500, 300))!.Index.ShouldBe(1);
    }

    [Fact]
    public void FindMonitor_gap_returns_null()
    {
        var a = Mon(0, new PxRect(0, 0, 1920, 1080), primary: true);
        var b = Mon(1, new PxRect(1920, -600, 3840, 480));
        MonitorLayoutMath.FindMonitorForAnchor(new[] { a, b }, new PxPoint(2500, 700)).ShouldBeNull();
    }

    [Fact]
    public void FirstLaunch_96dpi()
    {
        MonitorLayoutMath.FirstLaunchPosition(new[] { Primary1080 }).ShouldBe(new PxPoint(1840, 968));
    }

    [Fact]
    public void FirstLaunch_144dpi()
    {
        var p = Mon(0, new PxRect(0, 0, 2560, 1440), new PxRect(0, 0, 2560, 1392), 144, true);
        // size 96, margin 24 (scale 1.5)
        MonitorLayoutMath.FirstLaunchPosition(new[] { p }).ShouldBe(new PxPoint(2560 - 24 - 96, 1392 - 96));
    }

    [Fact]
    public void FirstLaunch_uses_primary_not_first()
    {
        var other = Mon(0, new PxRect(-1920, 0, 0, 1080));
        var prim = Mon(1, new PxRect(0, 0, 1920, 1080), new PxRect(0, 0, 1920, 1032), 96, true);
        MonitorLayoutMath.FirstLaunchPosition(new[] { other, prim }).ShouldBe(new PxPoint(1840, 968));
    }

    [Fact]
    public void Snap_inside_unchanged()
    {
        MonitorLayoutMath.SnapToVisible(new[] { Primary1080 }, new PxPoint(500, 500), 128)
            .ShouldBe(new PxPoint(500, 500));
    }

    [Fact]
    public void Snap_uses_bounds_not_work_area()
    {
        // bottom at 1080 is inside Bounds even though the work area ends at 1032
        MonitorLayoutMath.SnapToVisible(new[] { Primary1080 }, new PxPoint(500, 1080 - 128), 128)
            .ShouldBe(new PxPoint(500, 952));
    }

    [Fact]
    public void Snap_half_off_right_edge()
    {
        MonitorLayoutMath.SnapToVisible(new[] { Primary1080 }, new PxPoint(1920 - 64, 300), 128)
            .ShouldBe(new PxPoint(1920 - 128, 300));
    }

    [Fact]
    public void Snap_vertical_gap_of_L_layout()
    {
        var a = Mon(0, new PxRect(0, 0, 1920, 1080), primary: true);
        var b = Mon(1, new PxRect(1920, -600, 3840, 480));
        var r = MonitorLayoutMath.SnapToVisible(new[] { a, b }, new PxPoint(2000, 500), 128);
        r.ShouldBe(new PxPoint(2000, 480 - 128));
    }

    [Fact]
    public void Snap_far_offscreen()
    {
        var r = MonitorLayoutMath.SnapToVisible(new[] { Primary1080 }, new PxPoint(-5000, -5000), 128);
        r.ShouldBe(new PxPoint(0, 0));
    }

    [Fact]
    public void Snap_spanning_two_adjacent_monitors_unchanged()
    {
        var a = Mon(0, new PxRect(0, 0, 1920, 1080), primary: true);
        var b = Mon(1, new PxRect(1920, 0, 3840, 1080));
        MonitorLayoutMath.SnapToVisible(new[] { a, b }, new PxPoint(1900, 100), 128)
            .ShouldBe(new PxPoint(1900, 100));
    }

    [Fact]
    public void Snap_respects_size_argument()
    {
        MonitorLayoutMath.SnapToVisible(new[] { Primary1080 }, new PxPoint(1800, 0), 192)
            .ShouldBe(new PxPoint(1920 - 192, 0));
    }

    [Fact]
    public void Restore_null_is_first_launch()
    {
        MonitorLayoutMath.RestorePosition(new[] { Primary1080 }, null, 128).ShouldBe(new PxPoint(1840, 968));
    }

    [Fact]
    public void Restore_valid_saved_kept()
    {
        MonitorLayoutMath.RestorePosition(new[] { Primary1080 }, new PxPoint(400, 300), 128)
            .ShouldBe(new PxPoint(400, 300));
    }

    [Fact]
    public void Restore_saved_partly_off_is_snapped()
    {
        MonitorLayoutMath.RestorePosition(new[] { Primary1080 }, new PxPoint(1850, 300), 128)
            .ShouldBe(new PxPoint(1792, 300));
    }

    [Fact]
    public void Restore_unplugged_monitor_falls_back_to_primary()
    {
        MonitorLayoutMath.RestorePosition(new[] { Primary1080 }, new PxPoint(-1500, 200), 128)
            .ShouldBe(new PxPoint(1840, 968));
    }

    private static readonly MonitorInfo Dpi96 = Mon(0, new PxRect(0, 0, 1920, 1080), dpi: 96, primary: true);
    private static readonly MonitorInfo Dpi144 = Mon(1, new PxRect(1920, 0, 3840, 1080), dpi: 144);

    [Fact]
    public void AcceptsScaleSwitch_true_when_rescaled_center_is_inside_target()
    {
        // cursor at x=2000 grabbed 80 px (scaled) into a 96 px window: window 1920..2016, center 1968
        MonitorLayoutMath.AcceptsScaleSwitch(Dpi144, PxRect.FromTopLeft(new PxPoint(1920, 100), 96, 96)).ShouldBeTrue();
    }

    [Fact]
    public void AcceptsScaleSwitch_false_when_rescaled_center_lands_back_on_old_monitor()
    {
        // Seam ping-pong: 64 px window at x=1860 has its center (1892) on the old side; the cursor grabbed 60 px in.
        // Rescaled offset is 90, window becomes 1800..1896, center 1848 is back on the old monitor.
        MonitorLayoutMath.AcceptsScaleSwitch(Dpi144, PxRect.FromTopLeft(new PxPoint(1800, 100), 96, 96)).ShouldBeFalse();
    }

    [Fact]
    public void AcceptsScaleSwitch_uses_bounds_with_negative_coordinates()
    {
        var left = Mon(2, new PxRect(-2880, 0, 0, 1620), dpi: 144);
        MonitorLayoutMath.AcceptsScaleSwitch(left, PxRect.FromTopLeft(new PxPoint(-40, 100), 96, 96)).ShouldBeFalse();
        MonitorLayoutMath.AcceptsScaleSwitch(left, PxRect.FromTopLeft(new PxPoint(-400, 100), 96, 96)).ShouldBeTrue();
    }

    [Fact]
    public void Restore_at_anchor_scale_saved_point_on_144dpi_monitor_fits_at_size_96()
    {
        var m = new[] { Dpi96, Dpi144 };
        // Saved 20 px from the right edge of the 144 dpi monitor: fits at 64 only just; at 96 it must be pushed in.
        var r = MonitorLayoutMath.RestoreAtAnchorScale(m, new PxPoint(3840 - 60, 400));
        r.Monitor.ShouldNotBeNull().Index.ShouldBe(1);
        var size = ScalePolicy.WindowSize(r.Monitor!.Dpi);
        size.ShouldBe(96);
        Dpi144.Bounds.Contains(PxRect.FromTopLeft(r.TopLeft, size, size)).ShouldBeTrue();
    }

    [Fact]
    public void Restore_at_anchor_scale_without_saved_uses_primary()
    {
        var r = MonitorLayoutMath.RestoreAtAnchorScale(new[] { Dpi96, Dpi144 }, null);
        r.Monitor.ShouldNotBeNull().Index.ShouldBe(0);
    }
}
