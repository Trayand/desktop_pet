using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class EnumerationDebounceTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

    [Fact]
    public void Request_due_after_quiet()
    {
        var d = new EnumerationDebounce();
        d.Request(Ms(0));
        d.UntilDue(Ms(0)).ShouldBe(Ms(100));
        d.UntilDue(Ms(60)).ShouldBe(Ms(40));
    }

    [Fact]
    public void Second_request_restarts_quiet()
    {
        var d = new EnumerationDebounce();
        d.Request(Ms(0));
        d.Request(Ms(60));
        d.UntilDue(Ms(60)).ShouldBe(Ms(100));
        d.TakeDue(Ms(159)).ShouldBeFalse();
        d.TakeDue(Ms(160)).ShouldBeTrue();
    }

    [Fact]
    public void Steady_stream_capped_at_250()
    {
        var d = new EnumerationDebounce();
        for (var t = 0; t <= 240; t += 60) d.Request(Ms(t));
        d.TakeDue(Ms(249)).ShouldBeFalse();
        d.TakeDue(Ms(250)).ShouldBeTrue();
    }

    [Fact]
    public void TakeDue_clears_slot()
    {
        var d = new EnumerationDebounce();
        d.Request(Ms(0));
        d.TakeDue(Ms(50)).ShouldBeFalse();
        d.TakeDue(Ms(100)).ShouldBeTrue();
        d.UntilDue(Ms(100)).ShouldBeNull();
        d.TakeDue(Ms(200)).ShouldBeFalse();
        d.IsPending.ShouldBeFalse();
    }

    [Fact]
    public void RequestAfter_empty_sets_due()
    {
        var d = new EnumerationDebounce();
        d.RequestAfter(Ms(10), Ms(500));
        d.UntilDue(Ms(10)).ShouldBe(Ms(500));
    }

    [Fact]
    public void RequestAfter_never_extends()
    {
        var d = new EnumerationDebounce();
        d.Request(Ms(0));
        d.RequestAfter(Ms(0), Ms(500));
        d.UntilDue(Ms(0)).ShouldBe(Ms(100));
        d.RequestAfter(Ms(0), Ms(30));
        d.UntilDue(Ms(0)).ShouldBe(Ms(30));
    }

    [Fact]
    public void Clear_empties()
    {
        var d = new EnumerationDebounce();
        d.Request(Ms(0));
        d.Clear();
        d.IsPending.ShouldBeFalse();
        d.UntilDue(Ms(0)).ShouldBeNull();
    }

    [Fact]
    public void UntilDue_floors_at_zero()
    {
        var d = new EnumerationDebounce();
        d.Request(Ms(0));
        d.UntilDue(Ms(900)).ShouldBe(TimeSpan.Zero);
    }
}
