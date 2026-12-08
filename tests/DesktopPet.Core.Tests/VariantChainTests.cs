using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class VariantChainTests
{
    private static LoadedPack Pack(string[] names, Dictionary<string, List<VariantDef>>? variants = null)
    {
        var anims = names.ToDictionary(n => n, n => new AnimationDef(n + ".png", 8));
        return new LoadedPack("dir", "p", new PackManifest(2, 64, 64, anims, Variants: variants), false, new Dictionary<string, int>());
    }

    private static VariantPicker Picker(int seed = 1) => new(new Random(seed));

    private static readonly string[] Phase8 =
        { "idle", "walk", "held", "run", "sit", "sleep", "jump", "climb", "fall", "struggle", "happy", "annoyed", "nap", "eat" };

    private static readonly string[] NewNames =
        { "grabbed", "dangling", "thrown", "turn", "fidget_look", "fidget_yawn", "fidget_stretch", "fidget_tail", "land", "land_hard", "jump_ant" };

    [Fact]
    public void Emotion_then_neutral_variant()
    {
        var v = new Dictionary<string, List<VariantDef>>
        {
            ["idle"] = new() { new("idle_sad", "sad", 3), new("idle_a", "neutral", 1) },
        };
        var p = Pack(new[] { "idle", "walk", "held", "idle_sad", "idle_a" }, v);
        ForAction(p, "idle", Emotion.Sad).Animation.ShouldBe("idle_sad");
        ForAction(p, "idle", Emotion.Happy).Animation.ShouldBe("idle_a");
        ForAction(p, "idle", Emotion.Neutral).Animation.ShouldBe("idle_a");
    }

    private static AnimationChoice ForAction(LoadedPack p, string a, Emotion e, VariantPicker? picker = null, IReadOnlySet<string>? broken = null)
        => AnimationChains.ForAction(p, a, e, picker ?? Picker(), broken).ShouldNotBeNull();

    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    [InlineData("c")]
    public void No_variants_equals_v1_for_phase8_names(string shape)
    {
        string[] names = shape switch
        {
            "a" => new[] { "idle", "walk", "held" },
            "b" => new[] { "idle", "walk", "held", "run" },
            _ => new[] { "idle", "walk", "held", "sit", "sleep", "nap", "eat", "happy", "annoyed", "jump", "climb", "fall", "struggle" },
        };
        var p = Pack(names);
        foreach (var n in Phase8)
            AnimationChains.ForAction(p, n, Emotion.Neutral, Picker()).ShouldBe(AnimationChains.For(p, n));
    }

    [Fact]
    public void No_art_new_names_are_noop()
    {
        var p = Pack(new[] { "idle", "walk", "held" });
        foreach (var n in new[] { "turn", "fidget_look", "fidget_yawn", "fidget_stretch", "fidget_tail", "jump_ant" })
            AnimationChains.ForAction(p, n, Emotion.Neutral, Picker()).ShouldBeNull();
    }

    [Theory]
    [InlineData("grabbed")]
    [InlineData("dangling")]
    [InlineData("thrown")]
    [InlineData("turn")]
    [InlineData("fidget_look")]
    [InlineData("fidget_yawn")]
    [InlineData("fidget_stretch")]
    [InlineData("fidget_tail")]
    [InlineData("land")]
    [InlineData("land_hard")]
    [InlineData("jump_ant")]
    public void Declared_new_strip_is_selected_not_shadowed(string action)
    {
        var p = Pack(new[] { "idle", "walk", "held", "fall", action });
        AnimationChains.ForAction(p, action, Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice(action, 1.0, HoldKind.None));
    }

    [Fact]
    public void Undeclared_new_names_use_closed_set_fallbacks()
    {
        var shape = Pack(new[] { "idle", "walk", "held" });
        var ff = HoldKind.FirstFrame;
        AnimationChains.ForAction(shape, "land", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.None));
        AnimationChains.ForAction(shape, "land_hard", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.None));
        AnimationChains.ForAction(shape, "thrown", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("held", 1.0, ff));
        AnimationChains.ForAction(shape, "grabbed", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("held", 1.0, ff));
        AnimationChains.ForAction(shape, "dangling", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("held", 1.0, ff));

        var idleOnly = Pack(new[] { "idle" });
        AnimationChains.ForAction(idleOnly, "thrown", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("idle", 1.0, ff));
        AnimationChains.ForAction(idleOnly, "grabbed", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("idle", 1.0, ff));

        var withFall = Pack(new[] { "idle", "held", "fall" });
        AnimationChains.ForAction(withFall, "thrown", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("fall", 1.0, HoldKind.None));

        var withJump = Pack(new[] { "idle", "held", "jump" });
        AnimationChains.ForAction(withJump, "jump_ant", Emotion.Neutral, Picker()).ShouldBe(new AnimationChoice("jump", 1.0, ff));
    }

    [Fact]
    public void Base_name_rule_skipped_for_phase8_names_and_golden_still_holds()
    {
        var v = new Dictionary<string, List<VariantDef>> { ["idle"] = new() { new("idle_a", "neutral", 1) } };
        var p = Pack(new[] { "idle", "walk", "held", "run", "sit", "sleep", "jump", "struggle", "idle_a" }, v);
        foreach (var n in new[] { "run", "sit", "sleep", "jump", "struggle" })
            AnimationChains.ForAction(p, n, Emotion.Happy, Picker()).ShouldBe(AnimationChains.For(p, n));
        ForAction(p, "idle", Emotion.Happy).Animation.ShouldBe("idle_a");
    }

    [Fact]
    public void Broken_variant_falls_back_to_neutral_then_base()
    {
        var v = new Dictionary<string, List<VariantDef>>
        {
            ["idle"] = new() { new("idle_sad", "sad", 3), new("idle_a", "neutral", 1) },
        };
        var p = Pack(new[] { "idle", "walk", "held", "idle_sad", "idle_a" }, v);
        ForAction(p, "idle", Emotion.Sad, broken: new HashSet<string> { "idle_sad" }).Animation.ShouldBe("idle_a");

        var onlySad = new Dictionary<string, List<VariantDef>> { ["idle"] = new() { new("idle_sad", "sad", 1) } };
        var p2 = Pack(new[] { "idle", "walk", "held", "idle_sad" }, onlySad);
        AnimationChains.ForAction(p2, "idle", Emotion.Sad, Picker(), new HashSet<string> { "idle_sad" })
            .ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.None));

        // base for walk (v1 result), never idle FirstFrame unless For says so
        var wv = new Dictionary<string, List<VariantDef>> { ["walk"] = new() { new("walk_x", "neutral", 1) } };
        var p3 = Pack(new[] { "idle", "walk", "held", "walk_x" }, wv);
        AnimationChains.ForAction(p3, "walk", Emotion.Neutral, Picker(), new HashSet<string> { "walk_x" })
            .ShouldBe(new AnimationChoice("walk", 1.0, HoldKind.None));
    }

    [Fact]
    public void Unknown_action_returns_null()
    {
        var p = Pack(new[] { "idle", "walk", "held" });
        AnimationChains.ForAction(p, "dance", Emotion.Neutral, Picker()).ShouldBeNull();
        AnimationChains.ForAction(p, "", Emotion.Neutral, Picker()).ShouldBeNull();
    }

    [Fact]
    public void Variants_are_real_animations_and_do_not_repeat()
    {
        var v = new Dictionary<string, List<VariantDef>>
        {
            ["idle"] = new() { new("idle_a", "neutral", 1), new("idle_b", "neutral", 1) },
        };
        var p = Pack(new[] { "idle", "walk", "held", "idle_a", "idle_b" }, v);
        var picker = Picker(11);
        string? prev = null;
        for (int i = 0; i < 100; i++)
        {
            var c = AnimationChains.ForAction(p, "idle", Emotion.Neutral, picker).ShouldNotBeNull();
            c.Hold.ShouldBe(HoldKind.None);
            c.FpsMultiplier.ShouldBe(1.0);
            c.Animation.ShouldNotBe(prev);
            prev = c.Animation;
        }
    }

    [Fact]
    public void Empty_variants_and_undeclared_candidates_behave_as_v1()
    {
        var v = new Dictionary<string, List<VariantDef>>
        {
            ["idle"] = new(),
            ["walk"] = new() { new("ghost", "neutral", 1), new("walk_w", "bogus_emotion", 1) },
        };
        var p = Pack(new[] { "idle", "walk", "held", "walk_w" }, v);
        AnimationChains.ForAction(p, "idle", Emotion.Neutral, Picker()).ShouldBe(AnimationChains.For(p, "idle"));
        AnimationChains.ForAction(p, "walk", Emotion.Neutral, Picker()).ShouldBe(AnimationChains.For(p, "walk"));
    }
}
