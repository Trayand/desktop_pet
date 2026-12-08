using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class IdleLadderTests
{
    private const ActivityLevel N = ActivityLevel.Normal;

    [Fact]
    public void Normal_ladder_fires_each_stage_once()
    {
        var l = new IdleLadder();
        l.Update(59999, N, false).ShouldBe(LadderEvent.None);
        l.Update(60000, N, false).ShouldBe(LadderEvent.Yawn);
        l.Update(60000, N, false).ShouldBe(LadderEvent.None);
        l.Update(120000, N, false).ShouldBe(LadderEvent.Drowsy);
        l.Drowsy.ShouldBeTrue();
        l.Update(150000, N, false).ShouldBe(LadderEvent.None);
        l.Update(180000, N, false).ShouldBe(LadderEvent.Nap);
        l.Update(190000, N, false).ShouldBe(LadderEvent.None);
    }

    [Fact]
    public void Chaotic_behaves_like_normal()
    {
        var l = new IdleLadder();
        l.Update(60000, ActivityLevel.Chaotic, false).ShouldBe(LadderEvent.Yawn);
        l.Update(120000, ActivityLevel.Chaotic, false).ShouldBe(LadderEvent.Drowsy);
        IdleLadder.NapAfterMs(ActivityLevel.Chaotic).ShouldBe(180000u);
    }

    [Fact]
    public void Calm_has_no_yawn_and_late_drowsy()
    {
        var l = new IdleLadder();
        l.Update(60000, ActivityLevel.Calm, false).ShouldBe(LadderEvent.None);
        l.Update(120000, ActivityLevel.Calm, false).ShouldBe(LadderEvent.None);
        l.Update(180000, ActivityLevel.Calm, false).ShouldBe(LadderEvent.Drowsy);
        l.Update(299999, ActivityLevel.Calm, false).ShouldBe(LadderEvent.None);
        l.Update(300000, ActivityLevel.Calm, false).ShouldBe(LadderEvent.Nap);
        IdleLadder.NapAfterMs(ActivityLevel.Calm).ShouldBe(300000u);
        IdleLadder.NapAfterMs(ActivityLevel.Normal).ShouldBe(180000u);
    }

    [Fact]
    public void Stretch_resets_when_idle_drops()
    {
        var l = new IdleLadder();
        l.Update(120000, N, false).ShouldBe(LadderEvent.Drowsy);
        l.Update(500, N, false).ShouldBe(LadderEvent.None);
        l.Drowsy.ShouldBeFalse();
        l.Update(60000, N, false).ShouldBe(LadderEvent.Yawn);
        l.Update(120000, N, false).ShouldBe(LadderEvent.Drowsy);
    }

    [Fact]
    public void Blocked_never_fires_and_does_not_consume()
    {
        var l = new IdleLadder();
        l.Update(60000, N, true).ShouldBe(LadderEvent.None);
        l.Update(75000, N, true).ShouldBe(LadderEvent.None);
        l.Update(90000, N, false).ShouldBe(LadderEvent.Yawn);
    }

    [Fact]
    public void Skipped_lower_stage_is_not_replayed()
    {
        var l = new IdleLadder();
        l.Update(120000, N, true).ShouldBe(LadderEvent.None);
        l.Update(130000, N, false).ShouldBe(LadderEvent.Drowsy);
        l.Update(140000, N, false).ShouldBe(LadderEvent.None);

        var m = new IdleLadder();
        m.Update(61000, N, true).ShouldBe(LadderEvent.None);
        m.Update(61000, N, false).ShouldBe(LadderEvent.Yawn);
    }

    [Fact]
    public void Jump_to_nap_fires_only_nap()
    {
        var l = new IdleLadder();
        l.Update(0, N, false);
        l.Update(300000, N, false).ShouldBe(LadderEvent.Nap);
        l.Update(310000, N, false).ShouldBe(LadderEvent.None);
    }

    [Fact]
    public void Blocked_sample_with_lower_idle_still_ends_the_stretch()
    {
        var l = new IdleLadder();
        l.Update(60000, N, false).ShouldBe(LadderEvent.Yawn);
        l.Update(100, N, true).ShouldBe(LadderEvent.None);
        l.Update(60000, N, false).ShouldBe(LadderEvent.Yawn);
    }
}
