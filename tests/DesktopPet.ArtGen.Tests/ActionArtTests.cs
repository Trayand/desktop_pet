using System.Text.Json;
using System.Text.RegularExpressions;
using ArtGen.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.ArtGen.Tests;

/// <summary>09-09 Task 2 (LIFE-02, LIFE-03, D-11, D-14, D-17, D-18): action strips and the v2 pack spec.</summary>
public class ActionArtTests
{
    private static readonly Dictionary<string, int> ActionFrameCounts = new()
    {
        ["jump_ant"] = 2, ["land"] = 2, ["land_hard"] = 3, ["turn"] = 2, ["dangling"] = 3, ["grabbed"] = 2, ["struggle_a"] = 4,
        ["thrown"] = 4, ["run_a"] = 6, ["run_b"] = 6, ["jump_a"] = 4, ["jump_b"] = 4, ["sit_a"] = 2, ["sit_b"] = 2,
        ["sleep_a"] = 4, ["sleep_b"] = 4, ["walk_a"] = 6, ["idle_a"] = 4, ["fidget_look"] = 4, ["fidget_yawn"] = 4, ["fidget_stretch"] = 4,
    };

    // ArtGen's own copy of the closed 25-name action set (DesktopPet.Core.Packs.ActionNames.All).
    private static readonly string[] ActionNames25 =
    [
        "idle", "walk", "run", "sit", "sleep", "jump", "jump_ant", "land", "land_hard", "fall",
        "thrown", "grabbed", "dangling", "struggle", "held", "turn",
        "fidget_look", "fidget_yawn", "fidget_stretch", "fidget_tail",
        "happy", "annoyed", "nap", "eat", "climb",
    ];

    private static readonly string[] Emotions = ["happy", "sad", "sleepy", "excited", "grumpy", "scared", "curious", "lonely"];

    private static readonly string[] Expected32 =
    [
        "idle", "walk", "held", "idle_a", "idle_happy", "idle_sad", "idle_sleepy", "idle_excited", "idle_grumpy", "idle_scared",
        "idle_curious", "idle_lonely", "walk_a", "run_a", "run_b", "jump_a", "jump_b", "jump_ant", "land", "land_hard",
        "sit_a", "sit_b", "sleep_a", "sleep_b", "struggle_a", "fidget_look", "fidget_yawn", "fidget_stretch",
        "grabbed", "dangling", "thrown", "turn",
    ];

    private static readonly Dictionary<string, double> ExpectedFps = new()
    {
        ["idle"] = 4, ["walk"] = 8, ["held"] = 1, ["idle_a"] = 4,
        ["idle_happy"] = 4, ["idle_sad"] = 4, ["idle_sleepy"] = 4, ["idle_excited"] = 4,
        ["idle_grumpy"] = 4, ["idle_scared"] = 4, ["idle_curious"] = 4, ["idle_lonely"] = 4,
        ["walk_a"] = 8, ["run_a"] = 12, ["run_b"] = 12, ["jump_a"] = 10, ["jump_b"] = 10, ["jump_ant"] = 12, ["land"] = 12, ["land_hard"] = 10,
        ["sit_a"] = 3, ["sit_b"] = 3, ["sleep_a"] = 3, ["sleep_b"] = 3, ["struggle_a"] = 12,
        ["fidget_look"] = 8, ["fidget_yawn"] = 6, ["fidget_stretch"] = 6,
        ["grabbed"] = 8, ["dangling"] = 6, ["thrown"] = 12, ["turn"] = 12,
    };

    public static TheoryData<string> ActionData() => new(ActionFrameCounts.Keys);
    public static TheoryData<string> StripData() => new(Expected32);

    [Theory]
    [MemberData(nameof(ActionData))]
    public void ActionArt_returns_the_specified_frame_count(string name) =>
        ActionArt.Frames(name).Count.ShouldBe(ActionFrameCounts[name]);

    [Fact]
    public void ActionArt_unknown_name_throws_and_base_strips_are_not_its_job()
    {
        Should.Throw<ArgumentException>(() => ActionArt.Frames("nope"));
        Should.Throw<ArgumentException>(() => ActionArt.Frames("idle"));
        Should.Throw<ArgumentException>(() => ActionArt.Frames("walk"));
        Should.Throw<ArgumentException>(() => ActionArt.Frames("held"));
        ActionArt.Names.OrderBy(x => x).ShouldBe(ActionFrameCounts.Keys.OrderBy(x => x));
    }

