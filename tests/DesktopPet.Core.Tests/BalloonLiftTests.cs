using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class BalloonLiftTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Rises_once_then_rests()
    {
        var l = new BalloonLift();
        l.At(S(0)).ShouldBe(0);
        l.SetUp(true, S(10));
        l.At(S(10.8)).ShouldBe(0.5, 0.01);
        l.IsMoving(S(10.8)).ShouldBeTrue();
        l.At(S(30)).ShouldBe(1);
        l.IsMoving(S(30)).ShouldBeFalse();
    }

    [Fact]
    public void Turning_back_half_way_starts_from_where_it_is()
    {
        var l = new BalloonLift();
        l.SetUp(true, S(0));
        l.SetUp(false, S(0.8));
        l.At(S(0.8)).ShouldBe(0.5, 0.01);
        l.At(S(5)).ShouldBe(0);
    }

    [Fact]
    public void Never_leaves_the_top_of_the_monitor()
    {
        BalloonLift.Altitude(1, 100, 1000, 0).ShouldBe(125);
        BalloonLift.Altitude(1, 100, 250, 0).ShouldBe(50);
        BalloonLift.Altitude(1, 100, 120, 0).ShouldBe(0);
    }
}
