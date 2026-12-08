using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class FailureBudgetTests
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(30);

    [Fact]
    public void Burst_of_20_inside_window_is_exhausted()
    {
        var b = new FailureBudget(20, Window);
        var exhausted = false;
        for (var i = 0; i < 20; i++) exhausted = b.RecordFailure(TimeSpan.FromMilliseconds(i * 100));
        exhausted.ShouldBeTrue();
    }

    [Fact]
    public void Nineteen_is_not_exhausted()
    {
        var b = new FailureBudget(20, Window);
        var exhausted = false;
        for (var i = 0; i < 19; i++) exhausted = b.RecordFailure(TimeSpan.FromMilliseconds(i * 100));
        exhausted.ShouldBeFalse();
    }

    [Fact]
    public void Twenty_spaced_two_seconds_apart_never_exhaust()
    {
        var b = new FailureBudget(20, Window);
        for (var i = 0; i < 20; i++) b.RecordFailure(TimeSpan.FromSeconds(i * 2)).ShouldBeFalse();
    }

    [Fact]
    public void Reset_clears_failures()
    {
        var b = new FailureBudget(3, Window);
        b.RecordFailure(TimeSpan.Zero);
        b.RecordFailure(TimeSpan.FromSeconds(1));
        b.Reset();
        b.RecordFailure(TimeSpan.FromSeconds(2)).ShouldBeFalse();
    }

    [Fact]
    public void ShouldLogInFull_first_20_then_suppressed()
    {
        var b = new FailureBudget(20, Window);
        for (var i = 0; i < 20; i++) b.ShouldLogInFull(TimeSpan.FromSeconds(1)).ShouldBeTrue();
        b.ShouldLogInFull(TimeSpan.FromSeconds(2)).ShouldBeFalse();
        b.ShouldLogInFull(TimeSpan.FromSeconds(3)).ShouldBeFalse();
        b.TakeSuppressed().ShouldBe(2);
        b.TakeSuppressed().ShouldBe(0);
    }

    [Fact]
    public void ShouldLogInFull_true_again_after_window_rollover()
    {
        var b = new FailureBudget(20, Window);
        for (var i = 0; i < 21; i++) b.ShouldLogInFull(TimeSpan.FromSeconds(1));
        b.ShouldLogInFull(TimeSpan.FromSeconds(31)).ShouldBeTrue();
    }
}