    [Theory]
    [MemberData(nameof(StripData))]
    public void Every_strip_frame_is_32x32_palette_only_with_empty_margins_and_the_declared_count(string name)
    {
        var frames = PackSpec.FramesFor(name);
        frames.Count.ShouldBe(PackSpec.Strips.Single(s => s.Name == name).Frames, name);
        foreach (var f in frames)
        {
            f.Length.ShouldBe(32, name);
            foreach (var row in f)
            {
                row.Length.ShouldBe(32, name);
                foreach (var c in row) (c == '.' || GridArt.Palette.ContainsKey(c)).ShouldBeTrue($"{name}: '{c}'");
                row[..4].ShouldBe("....", name);
                row[28..].ShouldBe("....", name);
            }
        }
    }

    [Theory]
    [MemberData(nameof(StripData))]
    public void Every_strip_encodes_to_a_PNG_inside_the_pack_limits_with_alpha_0_or_255(string name)
    {
        var grids = PackSpec.FramesFor(name).Select(f => GridArt.ToGrid(name, f, 32, 2)).ToList();
        var strip = GridArt.EncodeStrip(grids);
        strip.GetLength(1).ShouldBe(grids.Count * 64);
        strip.GetLength(1).ShouldBeLessThanOrEqualTo(2048);
        grids.Count.ShouldBeLessThanOrEqualTo(32);
        var png = GridArt.EncodePng(strip, 1);
        png.Length.ShouldBeLessThanOrEqualTo(1024 * 1024);
        PackArt.AlphaProblems(name, png, false).ShouldBeEmpty();
    }

    [Fact]
    public void Standing_frames_keep_feet_on_the_ground_row_and_moving_frames_stay_within_one_row()
    {
        foreach (var n in new[] { "idle_a", "sit_a", "sit_b" })
            foreach (var f in PackSpec.FramesFor(n)) LowestRow(f).ShouldBe(31, n);
        foreach (var n in new[] { "walk", "walk_a", "run_a", "run_b" })
        {
            var frames = PackSpec.FramesFor(n);
            for (var i = 0; i < frames.Count; i++)
                LowestRow(frames[i]).ShouldBe(i % 2 == 0 ? 31 : 30, $"{n} frame {i}"); // touch-down frames 0,2,4; lifted 1,3,5
        }
    }

    [Fact]
    public void Grab_throw_and_landing_strips_differ_from_their_base_frame_by_at_least_6_cells_per_frame()
    {
        foreach (var n in new[] { "grabbed", "dangling", "struggle_a", "thrown" })
            foreach (var f in PackSpec.FramesFor(n)) Diff(f, GridArt.Held).ShouldBeGreaterThanOrEqualTo(6, n);
        foreach (var n in new[] { "land", "land_hard" })
            foreach (var f in PackSpec.FramesFor(n)) Diff(f, GridArt.Idle0).ShouldBeGreaterThanOrEqualTo(6, n);
    }

    [Fact]
    public void The_six_grab_throw_landing_strips_are_pairwise_distinct()
    {
        string[] six = ["grabbed", "dangling", "struggle_a", "thrown", "land", "land_hard"];
        var keys = six.ToDictionary(n => n, n => string.Join("|", PackSpec.FramesFor(n).Select(f => string.Join("/", f))));
        for (var a = 0; a < six.Length; a++)
            for (var b = a + 1; b < six.Length; b++) keys[six[a]].ShouldNotBe(keys[six[b]], $"{six[a]} vs {six[b]}");
    }

    [Fact]
    public void HeldLegs_with_neutral_arguments_reproduces_Held_exactly()
    {
        ActionArt.HeldLegs(GridArt.Held, 0, 31, 31).ShouldBe(GridArt.Held);
    }

