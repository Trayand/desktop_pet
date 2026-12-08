using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class BubbleLayoutTests
{
    private static readonly PxRect Work = new(0, 0, 1000, 800);

    [Fact]
    public void Place_AboveAndCentred()
    {
        var pet = new PxRect(480, 400, 544, 464);
        var p = BubbleLayout.Place(pet, Work, 100, 30);
        p.Below.ShouldBeFalse();
        p.TopLeft.Y.ShouldBe(400 - 30 - BubbleLayout.GapPx);
        p.TopLeft.X.ShouldBe(512 - 50);
    }

    [Fact]
    public void Place_ClampsLeft()
    {
        var p = BubbleLayout.Place(new PxRect(0, 400, 64, 464), Work, 100, 30);
        p.TopLeft.X.ShouldBe(0);
    }

    [Fact]
    public void Place_ClampsRight()
    {
        var p = BubbleLayout.Place(new PxRect(936, 400, 1000, 464), Work, 100, 30);
        (p.TopLeft.X + 100).ShouldBe(1000);
    }

    [Fact]
    public void Place_FlipsBelowWhenNoRoom()
    {
        var pet = new PxRect(480, 10, 544, 74);
        var p = BubbleLayout.Place(pet, Work, 100, 30);
        p.Below.ShouldBeTrue();
        p.TopLeft.Y.ShouldBe(74 + BubbleLayout.GapPx);
    }

    [Fact]
    public void Place_WiderThanWorkArea_DoesNotThrow()
    {
        var p = BubbleLayout.Place(new PxRect(480, 400, 544, 464), Work, 1500, 30);
        p.TopLeft.X.ShouldBe(0);
    }

    [Fact]
    public void QuitRegions_InsideAndDisjoint()
    {
        var r = BubbleLayout.QuitRegions(160, 60);
        var all = new PxRect(0, 0, 160, 60);
        all.Contains(r.Bye).ShouldBeTrue();
        all.Contains(r.Stay).ShouldBeTrue();
        r.Bye.Right.ShouldBeLessThanOrEqualTo(r.Stay.Left);
        r.Bye.Width.ShouldBeGreaterThanOrEqualTo(24);
        r.Stay.Width.ShouldBeGreaterThanOrEqualTo(24);
        r.Bye.Top.ShouldBeGreaterThanOrEqualTo(36);
    }

    [Fact]
    public void HitTest_ReturnsChoice()
    {
        var r = BubbleLayout.QuitRegions(160, 60);
        BubbleLayout.HitTest(r, r.Bye.Center.X, r.Bye.Center.Y).ShouldBe(QuitChoice.Bye);
        BubbleLayout.HitTest(r, r.Stay.Center.X, r.Stay.Center.Y).ShouldBe(QuitChoice.Stay);
        BubbleLayout.HitTest(r, 80, 5).ShouldBe(QuitChoice.None);
    }
}
