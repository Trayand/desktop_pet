using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class OfflineDecayTests
{
    private static readonly NeedsRates R = NeedsRates.Default;

    [Fact]
    public void Three_days_capped_at_8h()
    {
        var n = NeedsMath.OfflineDecay(new Needs(80, 10, 80), TimeSpan.FromDays(3), R);
        n.Hunger.ShouldBe(32, 1e-6); n.Energy.ShouldBe(100, 1e-6); n.Happiness.ShouldBe(56, 1e-6);
    }

    [Fact]
    public void Floor_at_25()
    {
        var n = NeedsMath.OfflineDecay(new Needs(50, 50, 40), TimeSpan.FromHours(8), R);
        n.Hunger.ShouldBe(25, 1e-6); n.Happiness.ShouldBe(25, 1e-6);
    }

    [Fact]
    public void Floor_never_raises()
    {
        NeedsMath.OfflineDecay(new Needs(10, 50, 10), TimeSpan.FromHours(8), R).Hunger.ShouldBe(10, 1e-6);
    }

    [Fact]
    public void Negative_gap_unchanged()
    {
        var n = new Needs(80, 10, 80);
        NeedsMath.OfflineDecay(n, TimeSpan.FromHours(-2), R).ShouldBe(n);
    }

    [Fact]
    public void Three_day_gap_at_or_above_floor()
    {
        var n = NeedsMath.OfflineDecay(new Needs(60, 60, 60), TimeSpan.FromDays(3), R);
        n.Hunger.ShouldBeGreaterThanOrEqualTo(25); n.Happiness.ShouldBeGreaterThanOrEqualTo(25);
    }
}