    [Fact]
    public void Strips_are_exactly_the_32_names_132_frames_and_within_every_D17_limit()
    {
        PackSpec.Strips.Select(s => s.Name).ShouldBe(Expected32);
        PackSpec.Strips.Count.ShouldBe(32);
        PackSpec.Strips.Count.ShouldBeLessThanOrEqualTo(32);
        PackSpec.Strips.Sum(s => s.Frames).ShouldBe(132);
        PackSpec.Strips.Sum(s => s.Frames).ShouldBeLessThanOrEqualTo(384);
        (PackSpec.Strips.Sum(s => s.Frames) * 64L * 64 * 4).ShouldBe(2_162_688L);
        (PackSpec.Strips.Sum(s => s.Frames) * 64L * 64 * 4).ShouldBeLessThanOrEqualTo(24L * 1024 * 1024);
        PackSpec.Strips.Select(s => s.Name).Distinct().Count().ShouldBe(32);
        foreach (var s in PackSpec.Strips)
        {
            Regex.IsMatch(s.Name, "^[a-z0-9_-]{1,32}$").ShouldBeTrue(s.Name);
            s.Frames.ShouldBeInRange(1, 32);
        }
    }

    [Fact]
    public void B1_no_plain_name_that_a_Phase8_chain_maps_to_idle_held_or_walk_is_declared()
    {
        string[] plain = ["run", "sit", "sleep", "jump", "struggle", "nap", "eat", "climb", "fall", "happy", "annoyed"];
        foreach (var p in plain) PackSpec.Strips.Select(s => s.Name).ShouldNotContain(p);
    }

    [Fact]
    public void Base_strips_keep_the_Phase8_values()
    {
        var idle = PackSpec.Strips.Single(s => s.Name == "idle");
        (idle.Frames, idle.Fps, idle.Loop).ShouldBe((17, 4d, true));
        var walk = PackSpec.Strips.Single(s => s.Name == "walk");
        (walk.Frames, walk.Fps, walk.Loop).ShouldBe((6, 8d, true));
        var held = PackSpec.Strips.Single(s => s.Name == "held");
        (held.Frames, held.Fps, held.Loop).ShouldBe((1, 1d, true));
        // The base frames are the existing GridArt grids, so the existing goldens' art is what the spec ships.
        PackSpec.FramesFor("walk").ShouldBe(GridArt.WalkRows);
        PackSpec.FramesFor("held").Single().ShouldBe(GridArt.Held);
        PackSpec.FramesFor("idle").Count.ShouldBe(17);
        PackSpec.FramesFor("idle")[16].ShouldBe(GridArt.Blink);
    }

    [Fact]
    public void Fps_table_equals_the_D18_truth_exactly_and_rest_class_strips_are_at_most_12_fps()
    {
        PackSpec.Strips.ToDictionary(s => s.Name, s => s.Fps).ShouldBe(ExpectedFps);
        PackSpec.Strips.Count(s => s.Fps > 0).ShouldBe(32); // none lacks an fps
        var restActions = new HashSet<string> { "idle", "sit", "sleep", "nap" };
        var restStrips = new HashSet<string> { "idle" };
        foreach (var v in PackSpec.Variants)
            if (restActions.Contains(v.Action) || v.Action.StartsWith("fidget_", StringComparison.Ordinal)) restStrips.Add(v.Animation);
        foreach (var n in new[] { "fidget_look", "fidget_yawn", "fidget_stretch" }) restStrips.Add(n); // fidgets are named as actions
        foreach (var n in restStrips) PackSpec.Strips.Single(s => s.Name == n).Fps.ShouldBeLessThanOrEqualTo(12, n);
        restStrips.ShouldContain("sit_a");
        restStrips.ShouldContain("sleep_b");
        restStrips.ShouldContain("idle_lonely");
    }

    [Fact]
    public void One_shot_strips_do_not_loop()
    {
        foreach (var n in new[] { "jump_ant", "land", "land_hard", "turn", "grabbed", "fidget_look", "fidget_yawn", "fidget_stretch" })
            PackSpec.Strips.Single(s => s.Name == n).Loop.ShouldBeFalse(n);
    }

