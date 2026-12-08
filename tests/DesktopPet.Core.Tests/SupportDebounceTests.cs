using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class SupportDebounceTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

    [Fact]
    public void Present_is_supported()
    {
        new SupportDebounce().Observe(true, Ms(0)).ShouldBe(SupportVerdict.Supported);
    }

    [Fact]
    public void First_absence_is_pending()
    {
        var d = new SupportDebounce();
        d.Observe(false, Ms(0)).ShouldBe(SupportVerdict.Pending);
        d.IsPending.ShouldBeTrue();
    }

    [Fact]
    public void Two_consecutive_absences_30ms_apart_is_lost()
    {
        var d = new SupportDebounce();
        d.Observe(false, Ms(0));
        d.Observe(false, Ms(30)).ShouldBe(SupportVerdict.Lost);
        d.IsPending.ShouldBeFalse();
    }

    [Fact]
    public void Absent_for_200ms_elapsed_rule_is_lost()
    {
        var d = new SupportDebounce();
        d.Observe(false, Ms(0));
        d.Observe(false, Ms(200)).ShouldBe(SupportVerdict.Lost);
    }

    [Fact]
    public void Absent_twice_in_10ms_count_rule_is_lost()
    {
        var d = new SupportDebounce();
        d.Observe(false, Ms(0));
        d.Observe(false, Ms(10)).ShouldBe(SupportVerdict.Lost);
    }

    [Fact]
    public void Present_between_absences_resets()
    {
        var d = new SupportDebounce();
        d.Observe(false, Ms(0));
        d.Observe(true, Ms(10));
        d.Observe(false, Ms(20)).ShouldBe(SupportVerdict.Pending);
    }

    [Fact]
    public void Reset_clears_state()
    {
        var d = new SupportDebounce();
        d.Observe(false, Ms(0));
        d.Reset();
        d.IsPending.ShouldBeFalse();
        d.Observe(false, Ms(5)).ShouldBe(SupportVerdict.Pending);
    }

    [Fact]
    public void Lost_persists_until_present_or_reset()
    {
        var d = new SupportDebounce();
        d.Observe(false, Ms(0));
        d.Observe(false, Ms(10)).ShouldBe(SupportVerdict.Lost);
        d.Observe(false, Ms(20)).ShouldBe(SupportVerdict.Lost);
        d.Observe(true, Ms(30)).ShouldBe(SupportVerdict.Supported);
        d.Observe(false, Ms(40)).ShouldBe(SupportVerdict.Pending);
    }
}
