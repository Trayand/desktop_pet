using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class SystemPauseGateTests
{
    [Fact]
    public void First_enter_is_true_second_is_false()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Suspend).ShouldBeTrue();
        g.Enter(PauseReason.Lock).ShouldBeFalse();
        g.IsPaused.ShouldBeTrue();
    }

    [Fact]
    public void Exit_reports_clear_only_when_last_reason_leaves()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Suspend);
        g.Enter(PauseReason.Lock);
        g.Exit(PauseReason.Suspend).ShouldBeFalse();
        g.IsPaused.ShouldBeTrue();
        g.Exit(PauseReason.Lock).ShouldBeTrue();
        g.IsPaused.ShouldBeFalse();
    }

    [Fact]
    public void ExitResume_clears_suspend_and_display_off_but_keeps_lock()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Suspend);
        g.Enter(PauseReason.DisplayOff);
        g.Enter(PauseReason.Lock);
        g.ExitResume().ShouldBeFalse();
        g.Mask.ShouldBe(PauseReason.Lock);
    }

    [Fact]
    public void ExitResume_without_lock_reports_clear()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Suspend);
        g.Enter(PauseReason.DisplayOff);
        g.ExitResume().ShouldBeTrue();
    }

    [Fact]
    public void Exit_on_clear_gate_is_idempotent_no_false_resume()
    {
        var g = new SystemPauseGate();
        g.Exit(PauseReason.Lock).ShouldBeFalse();
        g.ExitResume().ShouldBeFalse();
        g.IsPaused.ShouldBeFalse();
    }

    private static readonly TimeSpan Age = TimeSpan.FromHours(4);

    [Fact]
    public void ExpireStale_before_maxAge_clears_nothing()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.DisplayOff, TimeSpan.FromSeconds(10));
        g.ExpireStale(TimeSpan.FromSeconds(10) + Age - TimeSpan.FromSeconds(1), Age).ShouldBe(PauseReason.None);
        g.Mask.ShouldBe(PauseReason.DisplayOff);
    }

    [Fact]
    public void ExpireStale_at_maxAge_clears_display_off_only()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.DisplayOff, TimeSpan.FromSeconds(10));
        g.ExpireStale(TimeSpan.FromSeconds(10) + Age, Age).ShouldBe(PauseReason.DisplayOff);
        g.IsPaused.ShouldBeFalse();
    }

    [Fact]
    public void ExpireStale_leaves_lock_and_suspend()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Suspend, TimeSpan.Zero);
        g.Enter(PauseReason.Lock, TimeSpan.Zero);
        g.Enter(PauseReason.DisplayOff, TimeSpan.Zero);
        g.ExpireStale(Age * 2, Age).ShouldBe(PauseReason.DisplayOff);
        g.Mask.ShouldBe(PauseReason.Suspend | PauseReason.Lock);
        g.ExpireStale(Age * 3, Age).ShouldBe(PauseReason.None);
    }

    [Fact]
    public void Lock_then_display_off_records_timestamp_even_though_enter_is_false()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Lock, TimeSpan.Zero).ShouldBeTrue();
        g.Enter(PauseReason.DisplayOff, TimeSpan.FromSeconds(5)).ShouldBeFalse();
        g.ExpireStale(TimeSpan.FromSeconds(5) + Age, Age).ShouldBe(PauseReason.DisplayOff);
        g.Mask.ShouldBe(PauseReason.Lock);
    }

    [Fact]
    public void Reentering_display_off_keeps_timestamp_but_exit_then_enter_resets_it()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.DisplayOff, TimeSpan.Zero);
        g.Enter(PauseReason.DisplayOff, TimeSpan.FromHours(3));
        g.ExpireStale(Age, Age).ShouldBe(PauseReason.DisplayOff);

        g.Enter(PauseReason.DisplayOff, TimeSpan.FromHours(5));
        g.Exit(PauseReason.DisplayOff);
        g.Enter(PauseReason.DisplayOff, TimeSpan.FromHours(6));
        g.ExpireStale(TimeSpan.FromHours(9), Age).ShouldBe(PauseReason.None);
        g.ExpireStale(TimeSpan.FromHours(10), Age).ShouldBe(PauseReason.DisplayOff);
    }

    [Fact]
    public void Untimestamped_enter_is_never_stale()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.DisplayOff);
        g.ExpireStale(Age * 10, Age).ShouldBe(PauseReason.None);
    }

    [Fact]
    public void Describe_is_stable()
    {
        SystemPauseGate.Describe(PauseReason.None).ShouldBe("None");
        SystemPauseGate.Describe(PauseReason.Suspend).ShouldBe("Suspend");
        SystemPauseGate.Describe(PauseReason.Lock | PauseReason.DisplayOff).ShouldBe("Lock|DisplayOff");
    }

    [Fact]
    public void Lock_displayoff_then_exit_both_leaves_none()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Lock);
        g.Enter(PauseReason.DisplayOff);
        g.Exit(PauseReason.Lock | PauseReason.DisplayOff).ShouldBeTrue();
        g.Mask.ShouldBe(PauseReason.None);
        g.IsPaused.ShouldBeFalse();
    }

    [Fact]
    public void ClearAll_empties_mask()
    {
        var g = new SystemPauseGate();
        g.Enter(PauseReason.Suspend);
        g.Enter(PauseReason.Lock);
        g.ClearAll();
        g.Mask.ShouldBe(PauseReason.None);
        g.IsPaused.ShouldBeFalse();
    }
}
