using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class RevalidateScheduleTests
{
    private static TimeSpan S(double v) => TimeSpan.FromSeconds(v);
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

    [Fact]
    public void Clock_first_call_is_zero_then_delta()
    {
        var c = new TickClock();
        c.NextDtSeconds(S(1.0)).ShouldBe(0);
        c.NextDtSeconds(S(1.016)).ShouldBe(0.016, 1e-9);
    }

    [Fact]
    public void Clock_reset_gives_zero_no_catch_up()
    {
        var c = new TickClock();
        c.NextDtSeconds(S(1));
        c.Reset();
        c.NextDtSeconds(S(301)).ShouldBe(0);
    }

    [Fact]
    public void Clock_never_negative()
    {
        var c = new TickClock();
        c.NextDtSeconds(S(5));
        c.NextDtSeconds(S(4)).ShouldBe(0);
    }

    [Theory]
    [InlineData(WorldEvent.PowerResume, true)]
    [InlineData(WorldEvent.SessionUnlock, true)]
    [InlineData(WorldEvent.DisplayChange, true)]
    [InlineData(WorldEvent.DpiChange, true)]
    [InlineData(WorldEvent.WorkAreaChange, true)]
    [InlineData(WorldEvent.TaskbarCreated, true)]
    [InlineData(WorldEvent.DisplayOn, true)]
    [InlineData(WorldEvent.WindowsChanged, true)]
    [InlineData(WorldEvent.ForegroundChanged, true)]
    [InlineData(WorldEvent.PowerSuspend, false)]
    [InlineData(WorldEvent.SessionLock, false)]
    [InlineData(WorldEvent.DisplayOff, false)]
    public void WantsRevalidate_classification(WorldEvent e, bool expected) =>
        RevalidateSchedule.WantsRevalidate(e).ShouldBe(expected);

    [Fact]
    public void WindowsChanged_schedules_second_pass_and_coalesces()
    {
        var r = new RevalidateSchedule();
        r.Request(WorldEvent.WindowsChanged, S(10)).ShouldBeTrue();
        r.Request(WorldEvent.WindowsChanged, S(10) + Ms(50)).ShouldBeFalse();
        r.TakeDuePass(S(11.9)).ShouldBeFalse();
        r.TakeDuePass(S(12.1)).ShouldBeTrue();
    }

    [Fact]
    public void Two_pass_resume()
    {
        var r = new RevalidateSchedule();
        r.Request(WorldEvent.PowerResume, S(10)).ShouldBeTrue();
        r.UntilPass(S(10)).ShouldBe(Ms(2000));
        r.TakeDuePass(S(11.9)).ShouldBeFalse();
        r.TakeDuePass(S(12.0)).ShouldBeTrue();
        r.TakeDuePass(S(12.0)).ShouldBeFalse();
        r.UntilPass(S(12.0)).ShouldBeNull();
    }

    [Fact]
    public void Suspend_schedules_nothing()
    {
        var r = new RevalidateSchedule();
        r.Request(WorldEvent.PowerSuspend, S(1)).ShouldBeFalse();
        r.UntilPass(S(1)).ShouldBeNull();
    }

    [Fact]
    public void Immediate_runs_coalesce_but_pass_moves()
    {
        var r = new RevalidateSchedule();
        r.Request(WorldEvent.DisplayChange, S(10.00)).ShouldBeTrue();
        r.Request(WorldEvent.DisplayChange, S(10.05)).ShouldBeFalse();
        r.UntilPass(S(10.05)).ShouldBe(Ms(2000));
        r.Request(WorldEvent.DisplayChange, S(10.2)).ShouldBeTrue();
    }

    [Fact]
    public void Storm_is_bounded()
    {
        var r = new RevalidateSchedule();
        int immediate = 0;
        for (int k = 0; k < 1000; k++)
            if (r.Request(WorldEvent.WorkAreaChange, Ms(k))) immediate++;
        immediate.ShouldBeLessThanOrEqualTo(10);
        r.UntilPass(Ms(999)).ShouldNotBeNull();
        r.TakeDuePass(S(3)).ShouldBeTrue();
        r.TakeDuePass(S(3)).ShouldBeFalse();
    }

    [Fact]
    public void ObserveTick_gap_detection()
    {
        var r = new RevalidateSchedule();
        r.ObserveTick(S(0), Ms(16)).ShouldBeFalse();
        r.ObserveTick(Ms(100), Ms(16)).ShouldBeFalse();
        r.ObserveTick(Ms(2600), Ms(16)).ShouldBeTrue();
    }

    [Fact]
    public void ObserveTick_infinite_wait_never_triggers()
    {
        var r = new RevalidateSchedule();
        r.ObserveTick(S(0), null);
        r.ObserveTick(S(600), null).ShouldBeFalse();
    }

    [Fact]
    public void ObserveTick_long_sleep_not_false_resume()
    {
        var r = new RevalidateSchedule();
        r.ObserveTick(S(0), S(40));
        r.ObserveTick(S(41), S(40)).ShouldBeFalse();
        r.ObserveTick(S(41 + 43), S(40)).ShouldBeTrue();
    }

    [Fact]
    public void Clear_drops_pass_and_memory()
    {
        var r = new RevalidateSchedule();
        r.Request(WorldEvent.PowerResume, S(1));
        r.ObserveTick(S(1), Ms(16));
        r.Clear();
        r.UntilPass(S(1)).ShouldBeNull();
        r.ObserveTick(S(100), Ms(16)).ShouldBeFalse();
    }
}
