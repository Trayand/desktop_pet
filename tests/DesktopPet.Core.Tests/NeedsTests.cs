using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class NeedsTests
{
    private static Needs Hour(Needs n, NeedsMode m)
    {
        for (var i = 0; i < 60; i++) n = NeedsMath.Integrate(n, TimeSpan.FromSeconds(60), m, NeedsRates.Default);
        return n;
    }

    [Fact]
    public void Awake_hour()
    {
        var n = Hour(new Needs(70, 70, 70), NeedsMode.Awake);
        // Owner feedback (2026-12): awake hunger is -30/h (was -12/h).
        n.Hunger.ShouldBe(40, 1e-6); n.Energy.ShouldBe(62, 1e-6); n.Happiness.ShouldBe(64, 1e-6);
    }

    [Fact]
    public void Napping_hour()
    {
        var n = Hour(new Needs(70, 70, 70), NeedsMode.Napping);
        n.Hunger.ShouldBe(64, 1e-6); n.Energy.ShouldBe(76, 1e-6); n.Happiness.ShouldBe(70, 1e-6);
    }

    [Fact]
    public void Step_is_clamped_to_60s()
    {
        var a = NeedsMath.Integrate(new Needs(70, 70, 70), TimeSpan.FromMinutes(10), NeedsMode.Awake, NeedsRates.Default);
        var b = NeedsMath.Integrate(new Needs(70, 70, 70), TimeSpan.FromSeconds(60), NeedsMode.Awake, NeedsRates.Default);
        a.ShouldBe(b);
    }

    [Fact]
    public void Negative_or_zero_changes_nothing()
    {
        var n = new Needs(70, 70, 70);
        NeedsMath.Integrate(n, TimeSpan.FromSeconds(-5), NeedsMode.Awake, NeedsRates.Default).ShouldBe(n);
        NeedsMath.Integrate(n, TimeSpan.Zero, NeedsMode.Awake, NeedsRates.Default).ShouldBe(n);
    }

    [Fact]
    public void Clamps_to_0_100()
    {
        Hour(new Needs(70, 99, 70), NeedsMode.Napping).Energy.ShouldBe(100, 1e-6);
        Hour(new Needs(1, 70, 70), NeedsMode.Awake).Hunger.ShouldBe(0, 1e-6);
    }

    [Fact]
    public void Thresholds_values()
    {
        NeedsThresholds.Hungry.ShouldBe(40); NeedsThresholds.Tired.ShouldBe(35);
        NeedsThresholds.VeryTired.ShouldBe(25); NeedsThresholds.Sad.ShouldBe(30);
        NeedsThresholds.EatBelow.ShouldBe(85); NeedsThresholds.SleepWake.ShouldBe(90);
    }
}
