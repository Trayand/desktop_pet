using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class ExpressionStateTests
{
    private static readonly Needs Calm = new(80, 80, 80);
    private static readonly ActivityProfile Normal = ActivityProfile.For(ActivityLevel.Normal);
    private static readonly ActivityProfile Calmer = ActivityProfile.For(ActivityLevel.Calm);

    private static ExpressionState On(int seed = 1)
    {
        var s = new ExpressionState(new Random(seed));
        s.SetEnabled(true);
        return s;
    }

    private static NeedsBias Raw() => NeedsBias.Neutral;

    private static LoadedPack Pack(string[] names, Dictionary<string, List<VariantDef>>? variants = null)
    {
        var anims = names.ToDictionary(n => n, n => new AnimationDef(n + ".png", 8));
        return new LoadedPack("dir", "p", new PackManifest(2, 64, 64, anims, Variants: variants), false, new Dictionary<string, int>());
    }

    private static void Run(ExpressionState s, Needs n, double seconds, bool away = false, double from = 0)
    {
        for (double t = 1; t <= seconds; t++) s.Step(n, away, TimeSpan.FromSeconds(from + t));
    }

    // ---- OFF equals Phase 8

    [Fact]
    public void Off_by_default_and_current_stays_neutral()
    {
        var s = new ExpressionState(new Random(1));
        s.Enabled.ShouldBeFalse();
        s.NotePetted(); s.NoteAnnoyed(); s.NoteEatCompleted(); s.NoteLanding(5000); s.NoteHeld(true, TimeSpan.FromSeconds(5));
        s.Step(new Needs(0, 0, 0), false, TimeSpan.FromSeconds(1));
        Run(s, new Needs(0, 0, 0), 30);
        s.Current.ShouldBe(Emotion.Neutral);
    }

    [Theory]
    [InlineData(ActivityLevel.Calm)]
    [InlineData(ActivityLevel.Normal)]
    [InlineData(ActivityLevel.Chaotic)]
    public void Off_bias_equals_phase8_activity_apply_field_for_field(ActivityLevel level)
    {
        var a = ActivityProfile.For(level);
        var raw = NeedsBias.From(new Needs(10, 20, 30), napping: false, foodAvailable: true, homeReachable: true);
        var s = new ExpressionState(new Random(1));
        s.Bias(raw, a).ShouldBe(a.Apply(raw));
        s.IdleScale(a).ShouldBe(a.IdleDurationScale);
    }

    [Fact]
    public void Off_resolve_returns_null_so_caller_uses_chains_for()
    {
        var s = new ExpressionState(new Random(1));
        var p = Pack(new[] { "idle", "walk", "held" });
        s.Resolve(p, "idle", TimeSpan.Zero, null).ShouldBeNull();
        s.UntilEmotionExpiry(TimeSpan.Zero).ShouldBeNull();
    }

    [Fact]
    public void Turning_off_resets_to_neutral_and_clears_picks()
    {
        var s = On();
        s.NoteAwayEntered(TimeSpan.Zero);
        s.NoteAwayExited(TimeSpan.FromMinutes(10));
        s.Step(new Needs(80, 80, 50), false, TimeSpan.FromMinutes(10));
        s.Current.ShouldBe(Emotion.Lonely);
        var p = Pack(new[] { "idle", "walk", "held" });
        s.Resolve(p, "idle", TimeSpan.Zero, null).ShouldNotBeNull();
        s.SetEnabled(false);
        s.Current.ShouldBe(Emotion.Neutral);
        s.Resolve(p, "idle", TimeSpan.Zero, null).ShouldBeNull();
        s.SetEnabled(true);
        s.Current.ShouldBe(Emotion.Neutral);
    }

    // ---- ON: emotions

    [Fact]
    public void Low_energy_for_15s_makes_sleepy_and_bias_composes_emotion_before_activity()
    {
        var s = On();
        Run(s, new Needs(80, 20, 80), 15);
        s.Current.ShouldBe(Emotion.Sleepy);
        var raw = Raw();
        s.Bias(raw, Calmer).ShouldBe(Calmer.Apply(EmotionBias.Apply(raw, Emotion.Sleepy)));
    }

    [Fact]
    public void Sad_idle_scale_is_activity_scale_times_one_point_five()
    {
        var s = On();
        Run(s, new Needs(80, 80, 20), 15);
        s.Current.ShouldBe(Emotion.Sad);
        s.IdleScale(Calmer).ShouldBe(Calmer.IdleDurationScale * 1.5, 1e-9);
    }

    [Fact]
    public void Lonely_after_ten_minutes_away_with_low_happiness_only()
    {
        var s = On();
        s.NoteAwayEntered(TimeSpan.Zero);
        s.NoteAwayExited(TimeSpan.FromMinutes(10));
        s.Step(new Needs(80, 80, 50), false, TimeSpan.FromMinutes(10) + TimeSpan.FromSeconds(1));
        s.Current.ShouldBe(Emotion.Lonely);

        var nine = On();
        nine.NoteAwayEntered(TimeSpan.Zero);
        nine.NoteAwayExited(TimeSpan.FromMinutes(9));
        nine.Step(new Needs(80, 80, 50), false, TimeSpan.FromMinutes(9) + TimeSpan.FromSeconds(1));
        nine.Current.ShouldNotBe(Emotion.Lonely);

        var happy = On();
        happy.NoteAwayEntered(TimeSpan.Zero);
        happy.NoteAwayExited(TimeSpan.FromMinutes(10));
        happy.Step(new Needs(80, 80, 80), false, TimeSpan.FromMinutes(10) + TimeSpan.FromSeconds(1));
        happy.Current.ShouldNotBe(Emotion.Lonely);
    }

    [Fact]
    public void Lonely_never_shows_while_away()
    {
        var s = On();
        s.NoteAwayEntered(TimeSpan.Zero);
        s.NoteAwayExited(TimeSpan.FromMinutes(10));
        s.Step(new Needs(80, 80, 50), true, TimeSpan.FromMinutes(10) + TimeSpan.FromSeconds(1));
        s.Current.ShouldNotBe(Emotion.Lonely);
    }

    [Fact]
    public void Petted_makes_happy_annoyed_makes_grumpy_over_a_mood()
    {
        var s = On();
        s.NotePetted();
        s.Step(Calm, false, TimeSpan.FromSeconds(1));
        s.Current.ShouldBe(Emotion.Happy);

        var g = On();
        Run(g, new Needs(80, 20, 80), 15);
        g.Current.ShouldBe(Emotion.Sleepy);
        g.NoteAnnoyed();
        g.Step(new Needs(80, 20, 80), false, TimeSpan.FromSeconds(16));
        g.Current.ShouldBe(Emotion.Grumpy);
    }

    [Fact]
    public void Held_long_and_hard_landing_make_scared_with_899_boundary()
    {
        var h = On();
        h.NoteHeld(true, TimeSpan.FromSeconds(1.6));
        h.Step(Calm, false, TimeSpan.FromSeconds(1));
        h.Current.ShouldBe(Emotion.Scared);

        var l = On();
        l.NoteLanding(900);
        l.Step(Calm, false, TimeSpan.FromSeconds(1));
        l.Current.ShouldBe(Emotion.Scared);

        var soft = On();
        soft.NoteLanding(899);
        soft.Step(Calm, false, TimeSpan.FromSeconds(1));
        soft.Current.ShouldNotBe(Emotion.Scared);
    }

    [Fact]
    public void Eat_and_play_make_excited_and_notes_are_one_shots()
    {
        var e = On();
        e.NoteEatCompleted();
        e.Step(Calm, false, TimeSpan.FromSeconds(1));
        e.Current.ShouldBe(Emotion.Excited);

        var p = On();
        p.NotePlayArrived();
        p.Step(Calm, false, TimeSpan.FromSeconds(1));
        p.Current.ShouldBe(Emotion.Excited);

        // consumed: the excited ttl (8 s) lapses and a second step does not re-trigger it
        p.Step(Calm, false, TimeSpan.FromSeconds(10));
        p.Current.ShouldNotBe(Emotion.Excited);
    }

    [Fact]
    public void Until_expiry_forwards_model_when_enabled()
    {
        var s = On();
        s.NoteLanding(900);
        s.Step(Calm, false, TimeSpan.FromSeconds(1));
        s.UntilEmotionExpiry(TimeSpan.FromSeconds(1)).ShouldBe(ExpressionTuning.ScaredTtl);
    }

    // ---- variants

    private static readonly Dictionary<string, List<VariantDef>> IdleVariants = new()
    {
        ["idle"] = new() { new("idle_a", "neutral", 1), new("idle_b", "neutral", 1) },
    };

    [Fact]
    public void Resolve_is_stable_for_one_anim_start_and_repicks_on_a_new_one()
    {
        var s = On(7);
        var p = Pack(new[] { "idle", "walk", "held", "idle_a", "idle_b" }, IdleVariants);
        var first = s.Resolve(p, "idle", TimeSpan.FromSeconds(1), null).ShouldNotBeNull();
        for (var i = 0; i < 50; i++) s.Resolve(p, "idle", TimeSpan.FromSeconds(1), null).ShouldBe(first);

        var prev = first;
        for (var i = 2; i < 30; i++)
        {
            var next = s.Resolve(p, "idle", TimeSpan.FromSeconds(i), null).ShouldNotBeNull();
            next.Animation.ShouldNotBe(prev.Animation); // two candidates: never repeat
            prev = next;
        }
    }

    [Fact]
    public void Resolve_skips_broken_variants_and_repicks_a_cached_one_that_broke()
    {
        var s = On(3);
        var p = Pack(new[] { "idle", "walk", "held", "idle_a", "idle_b" }, IdleVariants);
        var first = s.Resolve(p, "idle", TimeSpan.Zero, null).ShouldNotBeNull();
        var broken = new HashSet<string> { first.Animation };
        var again = s.Resolve(p, "idle", TimeSpan.Zero, broken).ShouldNotBeNull();
        again.Animation.ShouldNotBe(first.Animation);
    }

    [Fact]
    public void BaseFor_is_the_chains_for_result_of_the_producing_action_not_idle_frame0()
    {
        var s = On(1);
        var v = new Dictionary<string, List<VariantDef>> { ["run"] = new() { new("run_x", "neutral", 1) } };
        var p = Pack(new[] { "idle", "walk", "held", "run_x" }, v); // no "run": base chain is walk at 1.6x
        var chosen = s.Resolve(p, "run", TimeSpan.Zero, null).ShouldNotBeNull();
        chosen.Animation.ShouldBe("run_x");
        s.BaseFor(p, "run_x").ShouldBe(AnimationChains.For(p, "run"));
        s.BaseFor(p, "run_x").Animation.ShouldBe("walk");
        s.BaseFor(p, "unknown_anim").ShouldBe(AnimationChains.For(p, "idle"));
    }

    [Fact]
    public void Enabled_without_variants_equals_phase8_chain_for_v1_names()
    {
        var s = On();
        var p = Pack(new[] { "idle", "walk", "held", "sit", "run" });
        foreach (var n in new[] { "idle", "walk", "run", "sit", "sleep", "jump", "fall", "held", "happy" })
            s.Resolve(p, n, TimeSpan.Zero, null).ShouldBe(AnimationChains.For(p, n));
    }

    [Fact]
    public void New_expressive_names_fall_back_through_the_closed_chain()
    {
        var s = On();
        var p = Pack(new[] { "idle", "walk", "held", "jump", "fall" });
        s.Resolve(p, "jump_ant", TimeSpan.Zero, null).ShouldBe(new AnimationChoice("jump", 1.0, HoldKind.FirstFrame));
        s.Resolve(p, "thrown", TimeSpan.Zero, null).ShouldBe(AnimationChains.For(p, "fall"));
        s.Resolve(p, "land", TimeSpan.Zero, null).ShouldBe(AnimationChains.For(p, "idle"));
        s.Resolve(p, "land_hard", TimeSpan.Zero, null).ShouldNotBeNull();
    }

    // ---- Phase 10 (D-19): NoteDodged / NoteReaction

    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void NoteDodged_makes_Excited_for_ExcitedTtl_and_is_a_one_shot()
    {
        var s = On();
        s.NoteDodged();
        s.Step(Calm, false, S(1));
        s.Current.ShouldBe(Emotion.Excited);
        s.Step(Calm, false, S(1) + ExpressionTuning.ExcitedTtl - S(0.5));
        s.Current.ShouldBe(Emotion.Excited);
        s.Step(Calm, false, S(1) + ExpressionTuning.ExcitedTtl);
        s.Current.ShouldBe(Emotion.Neutral);
        s.Step(Calm, false, S(30));
        s.Current.ShouldBe(Emotion.Neutral);
    }

    [Theory]
    [InlineData(ReactionKind.MorningGreeting, Emotion.Happy)]
    [InlineData(ReactionKind.WindowBurst, Emotion.Curious)]
    [InlineData(ReactionKind.WindowClosed, Emotion.Curious)]
    [InlineData(ReactionKind.NightGreeting, Emotion.Sleepy)]
    [InlineData(ReactionKind.LowBattery, Emotion.Sad)]
    public void NoteReaction_maps_each_kind_to_its_mood(ReactionKind kind, Emotion expected)
    {
        var s = On();
        s.NoteReaction(kind);
        s.Step(Calm, false, S(1));
        s.Current.ShouldBe(expected);
    }

    [Theory]
    [InlineData(ReactionKind.NightGreeting, Emotion.Sleepy)]
    [InlineData(ReactionKind.LowBattery, Emotion.Sad)]
    public void Timed_reaction_moods_last_about_8_seconds_and_are_consumed_once(ReactionKind kind, Emotion mood)
    {
        var s = On();
        s.NoteReaction(kind);
        s.Step(Calm, false, S(1));
        s.Step(Calm, false, S(8));
        s.Current.ShouldBe(mood);
        s.Step(Calm, false, S(9));
        s.Current.ShouldBe(Emotion.Neutral);
        s.Step(Calm, false, S(10));
        s.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Disabled_dodge_and_reactions_are_no_ops_and_do_not_replay_when_enabled()
    {
        var s = new ExpressionState(new Random(1));
        s.NoteDodged();
        foreach (var k in Enum.GetValues<ReactionKind>()) s.NoteReaction(k);
        s.Step(Calm, false, S(1));
        s.Current.ShouldBe(Emotion.Neutral);
        s.Bias(Raw(), Normal).ShouldBe(Normal.Apply(Raw()));
        s.IdleScale(Normal).ShouldBe(Normal.IdleDurationScale);
        s.SetEnabled(true);
        s.Step(Calm, false, S(2));
        s.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void SetEnabled_false_clears_a_pending_reaction()
    {
        var s = On();
        s.NoteReaction(ReactionKind.LowBattery);
        s.NoteDodged();
        s.SetEnabled(false);
        s.SetEnabled(true);
        s.Step(Calm, false, S(1));
        s.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void EmotionInputs_constructor_parameters_are_unchanged_from_phase9()
    {
        var names = typeof(EmotionInputs).GetConstructors().Single(c => c.GetParameters().Length > 1)
            .GetParameters().Select(p => p.Name).ToArray();
        names.ShouldBe(new[]
        {
            "Needs", "IsAway", "AwayLong", "Held", "HeldFor", "LandingImpactArt", "AnnoyedNow", "PettedRecently",
            "ChaseActive", "CursorNear", "CursorNearFor", "PlayArrived", "EatCompleted", "ThrownLanded",
        });
    }

    [Fact]
    public void Resolve_cache_does_not_leak_across_packs()
    {
        var s = On(1);
        var a = Pack(new[] { "idle", "walk", "held", "idle_a", "idle_b" }, IdleVariants);
        var b = Pack(new[] { "idle", "walk", "held" });
        s.Resolve(a, "idle", TimeSpan.Zero, null).ShouldNotBeNull();
        s.Resolve(b, "idle", TimeSpan.Zero, null).ShouldBe(AnimationChains.For(b, "idle"));
    }

    [Fact]
    public void NoteMood_is_noop_while_disabled_and_shows_while_enabled()
    {
        var off = new ExpressionState(new Random(1));
        off.NoteMood(Emotion.Excited, T0, TimeSpan.FromSeconds(6));
        off.Step(Calm, false, T0);
        off.Current.ShouldBe(Emotion.Neutral);

        var s = On();
        s.NoteMood(Emotion.Excited, T0, TimeSpan.FromSeconds(6));
        s.Step(Calm, false, T0);
        s.Current.ShouldBe(Emotion.Excited);
        s.ClearMood(Emotion.Excited);
        s.Step(Calm, false, T0 + TimeSpan.FromSeconds(1));
        s.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void SetEnabled_false_drops_timed_moods()
    {
        var s = On();
        s.NoteMood(Emotion.Curious, T0, TimeSpan.FromSeconds(15));
        s.SetEnabled(false);
        s.SetEnabled(true);
        s.Step(Calm, false, T0);
        s.Current.ShouldBe(Emotion.Neutral);
    }

    private static readonly TimeSpan T0 = TimeSpan.FromSeconds(100);
}
