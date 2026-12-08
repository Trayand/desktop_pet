using System.Text.Json.Nodes;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 09-16 (D-33, LIFE-02, LIFE-03, LIFE-05): the CANDIDATE v2 pack assets/builtin-pack-v2, validated from the repo root
/// (no csproj copies it to the output on purpose). The shipped pack is covered by ShippedPackTests and
/// BuiltInPackChainGoldenTests.
/// </summary>
public class CandidatePackV2Tests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    internal static string CandidateDir => Path.Combine(RepoRoot(), "assets", "builtin-pack-v2");

    private static LoadedPack Candidate()
    {
        var r = PackLoader.Load(CandidateDir, null);
        r.Problems.ShouldBeEmpty();
        r.Pack.ShouldNotBeNull();
        return r.Pack!;
    }

    private static VariantPicker Picker() => new(new Random(12345));

    private static readonly string[] Emotions = ["happy", "sad", "sleepy", "excited", "grumpy", "scared", "curious", "lonely"];

    private static readonly string[] NoPlainNames =
        ["run", "sit", "sleep", "jump", "struggle", "nap", "eat", "climb", "fall", "happy", "annoyed"];

    [Fact]
    public void Validates_with_zero_problems_as_schema_2_at_64x64_and_ignores_nothing()
    {
        var r = PackValidator.Validate(CandidateDir);
        r.Problems.ShouldBeEmpty();
        r.IsValid.ShouldBeTrue();
        r.Manifest!.SchemaVersion.ShouldBe(2);
        r.Manifest.FrameWidth.ShouldBe(64);
        r.Manifest.FrameHeight.ShouldBe(64);
        r.IgnoredVariantEntries.ShouldBe(0);
        Candidate().Manifest.SchemaVersion.ShouldBe(2);
    }

    [Fact]
    public void Has_the_09_09_shape_and_stays_inside_the_v2_limits()
    {
        var p = Candidate();
        p.Manifest.Animations.Count.ShouldBe(32);
        p.Manifest.Animations.Count.ShouldBeLessThanOrEqualTo(PackLimits.MaxAnimations);
        var frames = p.FrameCounts.Values.Sum();
        frames.ShouldBe(132);
        frames.ShouldBeLessThanOrEqualTo(PackLimits.MaxV2Frames);
        var bytes = (long)frames * p.Manifest.FrameWidth * p.Manifest.FrameHeight * 4;
        bytes.ShouldBe(2_162_688L);
        bytes.ShouldBeLessThanOrEqualTo(PackLimits.MaxV2DeclaredBytes);
        p.FrameCounts["idle"].ShouldBe(17);
        p.FrameCounts["walk"].ShouldBe(6);
        p.FrameCounts["held"].ShouldBe(1);
    }

    [Fact]
    public void Declares_the_21_variant_entries_and_all_eight_idle_emotions()
    {
        var p = Candidate();
        var v = p.Manifest.Variants.ShouldNotBeNull();
        var expected = new Dictionary<string, int>
        {
            ["idle"] = 10, ["walk"] = 2, ["run"] = 2, ["jump"] = 2, ["sit"] = 2, ["sleep"] = 2, ["struggle"] = 1,
        };
        v.ToDictionary(kv => kv.Key, kv => kv.Value.Count).ShouldBe(expected);
        v.Values.Sum(l => l.Count).ShouldBe(21);
        v["idle"].Count.ShouldBeLessThanOrEqualTo(PackLimits.MaxVariantsPerAction);
        v.Values.Sum(l => l.Count).ShouldBeLessThanOrEqualTo(PackLimits.MaxVariantEntries);

        var idleEmotions = v["idle"].Select(x => x.Emotion).ToHashSet();
        foreach (var e in Emotions) idleEmotions.ShouldContain(e);
        v["idle"].Where(x => x.Emotion == "neutral").Select(x => x.Animation).OrderBy(x => x).ShouldBe(["idle", "idle_a"]);
        foreach (var e in Emotions) v["idle"].Single(x => x.Emotion == e).Animation.ShouldBe("idle_" + e);

        v["walk"].Select(x => x.Animation).ShouldBe(["walk", "walk_a"]);
        foreach (var list in v.Values)
            foreach (var d in list)
            {
                p.Manifest.Animations.ShouldContainKey(d.Animation);
                d.Weight.ShouldBeInRange(1, PackLimits.MaxVariantWeight);
            }
    }

    [Fact]
    public void Rest_class_clips_run_at_12_fps_or_less()
    {
        var p = Candidate();
        foreach (var (action, list) in p.Manifest.Variants!)
            if (ActionNames.IsRestClass(action))
                foreach (var d in list) p.Manifest.Animations[d.Animation].Fps.ShouldBeLessThanOrEqualTo(PackLimits.MaxRestFps, d.Animation);
        foreach (var (name, def) in p.Manifest.Animations)
            if (name.StartsWith("idle") || name.StartsWith("sit") || name.StartsWith("sleep") || name.StartsWith("fidget_"))
                def.Fps.ShouldBeLessThanOrEqualTo(PackLimits.MaxRestFps, name);
    }

    [Theory]
    [InlineData("grabbed", 2)]
    [InlineData("dangling", 3)]
    [InlineData("struggle_a", 4)]
    [InlineData("thrown", 4)]
    [InlineData("land", 2)]
    [InlineData("land_hard", 3)]
    [InlineData("jump_ant", 2)]
    [InlineData("turn", 2)]
    public void Declares_the_grab_throw_landing_and_anticipation_strips_with_the_generated_frame_counts(string name, int frames)
    {
        var p = Candidate();
        p.Manifest.Animations.ShouldContainKey(name);
        p.FrameCounts[name].ShouldBe(frames);
    }

    [Theory]
    [InlineData("grabbed")]
    [InlineData("dangling")]
    [InlineData("thrown")]
    [InlineData("turn")]
    [InlineData("fidget_look")]
    [InlineData("fidget_yawn")]
    [InlineData("fidget_stretch")]
    [InlineData("land")]
    [InlineData("land_hard")]
    [InlineData("jump_ant")]
    public void Every_new_strip_is_reachable_through_ForAction_and_not_shadowed(string action)
    {
        var c = AnimationChains.ForAction(Candidate(), action, Emotion.Neutral, Picker());
        c.ShouldNotBeNull();
        c!.Value.Animation.ShouldBe(action);
        c.Value.Hold.ShouldBe(HoldKind.None);
        c.Value.FpsMultiplier.ShouldBe(1.0);
    }

    [Fact]
    public void Declares_no_plain_closed_set_names_that_would_change_expressive_OFF_so_For_equals_the_Phase_8_table()
    {
        var p = Candidate();
        foreach (var n in NoPlainNames) p.Manifest.Animations.ShouldNotContainKey(n);
        foreach (var (logical, animation, fps, hold) in BuiltInPackChainGoldenTests.Table)
        {
            var c = AnimationChains.For(p, logical);
            c.Animation.ShouldBe(animation, logical);
            c.FpsMultiplier.ShouldBe(fps, logical);
            c.Hold.ShouldBe(hold, logical);
        }
    }

    [Fact]
    public void ForAction_resolves_every_action_for_every_emotion_to_a_declared_animation()
    {
        var p = Candidate();
        var picker = Picker();
        foreach (var action in ActionNames.All)
            foreach (var emotion in Enum.GetValues<Emotion>())
                for (var i = 0; i < 4; i++)
                {
                    var c = AnimationChains.ForAction(p, action, emotion, picker);
                    if (c is not null) p.Manifest.Animations.ShouldContainKey(c.Value.Animation, $"{action}/{emotion}");
                }
    }

    [Fact]
    public void Idle_follows_the_emotion_and_run_jump_sit_sleep_use_only_their_variants()
    {
        var p = Candidate();
        var picker = Picker();
        foreach (var e in Enum.GetValues<Emotion>().Where(e => e != Emotion.Neutral))
            AnimationChains.ForAction(p, "idle", e, picker)!.Value.Animation.ShouldBe("idle_" + e.ToString().ToLowerInvariant());
        foreach (var (action, set) in new Dictionary<string, string[]>
        {
            ["run"] = ["run_a", "run_b"], ["jump"] = ["jump_a", "jump_b"], ["sit"] = ["sit_a", "sit_b"],
            ["sleep"] = ["sleep_a", "sleep_b"], ["struggle"] = ["struggle_a"],
        })
            for (var i = 0; i < 20; i++)
                set.ShouldContain(AnimationChains.ForAction(p, action, Emotion.Neutral, picker)!.Value.Animation, action);
    }

    [Fact]
    public void Manifest_only_uses_keys_declared_by_the_schema()
    {
        var schemaPath = Path.Combine(AppContext.BaseDirectory, "schema", "pack.schema.json");
        File.Exists(schemaPath).ShouldBeTrue();
        var schema = JsonNode.Parse(File.ReadAllText(schemaPath))!.AsObject();
        string[] Keys(JsonNode? n) => n!.AsObject().Select(kv => kv.Key).ToArray();
        var rootKeys = Keys(schema["properties"]);
        var animKeys = Keys(schema["$defs"]!["animation"]!["properties"]);
        var variantKeys = Keys(schema["$defs"]!["variant"]!["properties"]);
        var pack = JsonNode.Parse(File.ReadAllText(Path.Combine(CandidateDir, "pack.json")))!.AsObject();
        foreach (var k in pack.Select(kv => kv.Key)) rootKeys.ShouldContain(k);
        foreach (var (_, anim) in pack["animations"]!.AsObject())
            foreach (var k in anim!.AsObject().Select(kv => kv.Key)) animKeys.ShouldContain(k);
        foreach (var (_, list) in pack["variants"]!.AsObject())
            foreach (var entry in list!.AsArray())
                foreach (var k in entry!.AsObject().Select(kv => kv.Key)) variantKeys.ShouldContain(k);
    }
}
