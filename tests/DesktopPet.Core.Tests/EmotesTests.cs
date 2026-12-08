using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class EmotesTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Picker_states()
    {
        EmotePicker.State(new Needs(30, 80, 80), false, false).ShouldBe(Emote.Hungry);
        EmotePicker.State(new Needs(30, 80, 80), true, false).ShouldBe(Emote.Zz);
        EmotePicker.State(new Needs(30, 80, 80), false, true).ShouldBe(Emote.Zz);
        EmotePicker.State(new Needs(80, 80, 80), false, false).ShouldBe(Emote.None);
    }

    [Fact]
    public void Transient_expires_to_state()
    {
        var e = new EmoteState();
        e.SetState(Emote.Hungry);
        e.Show(Emote.Exclaim, S(0), S(1.5));
        e.Current(S(1.4)).ShouldBe(Emote.Exclaim);
        e.UntilExpiry(S(1)).ShouldBe(S(0.5));
        e.Current(S(1.5)).ShouldBe(Emote.Hungry);
        e.UntilExpiry(S(1.5)).ShouldBeNull();
    }

    [Fact]
    public void Heart_does_not_replace_exclaim()
    {
        var e = new EmoteState();
        e.Show(Emote.Exclaim, S(0), S(1.5));
        e.Show(Emote.Heart, S(0.5), S(1.5));
        e.Current(S(0.6)).ShouldBe(Emote.Exclaim);
    }

    [Fact]
    public void Heart_replaces_zz()
    {
        var e = new EmoteState();
        e.SetState(Emote.Zz);
        e.Show(Emote.Heart, S(0), S(2));
        e.Current(S(1)).ShouldBe(Emote.Heart);
        e.Current(S(2)).ShouldBe(Emote.Zz);
    }

    [Fact]
    public void State_persists()
    {
        var e = new EmoteState();
        e.SetState(Emote.Zz);
        e.Current(S(1000)).ShouldBe(Emote.Zz);
        e.SetState(Emote.None);
        e.Current(S(1001)).ShouldBe(Emote.None);
    }

    [Fact]
    public void Limiter_routine_interval()
    {
        var l = new BubbleLimiter();
        l.TryShow(BubbleKey.Hi, S(0), false, false).ShouldBeTrue();
        l.TryShow(BubbleKey.Yum, S(10), false, false).ShouldBeFalse();
        l.TryShow(BubbleKey.Yum, S(20), false, false).ShouldBeTrue();
    }

    [Fact]
    public void Limiter_critical_replaces_and_bypasses()
    {
        var l = new BubbleLimiter();
        l.TryShow(BubbleKey.Hi, S(0), false, false).ShouldBeTrue();
        l.TryShow(BubbleKey.Bye, S(1), true, false).ShouldBeTrue();
        l.Active(S(1.5)).ShouldBe(BubbleKey.Bye);
    }

    [Fact]
    public void Limiter_blocked()
    {
        var l = new BubbleLimiter();
        l.TryShow(BubbleKey.Hi, S(0), false, true).ShouldBeFalse();
        l.TryShow(BubbleKey.WelcomeBack, S(0), true, true).ShouldBeTrue();
    }

    [Fact]
    public void Limiter_active_until_release_or_expiry()
    {
        var l = new BubbleLimiter();
        l.TryShow(BubbleKey.Hi, S(0), false, false);
        l.Active(S(2.9)).ShouldBe(BubbleKey.Hi);
        l.Active(S(3)).ShouldBeNull();
        l.TryShow(BubbleKey.Yum, S(30), false, false);
        l.Release();
        l.Active(S(31)).ShouldBeNull();
    }
}
