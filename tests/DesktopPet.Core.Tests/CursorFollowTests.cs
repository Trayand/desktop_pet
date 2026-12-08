using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class CursorFollowTests
{
    private static CursorInputs In(int cx, int cy = 500, int petMon = 0, int curMon = 0, double scale = 1.0, bool nap = false) =>
        new(new PxPoint(cx, cy), 1000, 520, petMon, curMon, 100, scale, nap);

    private static readonly TimeSpan T0 = TimeSpan.FromSeconds(100);

    [Fact]
    public void Right_level_chases()
    {
        var d = new CursorFollow().Evaluate(In(1300), T0);
        d.LookDirection.ShouldBe(1); d.ChaseAllowed.ShouldBeTrue(); d.ChaseDirection.ShouldBe(1);
        d.ChaseDistanceArt.ShouldBe(300 - CursorFollow.StopShortArt);
    }

    [Fact]
    public void Left_chases_left()
    {
        var d = new CursorFollow().Evaluate(In(700), T0);
        d.LookDirection.ShouldBe(-1); d.ChaseDirection.ShouldBe(-1); d.ChaseAllowed.ShouldBeTrue();
    }

    [Fact]
    public void Dead_zone_is_neutral()
    {
        var d = new CursorFollow().Evaluate(In(1005), T0);
        d.LookDirection.ShouldBe(0); d.ChaseAllowed.ShouldBeFalse();
    }

    [Fact]
    public void Too_close_no_chase_but_look()
    {
        var d = new CursorFollow().Evaluate(In(1030), T0);
        d.LookDirection.ShouldBe(1); d.ChaseAllowed.ShouldBeFalse();
    }

    [Fact]
    public void Other_monitor_look_only()
    {
        var d = new CursorFollow().Evaluate(In(1300, curMon: 1), T0);
        d.LookDirection.ShouldBe(1); d.ChaseAllowed.ShouldBeFalse();
    }

    [Theory]
    [InlineData(100)]
    [InlineData(700)]
    public void Not_level_no_chase(int y)
    {
        var d = new CursorFollow().Evaluate(In(1300, cy: y), T0);
        d.LookDirection.ShouldBe(1); d.ChaseAllowed.ShouldBeFalse();
    }

    [Fact]
    public void Napping_is_calm()
    {
        var d = new CursorFollow().Evaluate(In(1300, nap: true), T0);
        d.LookDirection.ShouldBe(0); d.ChaseAllowed.ShouldBeFalse();
    }

    [Fact]
    public void Cooldown_blocks_until_60s()
    {
        var f = new CursorFollow();
        f.NoteChaseStarted(T0);
        f.Evaluate(In(1300), T0 + TimeSpan.FromSeconds(59)).ChaseAllowed.ShouldBeFalse();
        f.Evaluate(In(1300), T0 + TimeSpan.FromSeconds(60)).ChaseAllowed.ShouldBeTrue();
    }

    [Fact]
    public void Scale_converts_to_art_px()
    {
        var d = new CursorFollow().Evaluate(In(1300, scale: 2.0), T0);
        d.ChaseDistanceArt.ShouldBe(150 - CursorFollow.StopShortArt);
    }

    [Fact]
    public void Consts()
    {
        CursorFollow.ChaseMaxSeconds.ShouldBe(8);
        CursorFollow.StopShortArt.ShouldBe(40);
    }
}
