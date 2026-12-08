using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ShowDesktopDetectorTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

    [Fact]
    public void Two_minimizes_in_300ms_is_none()
    {
        var d = new ShowDesktopDetector();
        d.OnMinimizeStart(Ms(0));
        d.OnMinimizeStart(Ms(100));
        d.Evaluate(Ms(110)).ShouldBe(HoldState.None);
    }

    [Fact]
    public void Three_minimizes_in_300ms_is_holding()
    {
        var d = new ShowDesktopDetector();
        d.OnMinimizeStart(Ms(0));
        d.OnMinimizeStart(Ms(100));
        d.OnMinimizeStart(Ms(200));
        d.Evaluate(Ms(210)).ShouldBe(HoldState.Holding);
    }

    [Fact]
    public void Three_minimizes_spread_over_400ms_is_none()
    {
        var d = new ShowDesktopDetector();
        d.OnMinimizeStart(Ms(0));
        d.OnMinimizeStart(Ms(200));
        d.OnMinimizeStart(Ms(400));
        d.Evaluate(Ms(410)).ShouldBe(HoldState.None);
    }

    [Fact]
    public void Desktop_foreground_starts_hold()
    {
        var d = new ShowDesktopDetector();
        d.OnDesktopForeground(Ms(0));
        d.Evaluate(Ms(10)).ShouldBe(HoldState.Holding);
    }

    [Fact]
    public void Holding_persists_under_2s_and_reports_remaining()
    {
        var d = new ShowDesktopDetector();
        d.OnDesktopForeground(Ms(0));
        d.Evaluate(Ms(1999)).ShouldBe(HoldState.Holding);
        d.UntilHoldEnd(Ms(500)).ShouldBe(Ms(1500));
        d.UntilHoldEnd(Ms(5000)).ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Expires_once_at_2s()
    {
        var d = new ShowDesktopDetector();
        d.OnDesktopForeground(Ms(0));
        d.Evaluate(Ms(2000)).ShouldBe(HoldState.Expired);
        d.Evaluate(Ms(2010)).ShouldBe(HoldState.None);
    }

    [Fact]
    public void Windows_returned_ends_hold_without_expired()
    {
        var d = new ShowDesktopDetector();
        d.OnDesktopForeground(Ms(0));
        d.OnWindowsReturned();
        d.Evaluate(Ms(100)).ShouldBe(HoldState.None);
        d.Evaluate(Ms(3000)).ShouldBe(HoldState.None);
    }

    [Fact]
    public void Reset_clears_state_and_until_hold_end_is_null()
    {
        var d = new ShowDesktopDetector();
        d.OnDesktopForeground(Ms(0));
        d.Reset();
        d.UntilHoldEnd(Ms(10)).ShouldBeNull();
        d.Evaluate(Ms(10)).ShouldBe(HoldState.None);
    }

    [Fact]
    public void Win_d_burst_holds_full_2s_then_expires()
    {
        var d = new ShowDesktopDetector();
        d.OnMinimizeStart(Ms(0));
        d.OnMinimizeStart(Ms(50));
        d.OnMinimizeStart(Ms(100));
        d.Evaluate(Ms(1000)).ShouldBe(HoldState.Holding);
        d.Evaluate(Ms(2099)).ShouldBe(HoldState.Holding);
        d.Evaluate(Ms(2100)).ShouldBe(HoldState.Expired);
    }
}
