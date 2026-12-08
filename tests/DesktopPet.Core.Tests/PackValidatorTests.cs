using System.Diagnostics;
using System.Text.Json;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PackValidatorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-pack-" + Guid.NewGuid().ToString("N"));
    private string Pack => Path.Combine(_dir, "pack");

    public PackValidatorTests() => Directory.CreateDirectory(Pack);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // The validator reads only the first 24 bytes (signature + IHDR width/height), so a fixture PNG
    // is just the signature plus an IHDR chunk header with the chosen dimensions.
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

    private void WritePng(string rel, int w, int h, string? root = null)
    {
        var p = Path.Combine(root ?? Pack, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, Png(w, h));
    }

    private static string Manifest(string animations, int version = 1, int fw = 64, int fh = 64, string extra = "") =>
        $"{{ \"schemaVersion\": {version}, \"frameWidth\": {fw}, \"frameHeight\": {fh}, {extra} \"animations\": {animations} }}";

    private static string Anim(string file, string fps = "8") => $"{{ \"file\": {JsonSerializer.Serialize(file)}, \"fps\": {fps} }}";

    private static string Std(string idle = "idle.png", string walk = "walk.png", string held = "held.png") =>
        $"{{ \"idle\": {Anim(idle)}, \"walk\": {Anim(walk)}, \"held\": {Anim(held)} }}";

    private void WriteManifest(string json, string? root = null) => File.WriteAllText(Path.Combine(root ?? Pack, "pack.json"), json);

    private void WriteValidPack(string? root = null)
    {
        WriteManifest(Manifest(Std()), root);
        WritePng("idle.png", 128, 64, root);
        WritePng("walk.png", 256, 64, root);
        WritePng("held.png", 64, 64, root);
    }

    private PackValidationResult Run() => PackValidator.Validate(Pack);

    private static void ShouldHaveProblem(PackValidationResult r, string contains)
    {
        r.IsValid.ShouldBeFalse();
        r.Problems.ShouldNotBeEmpty();
        r.Problems.Any(p => p.ToString().Contains(contains, StringComparison.OrdinalIgnoreCase))
            .ShouldBeTrue(string.Join(" | ", r.Problems) + " should contain '" + contains + "'");
        r.Problems.All(p => !string.IsNullOrWhiteSpace(p.Message)).ShouldBeTrue();
    }

    [Fact]
    public void Valid_pack_has_no_problems_and_frame_counts()
    {
        WriteValidPack();
        var r = Run();
        r.Problems.ShouldBeEmpty();
        r.IsValid.ShouldBeTrue();
        r.FrameCounts["idle"].ShouldBe(2);
        r.FrameCounts["walk"].ShouldBe(4);
        r.FrameCounts["held"].ShouldBe(1);
    }

    [Fact]
    public void Minimal_manifest_defaults()
    {
        WriteValidPack();
        var m = Run().Manifest!;
        m.FacesLeft.ShouldBeFalse();
        m.Name.ShouldBeNull();
        m.Animations["idle"].Loop.ShouldBeTrue();
    }

    [Fact]
    public void ResolveAnimation_falls_back_to_idle()
    {
        WriteValidPack();
        var m = Run().Manifest!;
        var lp = new LoadedPack(Pack, "p", m, false, new Dictionary<string, int>());
        lp.ResolveAnimation("idle").ShouldBe("idle");
        lp.ResolveAnimation("sleep").ShouldBe("idle");
        var m2 = m with { Animations = new Dictionary<string, AnimationDef>(m.Animations) { ["sleep"] = new("s.png", 4) } };
        new LoadedPack(Pack, "p", m2, false, new Dictionary<string, int>()).ResolveAnimation("sleep").ShouldBe("sleep");
    }

    [Fact]
    public void Unknown_fields_are_ignored()
    {
        WriteManifest(Manifest(Std(), extra: "\"author\": \"me\","));
        WritePng("idle.png", 64, 64); WritePng("walk.png", 64, 64); WritePng("held.png", 64, 64);
        Run().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Missing_manifest() => ShouldHaveProblem(Run(), "pack.json");

    [Fact]
    public void Missing_folder() => ShouldHaveProblem(PackValidator.Validate(Path.Combine(_dir, "nope")), "does not exist");

    [Fact]
    public void Oversize_manifest()
    {
        File.WriteAllText(Path.Combine(Pack, "pack.json"), new string(' ', PackLimits.MaxManifestBytes + 1));
        ShouldHaveProblem(Run(), "exceeds the limit");
    }

    [Fact]
    public void Invalid_json()
    {
        WriteManifest("{ not json");
        ShouldHaveProblem(Run(), "not valid JSON");
    }

    [Fact]
    public void SchemaVersion_2_accepted()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(), version: 2));
        var r = Run();
        r.Problems.ShouldBeEmpty();
        r.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void SchemaVersion_3_and_0_rejected(int version)
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(), version: version));
        var r = Run();
        ShouldHaveProblem(r, $"schemaVersion {version} is not supported (this app reads versions 1 and 2)");
    }

    [Fact]
    public void V1_pack_with_96px_frames_is_still_valid()
    {
        // Documents D-11: only v2 is fixed at 64 px; v1 keeps the old 1..128 rule.
        WriteManifest(Manifest(Std(), version: 1, fw: 96, fh: 96));
        WritePng("idle.png", 96, 96); WritePng("walk.png", 192, 96); WritePng("held.png", 96, 96);
        Run().Problems.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("idle")]
    [InlineData("walk")]
    [InlineData("held")]
    public void Missing_required_animation(string missing)
    {
        WriteValidPack();
        var all = new Dictionary<string, string> { ["idle"] = Anim("idle.png"), ["walk"] = Anim("walk.png"), ["held"] = Anim("held.png") };
        all.Remove(missing);
        WriteManifest(Manifest("{" + string.Join(",", all.Select(kv => $"\"{kv.Key}\": {kv.Value}")) + "}"));
        ShouldHaveProblem(Run(), $"\"{missing}\" is missing");
    }

    [Fact]
    public void FrameWidth_129_rejected()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(), fw: 129));
        ShouldHaveProblem(Run(), "frameWidth 129");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("61")]
    public void Bad_fps(string fps)
    {
        WriteValidPack();
        WriteManifest(Manifest($"{{ \"idle\": {Anim("idle.png", fps)}, \"walk\": {Anim("walk.png")}, \"held\": {Anim("held.png")} }}"));
        ShouldHaveProblem(Run(), "fps");
    }

    [Fact]
    public void Thirty_three_frames_rejected()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(), fw: 8, fh: 64));
        WritePng("idle.png", 8 * 33, 64);
        WritePng("walk.png", 8, 64); WritePng("held.png", 8, 64);
        ShouldHaveProblem(Run(), "33 frames exceeds the limit of 32");
    }

    [Fact]
    public void Sheet_wider_than_2048_rejected()
    {
        WriteValidPack();
        WritePng("walk.png", 2112, 64);
        ShouldHaveProblem(Run(), "exceeds the limit of 2048");
    }

    [Theory]
    [InlineData("../x.png")]
    [InlineData("C:\\x.png")]
    [InlineData("\\\\server\\share\\x.png")]
    [InlineData("/abs.png")]
    [InlineData("sub/../../x.png")]
    [InlineData("idle.txt")]
    [InlineData("missing.png")]
    public void Bad_paths_rejected(string file)
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(idle: file)));
        var r = Run();
        r.IsValid.ShouldBeFalse();
        r.Problems.ShouldNotBeEmpty();
    }

    [Fact]
    public void Text_renamed_to_png_rejected()
    {
        WriteValidPack();
        File.WriteAllText(Path.Combine(Pack, "idle.png"), "this is definitely not a png file at all");
        ShouldHaveProblem(Run(), "not a PNG");
    }

    [Fact]
    public void Wrong_height_rejected()
    {
        WriteValidPack();
        WritePng("idle.png", 128, 32);
        ShouldHaveProblem(Run(), "height 32");
    }

    [Fact]
    public void Width_not_multiple_rejected()
    {
        WriteValidPack();
        WritePng("idle.png", 100, 64);
        ShouldHaveProblem(Run(), "whole multiple");
    }

    [Fact]
    public void File_over_1MB_rejected()
    {
        WriteValidPack();
        File.WriteAllBytes(Path.Combine(Pack, "idle.png"), new byte[PackLimits.MaxFileBytes + 1]);
        ShouldHaveProblem(Run(), "idle.png");
    }

    [Fact]
    public void Multiple_problems_returned_manifest_level_first()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(idle: "missing.png"), version: 3));
        var r = Run();
        r.Problems.Count.ShouldBeGreaterThanOrEqualTo(2);
        r.Problems[0].Path.ShouldBe("pack.json");
    }

    [Fact]
    public void Missing_animations_does_not_throw()
    {
        WriteManifest("{ \"schemaVersion\": 1, \"frameWidth\": 64, \"frameHeight\": 64 }");
        ShouldHaveProblem(Run(), "animations");
    }

    [Fact]
    public void Null_animations_does_not_throw()
    {
        WriteManifest("{ \"schemaVersion\": 1, \"frameWidth\": 64, \"frameHeight\": 64, \"animations\": null }");
        ShouldHaveProblem(Run(), "animations");
    }

    [Fact]
    public void Null_animation_entry_does_not_throw()
    {
        WriteValidPack();
        WriteManifest(Manifest("{ \"idle\": null, \"walk\": " + Anim("walk.png") + ", \"held\": " + Anim("held.png") + " }"));
        ShouldHaveProblem(Run(), "idle");
    }

    [Fact]
    public void Null_or_missing_file_does_not_throw()
    {
        WriteValidPack();
        WriteManifest(Manifest("{ \"idle\": { \"file\": null, \"fps\": 8 }, \"walk\": { \"fps\": 8 }, \"held\": " + Anim("held.png") + " }"));
        var r = Run();
        ShouldHaveProblem(r, "has no file");
        r.Problems.Count(p => p.Message.Contains("has no file")).ShouldBe(2);
    }

    [Fact]
    public void Colon_stream_path_rejected()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(idle: "idle.png:stream")));
        ShouldHaveProblem(Run(), "':'");
    }

    [Fact]
    public void Nul_char_path_rejected()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(idle: "idle\u0000.png")));
        ShouldHaveProblem(Run(), "control character");
    }

    [Fact]
    public void Long_path_rejected()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(idle: new string('a', 300) + ".png")));
        ShouldHaveProblem(Run(), "260");
    }

    [Fact]
    public void Validation_does_not_modify_directory()
    {
        WriteValidPack();
        WriteManifest(Manifest(Std(idle: "../x.png"), version: 2));
        string Snapshot() => string.Join("\n", Directory.GetFileSystemEntries(Pack, "*", SearchOption.AllDirectories)
            .OrderBy(x => x).Select(x => x + "|" + (File.Exists(x) ? new FileInfo(x).Length + "|" + new FileInfo(x).LastWriteTimeUtc.Ticks : "d")));
        var before = Snapshot();
        Run();
        Snapshot().ShouldBe(before);
    }

    private static bool TryJunction(string link, string target)
    {
        try
        {
            var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = Process.Start(psi)!;
            p.WaitForExit(10000);
            return p.ExitCode == 0 && Directory.Exists(link);
        }
        catch { return false; }
    }

    [Fact]
    public void Junction_below_root_pointing_outside_rejected()
    {
        if (!OperatingSystem.IsWindows()) return;
        WriteValidPack();
        var outside = Path.Combine(_dir, "outside");
        Directory.CreateDirectory(outside);
        File.WriteAllBytes(Path.Combine(outside, "evil.png"), Png(64, 64));
        if (!TryJunction(Path.Combine(Pack, "link"), outside)) return; // junction creation not possible here
        WriteManifest(Manifest(Std(idle: "link/evil.png")));
        ShouldHaveProblem(Run(), "links");
    }

    [Fact]
    public void Root_that_is_a_junction_to_valid_pack_accepted()
    {
        if (!OperatingSystem.IsWindows()) return;
        WriteValidPack();
        var link = Path.Combine(_dir, "rootlink");
        if (!TryJunction(link, Pack)) return;
        PackValidator.Validate(link).Problems.ShouldBeEmpty();
    }

    [Fact]
    public void File_symlink_rejected()
    {
        WriteValidPack();
        var target = Path.Combine(_dir, "target.png");
        File.WriteAllBytes(target, Png(64, 64));
        var link = Path.Combine(Pack, "idle.png");
        File.Delete(link);
        try { File.CreateSymbolicLink(link, target); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException) { return; }
        ShouldHaveProblem(Run(), "links");
    }
}
