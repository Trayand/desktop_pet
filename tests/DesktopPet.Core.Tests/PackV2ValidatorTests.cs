using System.Text.Json;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PackV2ValidatorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-pack2-" + Guid.NewGuid().ToString("N"));
    private string Pack => Path.Combine(_dir, "pack");

    public PackV2ValidatorTests() => Directory.CreateDirectory(Pack);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // The validator reads only signature + IHDR width/height, so a fixture PNG is just those bytes.
    private static byte[] Png(int w, int h)
    {
        var b = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' };
        foreach (var v in new[] { w, h })
        {
            b.Add((byte)(v >> 24)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 8)); b.Add((byte)v);
        }
        b.AddRange(new byte[] { 8, 6, 0, 0, 0 });
        return b.ToArray();
    }

    /// <summary>
    /// Writes pack.json and fixture PNGs. idle/walk/held always exist (fps 8, 2/2/1 frames) unless overridden.
    /// Each animation name maps to "name.png" with the given frame count.
    /// </summary>
    private void Build(string? variants, Dictionary<string, (double Fps, int Frames)>? anims = null,
        int version = 2, int fw = 64, string extra = "")
    {
        var all = new Dictionary<string, (double Fps, int Frames)>
        {
            ["idle"] = (8, 2), ["walk"] = (8, 2), ["held"] = (8, 1),
        };
        if (anims is not null) foreach (var (k, v) in anims) all[k] = v;
        var animJson = string.Join(", ", all.Select(kv =>
            $"\"{kv.Key}\": {{ \"file\": \"{kv.Key}.png\", \"fps\": {kv.Value.Fps.ToString(System.Globalization.CultureInfo.InvariantCulture)} }}"));
        foreach (var (k, v) in all)
            File.WriteAllBytes(Path.Combine(Pack, k + ".png"), Png(fw * v.Frames, fw));
        var varJson = variants is null ? "" : $", \"variants\": {variants}";
        File.WriteAllText(Path.Combine(Pack, "pack.json"),
            $"{{ \"schemaVersion\": {version}, \"frameWidth\": {fw}, \"frameHeight\": {fw}, {extra} \"animations\": {{ {animJson} }}{varJson} }}");
    }

    private PackValidationResult Run() => PackValidator.Validate(Pack);

    private static string V(string animation, string? emotion = null, string? weight = null)
    {
        var parts = new List<string> { $"\"animation\": \"{animation}\"" };
        if (emotion is not null) parts.Add($"\"emotion\": \"{emotion}\"");
        if (weight is not null) parts.Add($"\"weight\": {weight}");
        return "{ " + string.Join(", ", parts) + " }";
    }

    private static string Var(string action, params string[] entries) => $"\"{action}\": [ {string.Join(", ", entries)} ]";

    private static string Variants(params string[] actions) => "{ " + string.Join(", ", actions) + " }";

    private static void ShouldHaveProblem(PackValidationResult r, string contains)
    {
        r.IsValid.ShouldBeFalse();
        r.Problems.Any(p => p.ToString().Contains(contains, StringComparison.OrdinalIgnoreCase))
            .ShouldBeTrue(string.Join(" | ", r.Problems) + " should contain '" + contains + "'");
    }

    private static readonly string[] ExpectedActions =
    {
        "idle", "walk", "run", "sit", "sleep", "jump", "jump_ant", "land", "land_hard", "fall", "thrown", "grabbed",
        "dangling", "struggle", "held", "turn", "fidget_look", "fidget_yawn", "fidget_stretch", "fidget_tail",
        "happy", "annoyed", "nap", "eat", "climb",
    };

    private static readonly string[] ExpectedEmotions =
        { "neutral", "happy", "sad", "sleepy", "excited", "grumpy", "scared", "curious", "lonely" };

    [Fact]
    public void ActionNames_has_exactly_the_closed_set()
    {
        ActionNames.All.Count.ShouldBe(25);
        ActionNames.All.ShouldBe(ExpectedActions, ignoreOrder: true);
    }

    [Fact]
    public void ActionNames_membership()
    {
        ActionNames.IsAction("fidget_yawn").ShouldBeTrue();
        ActionNames.IsAction("dance").ShouldBeFalse();
        ActionNames.IsAction("Idle").ShouldBeFalse();
        ActionNames.IsAction(null).ShouldBeFalse();
    }

    [Theory]
    [InlineData("idle", true)]
    [InlineData("sit", true)]
    [InlineData("sleep", true)]
    [InlineData("nap", true)]
    [InlineData("fidget_look", true)]
    [InlineData("fidget_tail", true)]
    [InlineData("walk", false)]
    [InlineData("run", false)]
    [InlineData("happy", false)]
    [InlineData("held", false)]
    [InlineData("dance", false)]
    public void ActionNames_rest_class(string action, bool expected) =>
        ActionNames.IsRestClass(action).ShouldBe(expected);

    [Fact]
    public void EmotionNames_has_the_nine_names_exact_lowercase()
    {
        EmotionNames.All.Count.ShouldBe(9);
        EmotionNames.All.ShouldBe(ExpectedEmotions, ignoreOrder: true);
        EmotionNames.IsEmotion("Happy").ShouldBeFalse();
        EmotionNames.IsEmotion("happy").ShouldBeTrue();
        EmotionNames.IsEmotion(null).ShouldBeFalse();
    }

    [Fact]
    public void V2_manifest_json_deserialises_variants_with_defaults()
    {
        const string json = """
        { "schemaVersion": 2, "frameWidth": 64, "frameHeight": 64,
          "animations": { "idle": { "file": "idle.png", "fps": 8 } },
          "variants": { "idle": [ { "animation": "idle" }, { "animation": "idle", "emotion": "happy", "weight": 7 } ] } }
        """;
        var m = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.PackManifest)!;
        m.Variants.ShouldNotBeNull();
        var v = m.Variants!["idle"];
        v.Count.ShouldBe(2);
        v[0].ShouldBe(new VariantDef("idle", "neutral", 1));
        v[1].ShouldBe(new VariantDef("idle", "happy", 7));
    }

    [Fact]
    public void V1_manifest_json_has_null_variants()
    {
        const string json = """
        { "schemaVersion": 1, "frameWidth": 64, "frameHeight": 64,
          "animations": { "idle": { "file": "idle.png", "fps": 8 } } }
        """;
        var m = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.PackManifest)!;
        m.Variants.ShouldBeNull();
    }

    [Fact]
    public void Positional_constructor_without_variants_still_compiles()
    {
        var m = new PackManifest(1, 64, 64, new Dictionary<string, AnimationDef>(), true, "n");
        m.Variants.ShouldBeNull();
    }

    // ---- validator ----

    [Fact]
    public void V2_pack_with_valid_variants_validates_and_keeps_them()
    {
        Build(Variants(Var("idle", V("idle"), V("idle_a", "happy", "5"))),
            new() { ["idle_a"] = (8, 3) });
        var r = Run();
        r.Problems.ShouldBeEmpty();
        r.IsValid.ShouldBeTrue();
        r.IgnoredVariantEntries.ShouldBe(0);
        r.Manifest!.Variants!["idle"].Count.ShouldBe(2);
    }

    [Fact]
    public void V2_pack_without_variants_validates()
    {
        Build(null);
        var r = Run();
        r.IsValid.ShouldBeTrue();
        r.Manifest!.Variants.ShouldBeNull();
    }

    [Fact]
    public void V2_frame_size_96_rejected_naming_the_64_requirement()
    {
        Build(null, fw: 96);
        ShouldHaveProblem(Run(), "64");
    }

    [Fact]
    public void V1_pack_with_96px_frames_still_valid_here_too()
    {
        Build(null, version: 1, fw: 96);
        Run().Problems.ShouldBeEmpty();
    }

    [Fact]
    public void V1_pack_with_variants_key_validates_and_drops_it()
    {
        Build(Variants(Var("idle", V("nope", "bogus", "0"))), version: 1);
        var r = Run();
        r.IsValid.ShouldBeTrue();
        r.Manifest!.Variants.ShouldBeNull();
        r.IgnoredVariantEntries.ShouldBe(0);
    }

    [Fact]
    public void Variants_not_an_object_rejected()
    {
        Build("[1, 2]");
        ShouldHaveProblem(Run(), "not valid JSON");
    }

    [Fact]
    public void Action_holding_a_non_array_rejected()
    {
        Build("{ \"idle\": 5 }");
        ShouldHaveProblem(Run(), "not valid JSON");
    }

    [Fact]
    public void Action_holding_null_rejected()
    {
        Build("{ \"idle\": null }");
        ShouldHaveProblem(Run(), "must be an array");
    }

    [Fact]
    public void Null_entry_in_array_rejected()
    {
        Build("{ \"idle\": [ null ] }");
        ShouldHaveProblem(Run(), "empty entry");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("101")]
    [InlineData("-1")]
    public void Weight_out_of_range_rejected(string weight)
    {
        Build(Variants(Var("idle", V("idle", null, weight))));
        ShouldHaveProblem(Run(), "weight");
    }

    [Theory]
    [InlineData("1")]
    [InlineData("100")]
    public void Weight_bounds_accepted(string weight)
    {
        Build(Variants(Var("idle", V("idle", null, weight))));
        Run().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Fractional_weight_rejected()
    {
        Build(Variants(Var("idle", V("idle", null, "2.5"))));
        ShouldHaveProblem(Run(), "not valid JSON");
    }

    [Fact]
    public void String_weight_rejected()
    {
        Build(Variants(Var("idle", V("idle", null, "\"3\""))));
        ShouldHaveProblem(Run(), "not valid JSON");
    }

    [Fact]
    public void Exactly_12_variants_for_one_action_accepted_13_rejected()
    {
        Build(Variants(Var("idle", Enumerable.Repeat(V("idle"), 12).ToArray())));
        Run().IsValid.ShouldBeTrue();
        Build(Variants(Var("idle", Enumerable.Repeat(V("idle"), 13).ToArray())));
        ShouldHaveProblem(Run(), "at most 12");
    }

    [Fact]
    public void Shipped_style_idle_with_ten_entries_stays_valid()
    {
        var emotions = new[] { "neutral", "happy", "sad", "sleepy", "excited", "grumpy", "scared", "curious" };
        var anims = new Dictionary<string, (double, int)> { ["idle_a"] = (8, 2) };
        var entries = new List<string> { V("idle"), V("idle_a") };
        foreach (var e in emotions)
        {
            anims["idle_" + e] = (8, 2);
            entries.Add(V("idle_" + e, e));
        }
        Build(Variants(Var("idle", entries.ToArray())), anims);
        var r = Run();
        r.Problems.ShouldBeEmpty();
        r.Manifest!.Variants!["idle"].Count.ShouldBe(10);
    }

    [Fact]
    public void Total_of_64_entries_accepted_65_rejected()
    {
        string Spread(int n)
        {
            var actions = new[] { "idle", "walk", "run", "sit", "sleep", "jump" };
            var perAction = new List<string>();
            var left = n;
            foreach (var a in actions)
            {
                var take = Math.Min(12, left);
                if (take == 0) break;
                perAction.Add(Var(a, Enumerable.Repeat(V("idle"), take).ToArray()));
                left -= take;
            }
            return Variants(perAction.ToArray());
        }
        Build(Spread(64));
        Run().IsValid.ShouldBeTrue();
        Build(Spread(65));
        ShouldHaveProblem(Run(), "at most 64");
    }

    [Fact]
    public void Entry_naming_undeclared_animation_rejected()
    {
        Build(Variants(Var("idle", V("ghost"))));
        ShouldHaveProblem(Run(), "\"ghost\" which is not declared");
    }

    [Fact]
    public void Undeclared_animation_name_is_sanitised_in_the_message()
    {
        Build(Variants(Var("idle", V("gh\\nost"))));
        var r = Run();
        r.IsValid.ShouldBeFalse();
        r.Problems.All(p => !p.Message.Any(c => c < 0x20)).ShouldBeTrue();
    }

    [Fact]
    public void Unknown_action_key_and_unknown_emotion_are_ignored_and_counted()
    {
        Build(Variants(Var("dance", V("idle"), V("idle")), Var("idle", V("idle"), V("idle", "bored"))));
        var r = Run();
        r.Problems.ShouldBeEmpty();
        r.IsValid.ShouldBeTrue();
        r.IgnoredVariantEntries.ShouldBe(3);
        r.Manifest!.Variants!.ContainsKey("dance").ShouldBeFalse();
        r.Manifest.Variants["idle"].Count.ShouldBe(1);
    }

    [Fact]
    public void Loader_writes_exactly_one_count_only_log_line()
    {
        Build(Variants(Var("zzdance", V("idle")), Var("idle", V("idle", "zzbored"))));
        var logDir = Path.Combine(_dir, "logs");
        var log = new DesktopPet.Core.Logging.LocalLog(logDir, _dir);
        var res = PackLoader.Load(Pack, null, log);
        res.Pack.ShouldNotBeNull();
        var lines = File.ReadAllLines(Path.Combine(logDir, DesktopPet.Core.Logging.LocalLog.FileName))
            .Where(l => l.Length > 0).ToArray();
        lines.Length.ShouldBe(1);
        lines[0].ShouldContain("2");
        lines[0].ShouldNotContain("zzdance");
        lines[0].ShouldNotContain("zzbored");
    }

    [Fact]
    public void Loader_writes_no_log_line_when_nothing_was_ignored()
    {
        Build(Variants(Var("idle", V("idle"))));
        var logDir = Path.Combine(_dir, "logs");
        PackLoader.Load(Pack, null, new DesktopPet.Core.Logging.LocalLog(logDir, _dir)).Pack.ShouldNotBeNull();
        File.Exists(Path.Combine(logDir, DesktopPet.Core.Logging.LocalLog.FileName)).ShouldBeFalse();
    }

    [Fact]
    public void Rest_class_idle_over_12_fps_rejected_in_v2_but_fine_in_v1()
    {
        Build(null, new() { ["idle"] = (13, 2) });
        ShouldHaveProblem(Run(), "at most 12");
        Build(null, new() { ["idle"] = (13, 2) }, version: 1);
        Run().IsValid.ShouldBeTrue();
        Build(null, new() { ["idle"] = (12, 2) });
        Run().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Fidget_variant_pointing_at_a_20_fps_clip_rejected()
    {
        Build(Variants(Var("fidget_look", V("look"))), new() { ["look"] = (20, 2) });
        ShouldHaveProblem(Run(), "at most 12");
    }

    [Fact]
    public void Walk_variant_at_30_fps_is_fine()
    {
        Build(Variants(Var("walk", V("walk_a"))), new() { ["walk_a"] = (30, 4) });
        Run().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Rest_class_is_by_referencing_action_not_by_name_prefix()
    {
        // walk_a only referenced by walk: fine. Also referenced by sit: now rest-class, 30 fps rejected.
        Build(Variants(Var("walk", V("walk_a"))), new() { ["walk_a"] = (30, 4) });
        Run().IsValid.ShouldBeTrue();
        Build(Variants(Var("walk", V("walk_a")), Var("sit", V("walk_a"))), new() { ["walk_a"] = (30, 4) });
        ShouldHaveProblem(Run(), "walk_a");
        // sit_a is rest-class because a sit variant references it, not because of its prefix.
        Build(Variants(Var("sit", V("sit_a"))), new() { ["sit_a"] = (13, 4) });
        ShouldHaveProblem(Run(), "sit_a");
        Build(Variants(Var("run", V("sit_a"))), new() { ["sit_a"] = (13, 4) });
        Run().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Over_384_unique_frames_rejected_in_v2_not_in_v1()
    {
        var anims = new Dictionary<string, (double, int)>();
        for (var i = 0; i < 13; i++) anims["big" + i] = (8, 32); // 416 frames plus the 5 base ones
        Build(null, anims);
        ShouldHaveProblem(Run(), "exceeds the schemaVersion 2 limit of 384");
        Build(null, anims, version: 1);
        Run().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Exactly_384_frames_accepted()
    {
        var anims = new Dictionary<string, (double, int)> { ["idle"] = (8, 32), ["walk"] = (8, 32), ["held"] = (8, 32) };
        for (var i = 0; i < 9; i++) anims["big" + i] = (8, 32); // 12 * 32 = 384
        Build(null, anims);
        Run().Problems.ShouldBeEmpty();
    }

    [Fact]
    public void Animations_sharing_one_strip_file_count_once()
    {
        var anims = new Dictionary<string, (double, int)>();
        for (var i = 0; i < 13; i++) anims["big" + i] = (8, 32);
        Build(null, anims);
        // Point every extra animation at the same file: 32 unique frames for them.
        var path = Path.Combine(Pack, "pack.json");
        var text = File.ReadAllText(path);
        for (var i = 0; i < 13; i++) text = text.Replace($"\"big{i}.png\"", "\"big0.png\"");
        File.WriteAllText(path, text);
        Run().Problems.ShouldBeEmpty();
    }

    [Fact]
    public void Dollar_type_key_in_manifest_is_ignored()
    {
        Build(Variants(Var("idle", V("idle"))), extra: "\"$type\": \"System.Diagnostics.Process\",");
        var r = Run();
        r.IsValid.ShouldBeTrue();
        r.Manifest!.GetType().ShouldBe(typeof(PackManifest));
    }

    [Fact]
    public void Duplicate_weight_keys_last_value_wins()
    {
        Build("{ \"idle\": [ { \"animation\": \"idle\", \"weight\": 5, \"weight\": 9 } ] }");
        var r = Run();
        r.IsValid.ShouldBeTrue();
        r.Manifest!.Variants!["idle"][0].Weight.ShouldBe(9);
    }
}
