using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class ConcealLatchTests
{
    [Fact]
    public void Panic_triggers_once_regardless_of_repeats_until_cleared()
    {
        var l = new ConcealLatch();
        l.ConcealAll(HideReason.Panic).ShouldBeTrue();
        l.IsPanicLatched.ShouldBeTrue();
        l.PanicTriggerCount.ShouldBe(1);
        l.ConcealAll(HideReason.Panic).ShouldBeFalse();
        l.PanicTriggerCount.ShouldBe(1);
        l.Clear();
        l.ConcealAll(HideReason.Panic);
        l.PanicTriggerCount.ShouldBe(1);
    }

    [Fact]
    public void UserHide_never_changes_the_panic_count()
    {
        var l = new ConcealLatch();
        l.ConcealAll(HideReason.UserHide);
        l.IsUserHidden.ShouldBeTrue();
        l.IsPanicLatched.ShouldBeFalse();
        l.PanicTriggerCount.ShouldBe(0);
    }

    [Fact]
    public void ShouldStartHidden_follows_either_flag_and_Clear_resets_both()
    {
        var l = new ConcealLatch();
        l.ShouldStartHidden.ShouldBeFalse();
        l.ConcealAll(HideReason.Panic);
        l.ShouldStartHidden.ShouldBeTrue();
        l.Clear();
        l.ShouldStartHidden.ShouldBeFalse();
        l.ConcealAll(HideReason.UserHide);
        l.ShouldStartHidden.ShouldBeTrue();
        l.Clear();
        l.IsUserHidden.ShouldBeFalse();
        l.ShouldStartHidden.ShouldBeFalse();
    }

    [Theory]
    [InlineData(HideReason.Fullscreen)]
    [InlineData(HideReason.None)]
    [InlineData(HideReason.Panic | HideReason.UserHide)]
    public void Other_reasons_are_rejected_so_fullscreen_cannot_become_global(HideReason r)
    {
        var l = new ConcealLatch();
        Should.Throw<ArgumentException>(() => l.ConcealAll(r));
        l.ShouldStartHidden.ShouldBeFalse();
    }
}
