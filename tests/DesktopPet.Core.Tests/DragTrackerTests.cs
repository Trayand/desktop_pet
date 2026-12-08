using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class DragTrackerTests
{
    [Fact]
    public void Three_px_is_not_a_drag()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(80, 70));
        var u = t.Move(new PxPoint(103, 100));
        u.IsDragging.ShouldBeFalse();
        u.JustStarted.ShouldBeFalse();
    }

    [Fact]
    public void Four_px_starts_drag_once()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(80, 70));
        var a = t.Move(new PxPoint(104, 100));
        a.IsDragging.ShouldBeTrue();
        a.JustStarted.ShouldBeTrue();
        var b = t.Move(new PxPoint(110, 100));
        b.IsDragging.ShouldBeTrue();
        b.JustStarted.ShouldBeFalse();
    }

    [Fact]
    public void Euclidean_not_chebyshev()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(0, 0), new PxPoint(0, 0));
        // (3,2) is 3.6 -> not a drag; (3,3) is 4.24 -> drag
        t.Move(new PxPoint(3, 2)).IsDragging.ShouldBeFalse();
        t.Move(new PxPoint(3, 3)).IsDragging.ShouldBeTrue();
    }

    [Fact]
    public void Offset_is_preserved()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(80, 70)); // offset (20,30)
        var u = t.Move(new PxPoint(300, 250));
        u.TopLeft.ShouldBe(new PxPoint(280, 220));
    }

    [Fact]
    public void Stays_dragging_after_returning_near_start()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(0, 0), new PxPoint(0, 0));
        t.Move(new PxPoint(50, 0));
        t.Move(new PxPoint(1, 0)).IsDragging.ShouldBeTrue();
    }

    [Fact]
    public void Up_without_drag()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(80, 70));
        t.Move(new PxPoint(101, 100));
        var r = t.Up(new PxPoint(101, 100));
        r.WasDrag.ShouldBeFalse();
        t.IsPressed.ShouldBeFalse();
    }

    [Fact]
    public void Up_after_drag()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(80, 70));
        t.Move(new PxPoint(200, 100));
        var r = t.Up(new PxPoint(210, 120));
        r.WasDrag.ShouldBeTrue();
        r.TopLeft.ShouldBe(new PxPoint(190, 90));
    }

    [Fact]
    public void Move_without_press_is_ignored()
    {
        var t = new DragTracker();
        t.Move(new PxPoint(500, 500)).IsDragging.ShouldBeFalse();
    }

    [Fact]
    public void Rescale_scales_the_cursor_to_window_offset()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(60, 60)); // offset 40,40
        t.Move(new PxPoint(110, 110)).IsDragging.ShouldBeTrue();
        t.Rescale(1.5);
        t.Move(new PxPoint(110, 110)).TopLeft.ShouldBe(new PxPoint(50, 50)); // 110 - 60
    }

    [Fact]
    public void Preview_does_not_change_the_offset()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(60, 60));
        t.Move(new PxPoint(110, 110));
        t.Preview(new PxPoint(110, 110), 1.5).ShouldBe(new PxPoint(50, 50));
        t.Move(new PxPoint(110, 110)).TopLeft.ShouldBe(new PxPoint(70, 70));
    }

    [Fact]
    public void Rescale_round_trip_is_stable()
    {
        var t = new DragTracker();
        t.Down(new PxPoint(100, 100), new PxPoint(60, 60));
        t.Move(new PxPoint(110, 110));
        for (var i = 0; i < 50; i++) { t.Rescale(1.5); t.Rescale(1 / 1.5); }
        t.Move(new PxPoint(110, 110)).TopLeft.ShouldBe(new PxPoint(70, 70));
    }
}