    [Fact]
    public void Variants_equal_exactly_the_21_entries_of_the_spec()
    {
        (string, string, string, int)[] expected =
        [
            ("idle", "idle", "neutral", 70), ("idle", "idle_a", "neutral", 30),
            ("idle", "idle_happy", "happy", 100), ("idle", "idle_sad", "sad", 100), ("idle", "idle_sleepy", "sleepy", 100),
            ("idle", "idle_excited", "excited", 100), ("idle", "idle_grumpy", "grumpy", 100), ("idle", "idle_scared", "scared", 100),
            ("idle", "idle_curious", "curious", 100), ("idle", "idle_lonely", "lonely", 100),
            ("walk", "walk", "neutral", 60), ("walk", "walk_a", "neutral", 40),
            ("run", "run_a", "neutral", 50), ("run", "run_b", "neutral", 50),
            ("jump", "jump_a", "neutral", 50), ("jump", "jump_b", "neutral", 50),
            ("sit", "sit_a", "neutral", 50), ("sit", "sit_b", "neutral", 50),
            ("sleep", "sleep_a", "neutral", 50), ("sleep", "sleep_b", "neutral", 50),
            ("struggle", "struggle_a", "neutral", 100),
        ];
        PackSpec.Variants.Select(v => (v.Action, v.Animation, v.Emotion, v.Weight)).ShouldBe(expected);
        PackSpec.Variants.Count.ShouldBe(21);
        PackSpec.Variants.Count.ShouldBeLessThanOrEqualTo(64);
        PackSpec.Variants.Count(v => v.Action == "idle").ShouldBe(10);
        foreach (var g in PackSpec.Variants.GroupBy(v => v.Action)) g.Count().ShouldBeLessThanOrEqualTo(12, g.Key);
    }

    [Fact]
    public void Variants_reference_declared_strips_and_closed_names_and_skip_the_new_action_strips()
    {
        var strips = PackSpec.Strips.Select(s => s.Name).ToHashSet();
        foreach (var v in PackSpec.Variants)
        {
            strips.ShouldContain(v.Animation);
            ActionNames25.ShouldContain(v.Action);
            v.Weight.ShouldBeInRange(1, 100);
        }
        string[] newActions = ["grabbed", "dangling", "thrown", "turn", "land", "land_hard", "jump_ant", "fidget_look", "fidget_yawn", "fidget_stretch"];
        foreach (var n in newActions)
        {
            PackSpec.Variants.Select(v => v.Animation).ShouldNotContain(n);
            PackSpec.Variants.Select(v => v.Action).ShouldNotContain(n);
        }
        foreach (var e in Emotions) PackSpec.Variants.ShouldContain(v => v.Action == "idle" && v.Emotion == e);
    }

    [Fact]
    public void ManifestJson_parses_as_schema_2_with_the_same_animation_names_and_is_LF_only()
    {
        var json = PackSpec.ManifestJson();
        json.ShouldNotContain("\r");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.GetProperty("schemaVersion").GetInt32().ShouldBe(2);
        root.GetProperty("frameWidth").GetInt32().ShouldBe(64);
        root.GetProperty("frameHeight").GetInt32().ShouldBe(64);
        root.GetProperty("name").GetString().ShouldBe("Calico");
        root.GetProperty("animations").EnumerateObject().Select(p => p.Name).ShouldBe(PackSpec.Strips.Select(s => s.Name));
        var anims = root.GetProperty("animations");
        anims.GetProperty("jump_ant").GetProperty("loop").GetBoolean().ShouldBeFalse();
        anims.GetProperty("run_a").GetProperty("fps").GetDouble().ShouldBe(12);
        root.GetProperty("variants").EnumerateObject().Sum(p => p.Value.GetArrayLength()).ShouldBe(21);
        json.ShouldBe(PackSpec.ManifestJson());
    }

    [Fact]
    public void FramesFor_unknown_name_throws_and_repeated_calls_are_identical()
    {
        Should.Throw<ArgumentException>(() => PackSpec.FramesFor("run"));
        foreach (var n in Expected32)
        {
            var a = PackSpec.FramesFor(n); var b = PackSpec.FramesFor(n);
            for (var i = 0; i < a.Count; i++) a[i].ShouldBe(b[i], n);
        }
    }

