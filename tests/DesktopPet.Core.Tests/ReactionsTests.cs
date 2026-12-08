using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class ReactionsTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Three_clicks_are_pets_fourth_is_annoyed()
    {
        var c = new ClickReactions();
        c.OnPlainClick(S(0)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(S(0.5)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(S(1)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(S(1.5)).ShouldBe(ClickOutcome.Annoyed);
    }

    [Fact]
    public void Slow_clicks_never_annoy()
    {
        var c = new ClickReactions();
        for (var i = 0; i < 20; i++) c.OnPlainClick(S(i * 1.5)).ShouldBe(ClickOutcome.Pet);
    }

    [Fact]
    public void Cooldown_then_new_burst()
    {
        var c = new ClickReactions();
        for (var i = 0; i < 3; i++) c.OnPlainClick(S(i * 0.2));
        c.OnPlainClick(S(0.6)).ShouldBe(ClickOutcome.Annoyed);
        for (var i = 0; i < 6; i++) c.OnPlainClick(S(1 + i * 0.2)).ShouldBe(ClickOutcome.Pet);
        for (var i = 0; i < 3; i++) c.OnPlainClick(S(11 + i * 0.2)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(S(11.6)).ShouldBe(ClickOutcome.Annoyed);
    }

    [Fact]
    public void Hover_cooldown()
    {
        var h = new HoverReaction();
        h.OnEnter(S(0), false).ShouldBeTrue();
        h.OnLeave();
        h.OnEnter(S(29), false).ShouldBeFalse();
        h.OnLeave();
        h.OnEnter(S(30), false).ShouldBeTrue();
    }

    [Fact]
    public void Hover_blocked_does_not_start_cooldown()
    {
        var h = new HoverReaction();
        h.OnEnter(S(0), true).ShouldBeFalse();
        h.OnLeave();
        h.OnEnter(S(1), false).ShouldBeTrue();
    }

    [Fact]
    public void Hover_without_leave_is_false()
    {
        var h = new HoverReaction();
        h.OnEnter(S(0), false).ShouldBeTrue();
        h.OnEnter(S(100), false).ShouldBeFalse();
        h.OnLeave();
        h.OnEnter(S(101), false).ShouldBeTrue();
    }

    [Fact]
    public void Shake_alternates_and_ends()
    {
        ShakeOffset.OffsetPx(S(0.01), 2).ShouldBe(6);
        ShakeOffset.OffsetPx(S(1.0 / 24 + 0.01), 2).ShouldBe(-6);
        ShakeOffset.OffsetPx(S(2.0 / 24 + 0.01), 2).ShouldBe(6);
        ShakeOffset.OffsetPx(S(1), 2).ShouldBe(0);
        ShakeOffset.OffsetPx(S(5), 2).ShouldBe(0);
    }

    [Fact]
    public void Reset_clears_state()
    {
        var c = new ClickReactions();
        for (var i = 0; i < 4; i++) c.OnPlainClick(S(i * 0.1));
        c.Reset();
        c.OnPlainClick(S(1)).ShouldBe(ClickOutcome.Pet);
        var h = new HoverReaction();
        h.OnEnter(S(0), false);
        h.Reset();
        h.OnEnter(S(1), false).ShouldBeTrue();
    }
}
