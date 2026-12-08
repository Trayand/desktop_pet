using DesktopPet.Core.Packs;
using DesktopPet.PackTool;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public sealed class PackToolValidateTests : IDisposable
{
    private readonly string _dir = PackFixtures.NewTempDir();

    public void Dispose() => PackFixtures.Delete(_dir);

    private static (int Code, string Out, string Err) Cli(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = PackToolCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private string NewPack(string name)
    {
        var dir = Path.Combine(_dir, name);
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Valid_synthetic_pack_exits_0_and_prints_OK(int schemaVersion)
    {
        PackFixtures.WriteValidPack(_dir, schemaVersion);

        var r = Cli("validate", _dir);

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain("OK");
        r.Out.ShouldNotContain("ERROR");
        var check = PackCheck.Run(_dir);
        check.Ok.ShouldBeTrue();
        check.Pack.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("assets/builtin-pack")]
    [InlineData("examples/example-pack")]
    public void Shipped_packs_pass_without_warnings(string relative)
    {
        var dir = relative.StartsWith("assets/", StringComparison.Ordinal)
            ? Path.Combine(AppContext.BaseDirectory, relative)
            : Path.Combine(PackFixtures.RepoRoot(), relative);

        var r = Cli("validate", dir);

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldNotContain("WARNING");
        PackCheck.Run(dir).Problems.ShouldBeEmpty();
    }

    [Fact]
    public void Candidate_v2_pack_has_zero_errors()
    {
        var r = Cli("validate", Path.Combine(PackFixtures.RepoRoot(), "assets", "builtin-pack-v2"));

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldNotContain("ERROR");
    }

    [Fact]
    public void Truncated_png_body_passes_the_validator_but_fails_the_check()
    {
        PackFixtures.WriteValidPack(_dir);
        var walk = Path.Combine(_dir, "walk.png");
        PackFixtures.Truncate(walk, (int)(new FileInfo(walk).Length / 2));

        PackValidator.Validate(_dir).IsValid.ShouldBeTrue();
        var check = PackCheck.Run(_dir);
        check.Ok.ShouldBeFalse();
        check.Pack.ShouldBeNull();
        var problem = check.Problems.ShouldHaveSingleItem();
        problem.File.ShouldBe("walk.png");
        problem.Message.ShouldStartWith("PNG could not be fully decoded");
        problem.Message.ShouldNotContain(_dir);

        var r = Cli("validate", _dir);
        r.Code.ShouldBe(1);
        r.Out.ShouldContain("ERROR walk.png: PNG could not be fully decoded");
        r.Out.ShouldNotContain(_dir);
    }

    [Fact]
    public void Every_problem_is_printed_not_only_the_first()
    {
        PackFixtures.WriteManifest(_dir, PackFixtures.Manifest($"{{ \"idle\": {PackFixtures.Anim("idle.png", "0")} }}"));
        PackFixtures.WritePng(Path.Combine(_dir, "idle.png"), 64, 64);

        var r = Cli("validate", _dir);

        r.Code.ShouldBe(1);
        r.Out.ShouldContain("required animation \"walk\" is missing");
        r.Out.ShouldContain("required animation \"held\" is missing");
        r.Out.ShouldContain("fps 0");
        r.Out.Split('\n').Count(l => l.StartsWith("ERROR ", StringComparison.Ordinal)).ShouldBe(3);
        r.Out.Split('\n').Count(l => l.StartsWith("  fix: ", StringComparison.Ordinal)).ShouldBe(3);
        r.Out.ShouldContain("3 problem(s)");
    }

    [Fact]
    public void Check_reports_every_runtime_validator_problem()
    {
        var noManifest = NewPack("no-manifest");
        var badJson = NewPack("bad-json");
        PackFixtures.WriteManifest(badJson, "{ not json");
        var missingRequired = NewPack("missing-required");
        PackFixtures.WriteManifest(missingRequired, PackFixtures.Manifest($"{{ \"idle\": {PackFixtures.Anim("idle.png")} }}"));
        var escaping = NewPack("escaping");
        PackFixtures.WriteValidPack(escaping);
        PackFixtures.WriteManifest(escaping, PackFixtures.Manifest(
            $"{{ \"idle\": {PackFixtures.Anim("../idle.png")}, \"walk\": {PackFixtures.Anim("nope.png")}, \"held\": {PackFixtures.Anim("held.png")} }}"));
        var badSize = NewPack("bad-size");
        PackFixtures.WriteValidPack(badSize);
        PackFixtures.WritePng(Path.Combine(badSize, "idle.png"), 100, 48);

        foreach (var dir in new[] { noManifest, badJson, missingRequired, escaping, badSize, Path.Combine(_dir, "absent") })
        {
            var runtime = PackValidator.Validate(dir);
            runtime.Problems.ShouldNotBeEmpty(dir);
            var check = PackCheck.Run(dir);
            check.Ok.ShouldBeFalse(dir);
            var reported = check.Problems.Select(p => (p.File, p.Message)).ToList();
            foreach (var p in runtime.Problems)
                reported.ShouldContain((p.Path, p.Message));
        }
    }

    [Fact]
    public void Check_never_writes_into_the_pack_folder()
    {
        PackFixtures.WriteValidPack(_dir, 2);
        string[] Snapshot() => Directory.EnumerateFileSystemEntries(_dir, "*", SearchOption.AllDirectories)
            .Select(f => f + "|" + File.GetLastWriteTimeUtc(f).Ticks).Order(StringComparer.Ordinal).ToArray();
        var before = Snapshot();

        Cli("validate", _dir);

        Snapshot().ShouldBe(before);
    }

    private const string GenericFix = "See docs/SKIN-PACKS.md";

    /// <summary>Breaks a good pack in one way per case, so the hints are matched against the validator's real wording.</summary>
    private string BrokenPack(string kind)
    {
        var dir = NewPack(kind);
        PackFixtures.WriteValidPack(dir);
        string Idle(string file = "idle.png", string fps = "8") =>
            $"{{ \"idle\": {PackFixtures.Anim(file, fps)}, \"walk\": {PackFixtures.Anim("walk.png")}, \"held\": {PackFixtures.Anim("held.png")} }}";
        void Manifest(string animations, int version = 1, int size = 64, string extra = "") =>
            PackFixtures.WriteManifest(dir, PackFixtures.Manifest(animations, version, size, size, extra));
        string Variants(string entry) => $"\"variants\": {{ \"idle\": [ {entry} ] }},";

        switch (kind)
        {
            case "required": Manifest($"{{ \"idle\": {PackFixtures.Anim("idle.png")} }}"); break;
            case "schema": Manifest(Idle(), version: 3); break;
            case "frame-size": Manifest(Idle(), size: 200); break;
            case "v2-size": Manifest(Idle(), version: 2, size: 32); break;
            case "fps": Manifest(Idle(fps: "0")); break;
            case "height": PackFixtures.WritePng(Path.Combine(dir, "idle.png"), 64, 48); break;
            case "width": PackFixtures.WritePng(Path.Combine(dir, "idle.png"), 100, 64); break;
            case "dotdot": Manifest(Idle("../idle.png")); break;
            case "colon": Manifest(Idle("c:idle.png")); break;
            case "not-png-name": Manifest(Idle("idle.bmp")); break;
            case "missing": Manifest(Idle("nope.png")); break;
            case "not-png-data": File.WriteAllText(Path.Combine(dir, "idle.png"), "this is plain text, not an image"); break;
            case "too-large": File.WriteAllBytes(Path.Combine(dir, "idle.png"), new byte[PackLimits.MaxFileBytes + 1]); break;
            case "too-many-frames":
                Manifest(Idle(), size: 32);
                PackFixtures.WritePng(Path.Combine(dir, "idle.png"), 32 * 33, 32);
                break;
            case "rest-fps": Manifest(Idle(fps: "20"), version: 2); break;
            case "weight": Manifest(Idle(), version: 2, extra: Variants("{ \"animation\": \"idle\", \"weight\": 500 }")); break;
            case "undeclared": Manifest(Idle(), version: 2, extra: Variants("{ \"animation\": \"ghost\" }")); break;
            case "json": PackFixtures.WriteManifest(dir, "{ not json"); break;
            default: throw new ArgumentException(kind);
        }
        return dir;
    }

    [Theory]
    [InlineData("required", "required animation", "idle, walk and held")]
    [InlineData("schema", "is not supported", "schemaVersion to 1 or 2")]
    [InlineData("frame-size", "frameWidth 200", "at most 128 x 128")]
    [InlineData("v2-size", "schemaVersion 2 requires", "64 x 64")]
    [InlineData("fps", "fps 0", "fps above 0")]
    [InlineData("height", "does not match frameHeight", "height equal frameHeight")]
    [InlineData("width", "is not a whole multiple", "multiple of frameWidth")]
    [InlineData("dotdot", "must not contain '..'", "inside the pack folder")]
    [InlineData("colon", "must not contain ':'", "relative file name")]
    [InlineData("not-png-name", "file must be a .png", "Export as PNG")]
    [InlineData("missing", "file is missing", "file name and path")]
    [InlineData("not-png-data", "is not a PNG image", "real PNG")]
    [InlineData("too-large", "bytes, exceeds the limit", "smaller")]
    [InlineData("too-many-frames", "frames exceeds", "fewer frames")]
    [InlineData("rest-fps", "is used for resting", "12 or lower")]
    [InlineData("weight", "variant weight", "from 1 to 100")]
    [InlineData("undeclared", "which is not declared", "under animations")]
    [InlineData("json", "is not valid JSON", "JSON syntax")]
    public void Every_common_validator_message_has_a_specific_fix(string kind, string message, string fix)
    {
        var check = PackCheck.Run(BrokenPack(kind));

        var problem = check.Problems.FirstOrDefault(p => p.Message.Contains(message, StringComparison.Ordinal));
        problem.ShouldNotBeNull(string.Join(" | ", check.Problems.Select(p => p.Message)));
        problem.Fix.ShouldContain(fix);
        problem.Fix.ShouldNotContain(GenericFix);
    }

    [Fact]
    public void Unmatched_message_gets_the_generic_fix() =>
        FixHints.For(new PackProblem("pack", "something nobody has seen before")).ShouldBe(GenericFix);

    [Fact]
    public void Decode_failure_suggests_exporting_again()
    {
        PackFixtures.WriteValidPack(_dir);
        var walk = Path.Combine(_dir, "walk.png");
        PackFixtures.Truncate(walk, (int)(new FileInfo(walk).Length / 2));

        PackCheck.Run(_dir).Problems.ShouldHaveSingleItem().Fix
            .ShouldBe("Re-export the PNG; the file is damaged or truncated");
    }

    [Fact]
    public void Unknown_emotion_entry_is_counted_and_never_echoed()
    {
        PackFixtures.WriteValidPack(_dir, 2);
        PackFixtures.WriteManifest(_dir, PackFixtures.Manifest(PackFixtures.StandardAnimations(), 2,
            extra: "\"variants\": { \"idle\": [ { \"animation\": \"idle\", \"emotion\": \"zorbly\" } ] },"));

        var r = Cli("validate", _dir);

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain("Ignored variant entries: 1");
        r.Out.ShouldNotContain("zorbly");
    }

    [Fact]
    public void Ignored_count_line_is_printed_even_when_zero()
    {
        PackFixtures.WriteValidPack(_dir);

        Cli("validate", _dir).Out.ShouldContain("Ignored variant entries: 0");
    }

    [Fact]
    public void Soft_alpha_is_a_warning_that_does_not_fail_the_pack()
    {
        PackFixtures.WriteValidPack(_dir);
        PackFixtures.WritePng(Path.Combine(_dir, "walk.png"), 256, 64,
            (x, y) => x == 70 && y == 20 ? new SkiaSharp.SKColor(200, 100, 50, 100) : PackFixtures.Block(x, y));

        var check = PackCheck.Run(_dir);
        check.Ok.ShouldBeTrue();
        check.SoftAlphaFiles.ShouldBe(new[] { "walk.png" });

        var r = Cli("validate", _dir);
        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.Split('\n').Count(l => l.StartsWith("WARNING ", StringComparison.Ordinal)).ShouldBe(1);
        r.Out.ShouldContain("WARNING walk.png: soft alpha (the pet window needs alpha 0 or 255)");
        r.Out.ShouldContain("fix: threshold alpha at 128 and export again");
    }

    [Fact]
    public void Author_text_is_cleaned_and_truncated_before_printing()
    {
        PackFixtures.WriteValidPack(_dir);
        var name = "bad\\u0007\\u001b[31m\\u009b" + new string('x', 400);
        PackFixtures.WriteManifest(_dir, PackFixtures.Manifest(
            $"{{ \"idle\": {PackFixtures.Anim("idle.png")}, \"walk\": {PackFixtures.Anim("walk.png")}, \"held\": {PackFixtures.Anim("held.png")}, \"{name}\": {PackFixtures.Anim("idle.png")} }}"));

        var r = Cli("validate", _dir);

        r.Code.ShouldBe(1);
        r.Out.ShouldContain("bad??[31m?xxx");
        r.Out.Any(c => char.IsControl(c) && c is not '\r' and not '\n').ShouldBeFalse();
        var line = r.Out.Split('\n').Single(l => l.StartsWith("ERROR ", StringComparison.Ordinal)).TrimEnd('\r');
        line.Length.ShouldBeLessThanOrEqualTo("ERROR pack.json: ".Length + 200);
    }

    [Theory]
    [InlineData()]
    [InlineData("frobnicate", "x")]
    [InlineData("validate")]
    [InlineData("validate", " ")]
    [InlineData("validate", "a", "b")]
    public void Wrong_usage_exits_2_with_usage_text(params string[] args)
    {
        var r = Cli(args);

        r.Code.ShouldBe(2);
        r.Err.ShouldContain("Usage:");
        r.Err.ShouldContain("validate <folder>");
    }
}