    // ---- Task 3: contact sheet (D-19) ---------------------------------------

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found");
    }

    private static string TreeHash(string root)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var sb = new System.Text.StringBuilder();
        foreach (var dir in new[] { "assets", "examples" })
        {
            var d = Path.Combine(root, dir);
            if (!Directory.Exists(d)) continue;
            foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                sb.Append(Path.GetRelativePath(root, f)).Append(':').Append(Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(f)))).Append('\n');
        }
        return sb.ToString();
    }

    private static string RgbaHash(byte[] png)
    {
        using var bmp = SkiaSharp.SKBitmap.Decode(png);
        var bytes = new byte[bmp.Width * bmp.Height * 4];
        var i = 0;
        for (var y = 0; y < bmp.Height; y++)
            for (var x = 0; x < bmp.Width; x++)
            {
                var c = bmp.GetPixel(x, y);
                bytes[i++] = c.Red; bytes[i++] = c.Green; bytes[i++] = c.Blue; bytes[i++] = c.Alpha;
            }
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    [Fact]
    public void ContactSheet_size_is_16_frames_wide_with_one_10px_band_per_strip_and_matches_the_decoded_PNG()
    {
        var expectedHeight = 0;
        foreach (var s in PackSpec.Strips) expectedHeight += 10 + (s.Frames + 15) / 16 * 64;
        ContactSheet.Size().ShouldBe((1024, expectedHeight));
        using var bmp = SkiaSharp.SKBitmap.Decode(ContactSheet.Render());
        (bmp.Width, bmp.Height).ShouldBe((1024, expectedHeight));
    }

    [Fact]
    public void ContactSheet_render_is_deterministic_by_RGBA_hash()
    {
        RgbaHash(ContactSheet.Render()).ShouldBe(RgbaHash(ContactSheet.Render()));
    }

    [Fact]
    public void ContactSheet_contains_every_frame_of_every_strip_in_PackSpec_order()
    {
        using var bmp = SkiaSharp.SKBitmap.Decode(ContactSheet.Render());
        var frames = 0;
        var y0 = 0;
        foreach (var s in PackSpec.Strips)
        {
            var strip = PackSpec.FramesFor(s.Name);
            for (var i = 0; i < strip.Count; i++)
            {
                var ox = i % 16 * 64; var oy = y0 + 10 + i / 16 * 64;
                for (var y = 0; y < 32; y++)
                    for (var x = 0; x < 32; x++)
                    {
                        var c = strip[i][y][x];
                        if (c == '.') continue;
                        bmp.GetPixel(ox + x * 2, oy + y * 2).ShouldBe(new SkiaSharp.SKColor(GridArt.Palette[c]), $"{s.Name} frame {i} ({x},{y})");
                    }
                frames++;
            }
            y0 += 10 + (s.Frames + 15) / 16 * 64;
        }
        frames.ShouldBe(PackSpec.Strips.Sum(s => s.Frames));
        frames.ShouldBe(132);
    }

    [Fact]
    public void ContactSheet_WriteTo_writes_only_the_given_path_and_leaves_assets_and_examples_untouched()
    {
        var root = RepoRoot();
        var before = TreeHash(root);
        var tmpDir = Path.Combine(Path.GetTempPath(), "contact-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var path = Path.Combine(tmpDir, "sheet.png");
            ContactSheet.WriteTo(path);
            File.Exists(path).ShouldBeTrue();
            Directory.EnumerateFileSystemEntries(tmpDir).Count().ShouldBe(1);
            TreeHash(root).ShouldBe(before);
        }
        finally { Directory.Delete(tmpDir, true); }
    }

    [Fact]
    public async Task Exe_contact_sheet_flag_writes_exactly_that_file_and_nothing_under_assets_or_examples()
    {
        var root = RepoRoot();
        var before = TreeHash(root);
        var tmpDir = Path.Combine(Path.GetTempPath(), "contact-exe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var path = Path.Combine(tmpDir, "sheet.png");
            var psi = new System.Diagnostics.ProcessStartInfo("dotnet")
            {
                WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            };
            foreach (var a in new[] { "run", "--project", Path.Combine("tools", "DesktopPet.ArtGen"), "--", "--contact-sheet", path })
                psi.ArgumentList.Add(a);
            using var p = System.Diagnostics.Process.Start(psi)!;
            var ct = TestContext.Current.CancellationToken;
            var stdout = p.StandardOutput.ReadToEndAsync(ct);
            var stderr = p.StandardError.ReadToEndAsync(ct);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(180_000);
            await p.WaitForExitAsync(limit.Token);
            p.ExitCode.ShouldBe(0, await stdout + await stderr);
            Directory.EnumerateFileSystemEntries(tmpDir).Select(Path.GetFileName).ShouldBe(["sheet.png"]);
            RgbaHash(File.ReadAllBytes(path)).ShouldBe(RgbaHash(ContactSheet.Render()));
            TreeHash(root).ShouldBe(before);
        }
        finally { Directory.Delete(tmpDir, true); }
    }

    private static int LowestRow(string[] f)
    {
        for (var y = 31; y >= 0; y--) if (f[y].Any(c => c != '.')) return y;
        return -1;
    }

    private static int Diff(string[] a, string[] b)
    {
        var n = 0;
        for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++) if (a[y][x] != b[y][x]) n++;
        return n;
    }
}
