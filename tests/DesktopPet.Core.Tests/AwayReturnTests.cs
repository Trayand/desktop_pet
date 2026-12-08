using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class AwayReturnTests
{
    private static TimeSpan T(double s) => TimeSpan.FromSeconds(s);
    private static readonly ReturnGates Open = new(false, false, false, true);

    private static ReturnPlan Run(uint peak, ReturnGates? g = null, double at = 0)
    {
        var a = new AwayReturn();
        a.Observe(peak);
        return a.OnReturn(T(at), g ?? Open);
    }

    [Fact] public void Under_five_minutes_is_none() => Run(299999).Tier.ShouldBe(ReturnTier.None);

    [Fact]
    public void Exactly_five_minutes_is_small()
    {
        var p = Run(300000);
        p.ShouldBe(new ReturnPlan(ReturnTier.Small, true, false, false, true));
        Run(1800000).Tier.ShouldBe(ReturnTier.Small);
    }

    [Fact]
    public void Over_thirty_minutes_is_long()
    {
        Run(1800001).ShouldBe(new ReturnPlan(ReturnTier.Long, true, true, true, true));
        Run(14400000).Tier.ShouldBe(ReturnTier.Long);
    }

    [Fact]
    public void Over_four_hours_is_gone()
    {
        Run(14400001).ShouldBe(new ReturnPlan(ReturnTier.Gone, false, false, true, true));
        Run(uint.MaxValue).Tier.ShouldBe(ReturnTier.Gone);
    }

    [Fact]
    public void Observe_keeps_the_maximum()
    {
        var a = new AwayReturn();
        a.Observe(2000000); a.Observe(10); a.Observe(400000);
        a.OnReturn(T(0), Open).Tier.ShouldBe(ReturnTier.Long);
    }

    [Fact]
    public void Limiter_blocks_within_ten_minutes_and_allows_at_ten()
    {
        var a = new AwayReturn();
        a.Observe(400000);
        a.OnReturn(T(0), Open).Tier.ShouldBe(ReturnTier.Small);
        a.Observe(400000);
        a.OnReturn(T(599), Open).Tier.ShouldBe(ReturnTier.None);
        a.Observe(400000);
        a.OnReturn(T(600), Open).Tier.ShouldBe(ReturnTier.Small);
    }

    [Fact]
    public void Held_or_fullscreen_returns_none_and_does_not_start_limiter()
    {
        var a = new AwayReturn();
        a.Observe(400000);
        a.OnReturn(T(0), new ReturnGates(true, false, false, true)).Tier.ShouldBe(ReturnTier.None);
        a.Observe(400000);
        a.OnReturn(T(1), new ReturnGates(false, true, false, true)).Tier.ShouldBe(ReturnTier.None);
        a.Observe(400000);
        a.OnReturn(T(2), Open).Tier.ShouldBe(ReturnTier.Small);
    }

    [Fact]
    public void Activity_low_and_bubbles_off_clear_the_bubble_only()
    {
        var low = Run(2000000, new ReturnGates(false, false, true, true));
        low.WelcomeBubble.ShouldBeFalse(); low.Happy.ShouldBeTrue(); low.Excited.ShouldBeTrue();
        var off = Run(2000000, new ReturnGates(false, false, false, false));
        off.WelcomeBubble.ShouldBeFalse(); off.Happy.ShouldBeTrue();
        Run(15000000, new ReturnGates(false, false, true, true)).WelcomeBubble.ShouldBeFalse();
    }

    [Fact]
    public void Peak_is_consumed()
    {
        var a = new AwayReturn();
        a.Observe(400000);
        a.OnReturn(T(0), Open);
        a.OnReturn(T(1000), Open).Tier.ShouldBe(ReturnTier.None);
    }

    [Fact]
    public void Reset_forgets_peak_and_limiter()
    {
        var a = new AwayReturn();
        a.Observe(400000);
        a.OnReturn(T(0), Open);
        a.Observe(400000);
        a.Reset();
        a.OnReturn(T(1), Open).Tier.ShouldBe(ReturnTier.None);
        a.Observe(400000);
        a.OnReturn(T(2), Open).Tier.ShouldBe(ReturnTier.Small);
    }
}
