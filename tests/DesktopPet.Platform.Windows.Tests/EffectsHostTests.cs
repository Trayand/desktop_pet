using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class EffectsHostTests
{
    private static readonly PxRect Pet = new(500, 500, 628, 628);
    private static readonly PxRect Work = new(0, 0, 1920, 1040);
    private static readonly TimeSpan T0 = TimeSpan.FromSeconds(100);

    private static FrameBuffer Frame()
    {
        const int s = 64;
        return new FrameBuffer { Width = s, Height = s, Bgra = new byte[s * s * 4], OpaqueBounds = new PxRect(0, s / 2, s / 2, s) };
    }

    [Fact]
    public void ApplyEmote_NoEmote_ReturnsSameInstance()
    {
        using var h = new EffectsHost();
        var f = Frame();
        h.ApplyEmote(f, T0).ShouldBeSameAs(f);
    }

    [Fact]
    public void ShowEmote_CompositesCachedAndVersionChangesOncePerChange()
    {
        using var h = new EffectsHost();
        var f = Frame();
        var v0 = h.EmoteVersion;
        h.ShowEmote(Emote.Heart, T0, TimeSpan.FromSeconds(1.5));
        var a = h.ApplyEmote(f, T0);
        var b = h.ApplyEmote(f, T0 + TimeSpan.FromSeconds(0.5));
        a.ShouldNotBeSameAs(f);
        b.ShouldBeSameAs(a);
        h.EmoteVersion.ShouldBe(v0 + 1);
        h.Tick(T0 + TimeSpan.FromSeconds(2));
        h.Tick(T0 + TimeSpan.FromSeconds(3));
        h.EmoteVersion.ShouldBe(v0 + 2);
        h.ApplyEmote(f, T0 + TimeSpan.FromSeconds(3)).ShouldBeSameAs(f);
    }

    [Fact]
    public void StateEmote_PersistsAndExclaimTakesPriority()
    {
        using var h = new EffectsHost();
        var f = Frame();
        h.SetStateEmote(Emote.Zz);
        var zz = h.ApplyEmote(f, T0);
        zz.ShouldNotBeSameAs(f);
        h.ShowEmote(Emote.Exclaim, T0, TimeSpan.FromSeconds(1));
        var ex = h.ApplyEmote(f, T0);
        ex.ShouldNotBeSameAs(zz);
        h.ApplyEmote(f, T0 + TimeSpan.FromSeconds(2)).ShouldBeSameAs(zz);
    }

    [Fact]
    public void TryBubble_RateLimitsRoutine()
    {
        using var h = new EffectsHost();
        h.TryBubble(BubbleKey.Hi, T0, false, false, Pet, Work).ShouldBeTrue();
        h.HasBubbleWindow.ShouldBeTrue();
        h.TryBubble(BubbleKey.Hi, T0 + TimeSpan.FromSeconds(5), false, false, Pet, Work).ShouldBeFalse();
        h.TryBubble(BubbleKey.Hi, T0 + TimeSpan.FromSeconds(20), false, false, Pet, Work).ShouldBeTrue();
    }

    [Fact]
    public void TryBubble_BlockedRefusesRoutine_CriticalReplaces()
    {
        using var h = new EffectsHost();
        h.TryBubble(BubbleKey.Hi, T0, false, true, Pet, Work).ShouldBeFalse();
        h.HasBubbleWindow.ShouldBeFalse();
        h.TryBubble(BubbleKey.Hi, T0, false, false, Pet, Work).ShouldBeTrue();
        h.TryBubble(BubbleKey.WelcomeBack, T0 + TimeSpan.FromSeconds(1), true, false, Pet, Work).ShouldBeTrue();
        h.HasBubbleWindow.ShouldBeTrue();
        h.UntilNextExpiry(T0 + TimeSpan.FromSeconds(1)).ShouldNotBeNull();
    }

    [Fact]
    public void Tick_ExpiresRoutineWindow()
    {
        using var h = new EffectsHost();
        h.TryBubble(BubbleKey.Hi, T0, false, false, Pet, Work);
        h.Tick(T0 + TimeSpan.FromSeconds(2));
        h.HasBubbleWindow.ShouldBeTrue();
        h.Tick(T0 + TimeSpan.FromSeconds(3));
        h.HasBubbleWindow.ShouldBeFalse();
    }

    [Fact]
    public void Reposition_WithAndWithoutWindow_DoesNotThrow()
    {
        using var h = new EffectsHost();
        Should.NotThrow(() => h.Reposition(Pet, Work));
        h.TryBubble(BubbleKey.Hi, T0, false, false, Pet, Work);
        Should.NotThrow(() => h.Reposition(new PxRect(700, 600, 828, 728), Work));
        h.HasBubbleWindow.ShouldBeTrue();
    }

    [Fact]
    public void HideAll_DisposesWindowAndClearsTransientKeepsState()
    {
        using var h = new EffectsHost();
        var f = Frame();
        h.SetStateEmote(Emote.Zz);
        h.ShowEmote(Emote.Heart, T0, TimeSpan.FromSeconds(10));
        h.TryBubble(BubbleKey.Hi, T0, false, false, Pet, Work);
        var heart = h.ApplyEmote(f, T0);
        h.HideAll();
        h.HasBubbleWindow.ShouldBeFalse();
        var after = h.ApplyEmote(f, T0);
        after.ShouldNotBeSameAs(f);
        after.ShouldNotBeSameAs(heart);
    }

    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void QuitPrompt_ShowsInteractive_SecondRefused()
    {
        using var h = new EffectsHost();
        h.ShowQuitPrompt(T0, Pet, Work, () => { }, () => { }).ShouldBeTrue();
        h.QuitPromptActive.ShouldBeTrue();
        h.ShowQuitPrompt(T0, Pet, Work, () => { }, () => { }).ShouldBeFalse();
        h.TryBubble(BubbleKey.Hi, T0 + S(30), false, false, Pet, Work).ShouldBeFalse();
    }

    [Fact]
    public void QuitPrompt_ByeAndStay_FireOnceAndClose()
    {
        using var h = new EffectsHost();
        int bye = 0, stay = 0;
        h.ShowQuitPrompt(T0, Pet, Work, () => bye++, () => stay++);
        h.SimulateChoice(QuitChoice.Bye);
        h.SimulateChoice(QuitChoice.Bye);
        (bye, stay).ShouldBe((1, 0));
        h.QuitPromptActive.ShouldBeFalse();
        h.ShowQuitPrompt(T0 + S(1), Pet, Work, () => bye++, () => stay++);
        h.SimulateChoice(QuitChoice.Stay);
        (bye, stay).ShouldBe((1, 1));
        h.QuitPromptActive.ShouldBeFalse();
    }

    [Fact]
    public void QuitPrompt_TimeoutMeansStay()
    {
        using var h = new EffectsHost();
        int bye = 0, stay = 0;
        h.ShowQuitPrompt(T0, Pet, Work, () => bye++, () => stay++);
        h.UntilNextExpiry(T0).ShouldBe(S(8));
        h.Tick(T0 + S(7.9));
        h.QuitPromptActive.ShouldBeTrue();
        h.Tick(T0 + S(8));
        h.Tick(T0 + S(9));
        (bye, stay).ShouldBe((0, 1));
        h.QuitPromptActive.ShouldBeFalse();
    }

    [Fact]
    public void QuitPrompt_ReplacesRoutineBubble()
    {
        using var h = new EffectsHost();
        h.TryBubble(BubbleKey.Hi, T0, false, false, Pet, Work);
        h.ShowQuitPrompt(T0 + S(1), Pet, Work, () => { }, () => { }).ShouldBeTrue();
        h.HasBubbleWindow.ShouldBeFalse();
        h.QuitPromptActive.ShouldBeTrue();
    }

    [Fact]
    public void QuitPrompt_HideAllAborts_DisposeDoesNot()
    {
        int bye = 0, stay = 0, aborted = 0;
        using (var h = new EffectsHost())
        {
            h.ShowQuitPrompt(T0, Pet, Work, () => bye++, () => stay++, () => aborted++);
            h.HideAll();
            h.HideAll();
            (bye, stay, aborted).ShouldBe((0, 0, 1));
            h.QuitPromptActive.ShouldBeFalse();
        }
        var h2 = new EffectsHost();
        h2.ShowQuitPrompt(T0, Pet, Work, () => bye++, () => stay++, () => aborted++);
        h2.Dispose();
        (bye, stay, aborted).ShouldBe((0, 0, 1));
    }

    [Fact]
    public void QuitPrompt_CallbackExceptionsAreSwallowed()
    {
        using var h = new EffectsHost();
        h.ShowQuitPrompt(T0, Pet, Work, () => throw new InvalidOperationException(), () => throw new InvalidOperationException());
        Should.NotThrow(() => h.SimulateChoice(QuitChoice.Bye));
        h.ShowQuitPrompt(T0, Pet, Work, () => { }, () => throw new InvalidOperationException());
        Should.NotThrow(() => h.Tick(T0 + S(8)));
        h.QuitPromptActive.ShouldBeFalse();
    }

    [Fact]
    public void UntilNextExpiry_ReturnsSmallestOrNull()
    {
        using var h = new EffectsHost();
        h.UntilNextExpiry(T0).ShouldBeNull();
        h.ShowEmote(Emote.Heart, T0, TimeSpan.FromSeconds(1.5));
        h.TryBubble(BubbleKey.Hi, T0, false, false, Pet, Work);
        h.UntilNextExpiry(T0).ShouldBe(TimeSpan.FromSeconds(1.5));
    }

    [Fact]
    public void QuitPrompt_SilentHideAll_FiresNothingAndAllowsReopen()
    {
        int bye = 0, stay = 0, aborted = 0;
        using var h = new EffectsHost();
        h.ShowQuitPrompt(T0, Pet, Work, () => bye++, () => stay++, () => aborted++);
        h.HideAll(true);
        (bye, stay, aborted).ShouldBe((0, 0, 0));
        h.QuitPromptActive.ShouldBeFalse();
        h.ShowQuitPrompt(T0, Pet, Work, () => bye++, () => stay++, () => aborted++).ShouldBeTrue();
        h.HideAll(true);
        (bye, stay, aborted).ShouldBe((0, 0, 0));
    }

    [Fact]
    public void SilentHideAll_WithoutPrompt_AndTwice_DoesNotThrow()
    {
        using var h = new EffectsHost();
        Should.NotThrow(() => { h.HideAll(true); h.HideAll(true); });
        h.QuitPromptActive.ShouldBeFalse();
    }

    [Fact]
    public void SilentHideAll_PendingCallbacksNeverFireLater()
    {
        int bye = 0, stay = 0, aborted = 0;
        using var h = new EffectsHost();
        h.ShowQuitPrompt(T0, Pet, Work, () => bye++, () => stay++, () => aborted++);
        h.HideAll(true);
        h.Tick(T0 + S(30));
        h.Tick(T0 + S(31));
        (bye, stay, aborted).ShouldBe((0, 0, 0));
    }
}
