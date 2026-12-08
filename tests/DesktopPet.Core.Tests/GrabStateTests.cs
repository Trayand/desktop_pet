using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class GrabStateTests
{
    private static TimeSpan S(double v) => TimeSpan.FromSeconds(v);

    [Theory]
    [InlineData(0.0, "grabbed")]
    [InlineData(0.599, "grabbed")]
    [InlineData(0.6, "dangling")]
    [InlineData(5.0, "dangling")]
    public void Action_without_burst(double held, string expected) => GrabState.Action(S(held), false).ShouldBe(expected);

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(2.0)]
    public void Burst_always_wins(double held) => GrabState.Action(S(held), true).ShouldBe("struggle");

    [Fact]
    public void UntilGrabbedEnds_counts_down_then_null()
    {
        GrabState.UntilGrabbedEnds(S(0)).ShouldBe(S(0.6));
        GrabState.UntilGrabbedEnds(S(0.5))!.Value.TotalSeconds.ShouldBe(0.1, 1e-4);
        GrabState.UntilGrabbedEnds(S(0.6)).ShouldBeNull();
        GrabState.UntilGrabbedEnds(S(3)).ShouldBeNull();
    }

    [Fact]
    public void Sweep_16ms_sequence_is_grabbed_dangling_then_alternates_never_early_struggle()
    {
        var sched = new StruggleSchedule(new Random(7));
        var seen = new List<string>();
        for (int ms = 0; ms <= 8000; ms += 16)
        {
            var t = TimeSpan.FromMilliseconds(ms);
            sched.Update(t);
            var a = GrabState.Action(t, sched.BurstActive);
            if (a == "struggle") t.TotalSeconds.ShouldBeGreaterThanOrEqualTo(StruggleSchedule.OnsetMinS);
            if (seen.Count == 0 || seen[^1] != a) seen.Add(a);
        }
        seen[0].ShouldBe("grabbed");
        seen[1].ShouldBe("dangling");
        for (int i = 2; i < seen.Count; i++) seen[i].ShouldBe(i % 2 == 0 ? "struggle" : "dangling");
        seen.ShouldContain("struggle");
        seen.ShouldAllBe(x => x == "grabbed" || x == "dangling" || x == "struggle");
    }

    // ---- ExpressionState.ResolveHeld

    private static readonly Needs Calm = new(80, 80, 80);

    private static LoadedPack Pack()
    {
        var names = new[] { "idle", "held", "dn", "ds" };
        var anims = names.ToDictionary(n => n, n => new AnimationDef(n + ".png", 8));
        var variants = new Dictionary<string, List<VariantDef>>
        {
            ["dangling"] = new() { new VariantDef("dn", "neutral"), new VariantDef("ds", "scared") },
        };
        return new LoadedPack("dir", "p", new PackManifest(2, 64, 64, anims, Variants: variants), false, new Dictionary<string, int>());
    }

    [Fact]
    public void ResolveHeld_is_stable_and_disabled_returns_null()
    {
        var pack = Pack();
        new ExpressionState(new Random(1)).ResolveHeld(pack, "dangling", S(1), null).ShouldBeNull();
        var s = new ExpressionState(new Random(1));
        s.SetEnabled(true);
        var a = s.ResolveHeld(pack, "dangling", S(1), null);
        a!.Value.Animation.ShouldBe("dn");
        for (int i = 0; i < 20; i++) s.ResolveHeld(pack, "dangling", S(1), null).ShouldBe(a);
    }

    [Fact]
    public void Scared_mid_hold_repicks_at_once_and_keeps_the_pick()
    {
        var pack = Pack();
        var s = new ExpressionState(new Random(1));
        s.SetEnabled(true);
        s.ResolveHeld(pack, "dangling", S(1), null)!.Value.Animation.ShouldBe("dn");
        s.NoteHeld(true, S(1.6));
        s.Step(Calm, false, S(2));
        s.Current.ShouldBe(Emotion.Scared);
        s.ResolveHeld(pack, "dangling", S(1), null)!.Value.Animation.ShouldBe("ds");
        s.ResolveHeld(pack, "dangling", S(1), null)!.Value.Animation.ShouldBe("ds");
        // a new hold starts fresh
        s.ResolveHeld(pack, "dangling", S(50), null)!.Value.Animation.ShouldBe("ds");
    }

    [Fact]
    public void Non_scared_mood_change_waits_for_next_hold()
    {
        var pack = Pack();
        var s = new ExpressionState(new Random(1));
        s.SetEnabled(true);
        s.ResolveHeld(pack, "dangling", S(1), null)!.Value.Animation.ShouldBe("dn");
        s.NotePetted();
        s.Step(Calm, false, S(2));
        s.Current.ShouldNotBe(Emotion.Scared);
        s.ResolveHeld(pack, "dangling", S(1), null)!.Value.Animation.ShouldBe("dn");
    }

    [Fact]
    public void ResolveHeld_falls_back_to_held_first_frame_closed_set()
    {
        var anims = new[] { "idle", "held" }.ToDictionary(n => n, n => new AnimationDef(n + ".png", 8));
        var pack = new LoadedPack("dir", "p", new PackManifest(2, 64, 64, anims), false, new Dictionary<string, int>());
        var s = new ExpressionState(new Random(1));
        s.SetEnabled(true);
        var c = s.ResolveHeld(pack, "grabbed", S(1), null)!.Value;
        (c.Animation, c.Hold).ShouldBe(("held", HoldKind.FirstFrame));
    }
}
