using System.Diagnostics;
using System.Text.RegularExpressions;
using ArtGen.Core;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace DesktopPet.ArtGen.Tests;

/// <summary>
/// 09-04 (D-14, D-20, D-21): pixel goldens over the generated art. The golden JSON is only ever rewritten by the
/// exe flag --update-goldens; these tests only read it.
/// </summary>
public class ArtGoldenTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    private static string GoldenPath() => Path.Combine(FindRepoRoot(), "tests", "DesktopPet.ArtGen.Tests", "golden", "art-hashes.json");

    private static IReadOnlyDictionary<string, string> Committed() => GoldenHashes.Parse(File.ReadAllText(GoldenPath()));

    private static Dictionary<string, string> HashMap(IReadOnlyDictionary<string, byte[]> files) =>
        files.ToDictionary(kv => kv.Key, kv => GoldenHashes.HashFor(kv.Key, kv.Value), StringComparer.Ordinal);

    [Fact]
    public void Generated_hashes_equal_the_committed_goldens_and_key_sets_match()
    {
        var generated = HashMap(PackArt.GenerateAll());
        var golden = Committed();
        generated.Keys.OrderBy(k => k, StringComparer.Ordinal).ShouldBe(golden.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var (path, hash) in generated) golden[path].ShouldBe(hash, path);
    }

    [Fact]
    public void Golden_list_covers_both_manifests_the_ico_and_every_png_of_the_three_art_folders()
    {
        var golden = Committed();
        golden.Keys.ShouldContain("assets/builtin-pack/pack.json");
        golden.Keys.ShouldContain("examples/example-pack/pack.json");
        golden.Keys.ShouldContain("assets/placeholder/app.ico");
        var root = FindRepoRoot();
        foreach (var dir in new[] { "assets/builtin-pack", "assets/builtin-pack-v2", "examples/example-pack", "assets/placeholder" })
            foreach (var f in Directory.EnumerateFiles(Path.Combine(root, dir), "*.png", SearchOption.AllDirectories))
                golden.Keys.ShouldContain(Path.GetRelativePath(root, f).Replace('\\', '/'));
    }

    [Fact]
    public void Generated_output_equals_the_committed_assets_so_the_split_changed_no_pixel()
    {
        var root = FindRepoRoot();
        foreach (var (rel, bytes) in PackArt.GenerateAll())
        {
            var committed = File.ReadAllBytes(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
            GoldenHashes.HashFor(rel, committed).ShouldBe(GoldenHashes.HashFor(rel, bytes), rel);
        }
    }

    [Fact]
    public void Hand_maintained_example_pack_README_is_not_generated_or_golden()
    {
        PackArt.GenerateAll().Keys.ShouldNotContain(k => k.EndsWith("README.md", StringComparison.OrdinalIgnoreCase));
        Committed().Keys.ShouldNotContain(k => k.EndsWith("README.md", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void HashFor_applies_the_B4_rule_by_extension()
    {
        var lf = System.Text.Encoding.UTF8.GetBytes("a\nb\n");
        var crlf = System.Text.Encoding.UTF8.GetBytes("a\r\nb\r\n");
        GoldenHashes.HashFor("x.json", crlf).ShouldBe(GoldenHashes.HashFor("x.json", lf));
        GoldenHashes.HashFor("x.md", crlf).ShouldBe(GoldenHashes.HashFor("x.md", lf));
        GoldenHashes.HashFor("x.ico", crlf).ShouldNotBe(GoldenHashes.HashFor("x.ico", lf));
        GoldenHashes.HashFor("x.ico", lf).ShouldBe(GoldenHashes.RawSha256(lf));
        Should.Throw<ArgumentException>(() => GoldenHashes.HashFor("x.txt", lf));
    }

    [Fact]
    public void Generating_twice_gives_identical_hashes()
    {
        HashMap(PackArt.GenerateAll()).ShouldBe(HashMap(PackArt.GenerateAll()));
    }

    [Fact]
    public void ArtGen_Core_sources_use_no_Random_DateTime_or_Environment()
    {
        var dir = Path.Combine(FindRepoRoot(), "tools", "ArtGen.Core");
        foreach (var f in Directory.EnumerateFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var text = Regex.Replace(File.ReadAllText(f), @"//[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline);
            Regex.IsMatch(text, @"\b(Random|DateTime|DateTimeOffset|Environment)\b").ShouldBeFalse(f);
        }
    }

    [Fact]
    public void Every_generated_pixel_is_transparent_or_a_palette_color_with_alpha_255()
    {
        var palette = GridArt.Palette.Values.Select(v => new SKColor(v)).ToHashSet();
        palette.Count.ShouldBe(7);
        var checkedPngs = 0;
        foreach (var (rel, bytes) in PackArt.GenerateAll())
        {
            if (!rel.EndsWith(".png")) continue;
            using var bmp = SKBitmap.Decode(bytes);
            for (var y = 0; y < bmp.Height; y++)
                for (var x = 0; x < bmp.Width; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    if (c.Alpha == 0) continue;
                    c.Alpha.ShouldBe((byte)255, $"{rel} ({x},{y}) alpha");
                    palette.ShouldContain(c, $"{rel} ({x},{y}) color");
                }
            checkedPngs++;
        }
        checkedPngs.ShouldBe(14 + 32); // 14 Phase 8 PNGs + the 32 candidate strips (D-33)
    }

    // 09-16 (D-01, D-33): literals typed in from the 09-04 golden file, NOT read from the file that --update-goldens rewrites.
    private const string ShippedIdle = "99903e2c6afdfb305bb08f73ee0041cde3b7c47ee3ffdf03c945e85142c9a51a";
    private const string ShippedWalk = "826889e7d956bec3be242b1d5ed3be3f9ab7581f5ee3c438d25b9077415866f2";
    private const string ShippedHeld = "0e8b513dfa87743dfa01c9d8ca35a2c5b0e12888054fdc773cb6ad47dcbe8599";
    private const string ShippedPackJson = "24e1f81c3288f609a026fc743cf199711985317b6174d61e790ea3d8a452d7c6";

    private static readonly Dictionary<string, string> OtherPackHashes = new(StringComparer.Ordinal)
    {
        ["assets/placeholder/app.ico"] = "b22882f216731eef068908bfabd8ca3d451ccebfdbb00f6e8ab0d1b9902ae829",
        ["assets/placeholder/held.png"] = "0e8b513dfa87743dfa01c9d8ca35a2c5b0e12888054fdc773cb6ad47dcbe8599",
        ["assets/placeholder/idle_0.png"] = "d89ceaf05680e2a15d9a74a51dc756971721592c5ef4ab072d291fba761cfad9",
        ["assets/placeholder/idle_1.png"] = "761b4aa6389bc2289544f3f8504032b678ccbcc7bc4c65c64b6e3123b2054b97",
        ["assets/placeholder/idle_blink.png"] = "19378e5856c86d887ee1a58a96e085db5f5fe3968c144b1b96bfacd60e527602",
        ["assets/placeholder/tray_face_16.png"] = "4af0f81ec98a2bb702859907420307ab88fe10ff0e675a00278e78cdad5448e4",
        ["assets/placeholder/tray_face_24.png"] = "0d0dfcabb9040fc71ab6318644815d511976aae87c60c4618e084ef19d9ab1f9",
        ["assets/placeholder/tray_face_32.png"] = "2dfed08a5e365d10499282a63b147da6220984bc552c1e973afc1094dd266ddd",
        ["examples/example-pack/held.png"] = "c2f4650277e6eaf9b53373982bdf092b71de7d00ff1c3d9280bdb6d95e60c7f8",
        ["examples/example-pack/idle.png"] = "96fe0c926fd1dc22fffbad4781a84044e5ca8fcb80d5c303ab17e74969b54f80",
        ["examples/example-pack/pack.json"] = "0f7bc27f11bd85ac42e80f78d54814b3e29f3ccfb70425ecf31dfe3149a6e2ab",
        ["examples/example-pack/sleep.png"] = "b6b08950bd7bfd0e131fcb653d3a414500f2b294ed5587d19533aa7c28fb957f",
        ["examples/example-pack/walk.png"] = "8984ffd51d2e5f875ef909e7f105bdb8c63d6c654626bf8726ef56dfdf98cca7",
    };

    [Fact]
    public void BaseStrips_unchanged()
    {
        var root = FindRepoRoot();
        string H(string rel) => GoldenHashes.HashFor(rel, File.ReadAllBytes(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar))));
        H("assets/builtin-pack/idle.png").ShouldBe(ShippedIdle);
        H("assets/builtin-pack/walk.png").ShouldBe(ShippedWalk);
        H("assets/builtin-pack/held.png").ShouldBe(ShippedHeld);
        // The candidate's own base strips are pixel-identical to the shipped ones (generated, and on disk once written).
        var gen = PackArt.GenerateAll();
        GoldenHashes.HashFor("x.png", gen["assets/builtin-pack-v2/idle.png"]).ShouldBe(ShippedIdle);
        GoldenHashes.HashFor("x.png", gen["assets/builtin-pack-v2/walk.png"]).ShouldBe(ShippedWalk);
        GoldenHashes.HashFor("x.png", gen["assets/builtin-pack-v2/held.png"]).ShouldBe(ShippedHeld);
        if (Directory.Exists(Path.Combine(root, "assets", "builtin-pack-v2")))
        {
            H("assets/builtin-pack-v2/idle.png").ShouldBe(ShippedIdle);
            H("assets/builtin-pack-v2/walk.png").ShouldBe(ShippedWalk);
            H("assets/builtin-pack-v2/held.png").ShouldBe(ShippedHeld);
        }
    }

    [Fact]
    public void ShippedPack_untouched()
    {
        var dir = Path.Combine(FindRepoRoot(), "assets", "builtin-pack");
        var files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToList();
        files.ShouldBe(["held.png", "idle.png", "pack.json", "walk.png"]);
        string H(string n) => GoldenHashes.HashFor(n, File.ReadAllBytes(Path.Combine(dir, n)));
        H("held.png").ShouldBe(ShippedHeld);
        H("idle.png").ShouldBe(ShippedIdle);
        H("walk.png").ShouldBe(ShippedWalk);
        H("pack.json").ShouldBe(ShippedPackJson);
        File.ReadAllText(Path.Combine(dir, "pack.json")).ShouldNotContain("\"schemaVersion\": 2");
        var newNames = PackSpec.Strips.Select(s => s.Name + ".png").Except(["idle.png", "walk.png", "held.png"]).ToHashSet();
        files.ShouldNotContain(f => newNames.Contains(f));
    }

    [Fact]
    public void OtherPacks_unchanged()
    {
        var root = FindRepoRoot();
        foreach (var (rel, hash) in OtherPackHashes)
            GoldenHashes.HashFor(rel, File.ReadAllBytes(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)))).ShouldBe(hash, rel);
        var gen = HashMap(PackArt.GenerateAll());
        foreach (var (rel, hash) in OtherPackHashes) gen[rel].ShouldBe(hash, rel);
        gen["assets/builtin-pack/pack.json"].ShouldBe(ShippedPackJson);
    }

    [Fact]
    public void Candidate_pack_json_is_schema_2_lf_only_without_BOM()
    {
        var bytes = PackArt.GenerateAll()["assets/builtin-pack-v2/pack.json"];
        bytes.Take(3).ToArray().ShouldNotBe(new byte[] { 0xEF, 0xBB, 0xBF });
        bytes.ShouldNotContain((byte)'\r');
        System.Text.Encoding.UTF8.GetString(bytes).ShouldContain("\"schemaVersion\": 2");
    }

    [Fact]
    public void ToJson_round_trips_through_Parse()
    {
        var files = PackArt.GenerateAll();
        var parsed = GoldenHashes.Parse(GoldenHashes.ToJson(files));
        parsed.ToDictionary(kv => kv.Key, kv => kv.Value).ShouldBe(HashMap(files));
    }

    [Fact]
    public async Task Exe_update_goldens_writes_only_the_given_path_and_tests_never_touch_the_committed_file()
    {
        var root = FindRepoRoot();
        var committedBefore = File.ReadAllBytes(GoldenPath());
        var tmp = Path.Combine(Path.GetTempPath(), "art-hashes-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var psi = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (var a in new[] { "run", "--project", Path.Combine("tools", "DesktopPet.ArtGen"), "--", "--update-goldens", tmp })
                psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var ct = TestContext.Current.CancellationToken;
            var stdout = p.StandardOutput.ReadToEndAsync(ct);
            var stderr = p.StandardError.ReadToEndAsync(ct);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(180_000);
            await p.WaitForExitAsync(limit.Token);
            p.ExitCode.ShouldBe(0, await stdout + await stderr);

            File.Exists(tmp).ShouldBeTrue();
            GoldenHashes.Parse(File.ReadAllText(tmp)).ToDictionary(kv => kv.Key, kv => kv.Value)
                .ShouldBe(Committed().ToDictionary(kv => kv.Key, kv => kv.Value));
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        File.ReadAllBytes(GoldenPath()).ShouldBe(committedBefore);
    }
}
