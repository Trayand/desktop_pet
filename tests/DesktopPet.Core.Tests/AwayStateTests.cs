using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class AwayStateTests
{
    [Fact] public void Below_threshold_none() => new AwayState().Update(179999).ShouldBe(AwayTransition.None);

    [Fact]
    public void Enters_once()
    {
        var s = new AwayState();
        s.Update(180000).ShouldBe(AwayTransition.Entered);
        s.IsAway.ShouldBeTrue();
        s.Update(180000).ShouldBe(AwayTransition.None);
    }

    [Fact]
    public void Hysteresis_keeps_away_until_below_2s()
    {
        var s = new AwayState();
        s.Update(180000);
        s.Update(5000).ShouldBe(AwayTransition.None);
        s.Update(2000).ShouldBe(AwayTransition.None);
        s.IsAway.ShouldBeTrue();
        s.Update(1999).ShouldBe(AwayTransition.Exited);
        s.IsAway.ShouldBeFalse();
    }

    [Fact]
    public void Can_reenter_after_exit()
    {
        var s = new AwayState();
        s.Update(180000); s.Update(0);
        s.Update(180000).ShouldBe(AwayTransition.Entered);
    }

    [Fact]
    public void Overload_enters_at_given_threshold()
    {
        var s = new AwayState();
        s.Update(299999, 300000).ShouldBe(AwayTransition.None);
        s.Update(300000, 300000).ShouldBe(AwayTransition.Entered);
        s.Update(1999, 300000).ShouldBe(AwayTransition.Exited);
    }

    [Fact]
    public void Single_arg_overload_still_uses_180000()
    {
        var s = new AwayState();
        s.Update(179999).ShouldBe(AwayTransition.None);
        s.Update(180000).ShouldBe(AwayTransition.Entered);
    }

    [Fact]
    public void Reset_clears()
    {
        var s = new AwayState();
        s.Update(180000);
        s.Reset();
        s.IsAway.ShouldBeFalse();
    }
}
