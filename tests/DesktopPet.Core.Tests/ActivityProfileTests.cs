using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Core.Tests;

public class ActivityProfileTests
{
    [Fact]
    public void Calm_values()
    {
        var p = ActivityProfile.For(ActivityLevel.Calm);
        Assert.Equal((0.6, 0.3, 0.3, 0.5, 1.0, 1.5),
            (p.WalkMultiplier, p.RunMultiplier, p.JumpMultiplier, p.ChaseMultiplier, p.LookMultiplier, p.IdleDurationScale));
    }

    [Fact]
    public void Normal_values()
    {
        var p = ActivityProfile.For(ActivityLevel.Normal);
        Assert.Equal((1.0, 1.0, 1.0, 1.0, 1.0, 1.0),
            (p.WalkMultiplier, p.RunMultiplier, p.JumpMultiplier, p.ChaseMultiplier, p.LookMultiplier, p.IdleDurationScale));
    }

    [Fact]
    public void Chaotic_values()
    {
        var p = ActivityProfile.For(ActivityLevel.Chaotic);
        Assert.Equal((1.2, 2.0, 2.0, 1.5, 1.0, 0.6),
            (p.WalkMultiplier, p.RunMultiplier, p.JumpMultiplier, p.ChaseMultiplier, p.LookMultiplier, p.IdleDurationScale));
    }

    [Theory]
    [InlineData("CALM", ActivityLevel.Calm)]
    [InlineData("chaotic", ActivityLevel.Chaotic)]
    [InlineData("normal", ActivityLevel.Normal)]
    [InlineData(null, ActivityLevel.Normal)]
    [InlineData("", ActivityLevel.Normal)]
    [InlineData("wild", ActivityLevel.Normal)]
    public void Parse_maps(string? text, ActivityLevel expected) => Assert.Equal(expected, ActivityProfile.Parse(text));

    [Fact]
    public void Apply_chaotic_on_neutral_leaves_other_fields()
    {
        var b = ActivityProfile.For(ActivityLevel.Chaotic).Apply(NeedsBias.Neutral);
        Assert.Equal(1.2, b.WalkMultiplier);
        Assert.Equal(2.0, b.RunMultiplier);
        Assert.Equal(2.0, b.JumpMultiplier);
        Assert.Equal(1.5, b.ChaseMultiplier);
        Assert.Equal(1.0, b.LookMultiplier);
        Assert.Equal((0.0, 0.0, 1.0, 1.0), (b.EatWeight, b.GoHomeWeight, b.SleepMultiplier, b.SitMultiplier));
    }

    [Theory]
    [InlineData(ActivityLevel.Calm)]
    [InlineData(ActivityLevel.Normal)]
    [InlineData(ActivityLevel.Chaotic)]
    public void Zeros_stay_zero(ActivityLevel level)
    {
        var nap = NeedsBias.From(Needs.Initial, napping: true, foodAvailable: false, homeReachable: false);
        var b = ActivityProfile.For(level).Apply(nap);
        Assert.Equal(0, b.RunMultiplier);
        Assert.Equal(0, b.JumpMultiplier);
        Assert.Equal(0, b.ChaseMultiplier);
    }

    [Fact]
    public void Nap_walk_times_chaotic() =>
        Assert.Equal(0.6, ActivityProfile.For(ActivityLevel.Chaotic).Apply(NeedsBias.Neutral with { WalkMultiplier = 0.5 }).WalkMultiplier, 10);

    [Fact]
    public void Normal_is_identity()
    {
        var b = NeedsBias.Neutral with { WalkMultiplier = 0.5, EatWeight = 25 };
        Assert.Equal(b, ActivityProfile.For(ActivityLevel.Normal).Apply(b));
    }
}
