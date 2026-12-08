using System.Text.RegularExpressions;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using DesktopPet.PackTool;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public sealed class PackToolPreviewTests : IDisposable
{
    private readonly string _dir = PackFixtures.NewTempDir();

    public void Dispose() => PackFixtures.Delete(_dir);

    private static LoadedPack Load(string dir)
    {
        var check = PackCheck.Run(dir);
        check.Ok.ShouldBeTrue(string.Join(" | ", check.Problems.Select(p => p.Message)));
        return check.Pack!;
    }

    private static string ExamplePack => Path.Combine(PackFixtures.RepoRoot(), "examples", "example-pack");

    /// <summary>v2 pack: idle has two neutral entries and one sad entry; turn has a sad entry only.</summary>
    private string VariantPack()
    {
        var dir = Path.Combine(_dir, "variants");
        Directory.CreateDirectory(dir);
        var animations =
            $"{{ \"idle\": {PackFixtures.Anim("idle.png")}, \"walk\": {PackFixtures.Anim("walk.png")}, \"held\": {PackFixtures.Anim("held.png")}, " +
            $"\"idle_b\": {PackFixtures.Anim("idle.png", "4")}, \"idle_sad\": {PackFixtures.Anim("held.png", "2")} }}";
        var variants =
            "\"variants\": { \"idle\": [ { \"animation\": \"idle\", \"weight\": 3 }, { \"animation\": \"idle_b\", \"weight\": 7 }, " +
            "{ \"animation\": \"idle_sad\", \"emotion\": \"sad\", \"weight\": 5 }, { \"animation\": \"idle\", \"emotion\": \"zorbly\" } ], " +
            "\"turn\": [ { \"animation\": \"idle_sad\", \"emotion\": \"sad\" } ] },";
        PackFixtures.WriteValidPack(dir, 2);
        PackFixtures.WriteManifest(dir, PackFixtures.Manifest(animations, 2, extra: variants));
        return dir;
    }

    private static PreviewCell Cell(PreviewData data, string action, Emotion emotion) =>
        data.Cells.Single(c => c.Action == action && c.Emotion == emotion);

    [Fact]
    public void Model_has_every_action_for_every_emotion_in_a_stable_order()
    {
        var data = PreviewModel.Build(Load(ExamplePack));

        data.Cells.Count.ShouldBe(225);
        var expected = ActionNames.All.Order(StringComparer.Ordinal)
            .SelectMany(a => Enum.GetValues<Emotion>().Select(e => (a, e))).ToList();
        data.Cells.Select(c => (c.Action, c.Emotion)).ToList().ShouldBe(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_cell_equals_a_direct_runtime_resolution(bool variants)
    {
        var pack = Load(variants ? VariantPack() : ExamplePack);

        foreach (var cell in PreviewModel.Build(pack).Cells)
        {
            var direct = AnimationChains.ForAction(pack, cell.Action, cell.Emotion, new VariantPicker(new Random(0)));
            cell.Choice.ShouldBe(direct, $"{cell.Action} {cell.Emotion}");
        }
    }

    [Fact]
    public void Cells_are_labelled_from_the_manifest()
    {
        var data = PreviewModel.Build(Load(VariantPack()));

        Cell(data, "idle", Emotion.Sad).Label.ShouldBe("emotion variant");
        Cell(data, "idle", Emotion.Happy).Label.ShouldBe("neutral variant");
        Cell(data, "idle", Emotion.Neutral).Label.ShouldBe("neutral variant");
        Cell(data, "walk", Emotion.Neutral).Label.ShouldBe("own strip");
        Cell(data, "sit", Emotion.Neutral).Label.ShouldBe("fallback: idle");
        Cell(data, "run", Emotion.Neutral).Label.ShouldBe("fallback: walk (x1.6 fps)");
        Cell(data, "sleep", Emotion.Neutral).Label.ShouldBe("fallback: idle (held first frame)");
        Cell(data, "turn", Emotion.Sad).Label.ShouldBe("emotion variant");
        foreach (var emotion in Enum.GetValues<Emotion>().Where(e => e != Emotion.Sad))
        {
            Cell(data, "turn", emotion).Label.ShouldBe("skipped");
            Cell(data, "turn", emotion).Choice.ShouldBeNull();
        }
    }

    [Fact]
    public void Cells_list_every_candidate_the_pet_picks_from()
    {
        var data = PreviewModel.Build(Load(VariantPack()));

        Cell(data, "idle", Emotion.Happy).Candidates.Select(c => (c.Animation, c.Weight)).ToList()
            .ShouldBe(new[] { ("idle", 3), ("idle_b", 7) });
        Cell(data, "idle", Emotion.Sad).Candidates.Select(c => (c.Animation, c.Weight)).ToList()
            .ShouldBe(new[] { ("idle_sad", 5) });
        Cell(data, "walk", Emotion.Neutral).Candidates.ShouldBeEmpty();
    }

    [Fact]
    public void Variant_list_holds_every_kept_manifest_entry()
    {
        var data = PreviewModel.Build(Load(VariantPack()));

        data.Variants.Select(v => (v.Action, v.Emotion, v.Animation, v.Weight)).ToList().ShouldBe(new[]
        {
            ("idle", "neutral", "idle", 3),
            ("idle", "neutral", "idle_b", 7),
            ("idle", "sad", "idle_sad", 5),
            ("turn", "sad", "idle_sad", 1),
        });
        PreviewModel.Build(Load(ExamplePack)).Variants.ShouldBeEmpty();
    }

    private static (int Code, string Out, string Err) Cli(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = PackToolCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private string GoodPack(string folder = "good", string extra = "")
    {
        var dir = Path.Combine(_dir, folder);
        Directory.CreateDirectory(dir);
        PackFixtures.WriteValidPack(dir);
        if (extra.Length > 0)
            PackFixtures.WriteManifest(dir, PackFixtures.Manifest(PackFixtures.StandardAnimations(), extra: extra));
        return dir;
    }

    private string Render(string packDir)
    {
        var file = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".html");
        var r = Cli("preview", packDir, "--out", file);
        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain(file);
        return File.ReadAllText(file);
    }

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    /// <summary>The CSS body of the first rule for a selector.</summary>
    private static string Rule(string html, string selector)
    {
        var start = html.IndexOf("\n" + selector + "{", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, selector);
        var open = start + selector.Length + 2;
        return html[open..html.IndexOf('}', open)];
    }

    /// <summary>The class list of the thumbnail in one table cell, or empty when the cell has none.</summary>
    private static string Thumb(string html, string action, Emotion emotion)
    {
        var id = $"id=\"c-{action}-{emotion.ToString().ToLowerInvariant()}\"";
        var start = html.IndexOf(id, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, id);
        var cell = html[start..html.IndexOf("</td>", start, StringComparison.Ordinal)];
        var match = Regex.Match(cell, "<div class=\"([^\"]*)\"");
        return match.Success ? match.Groups[1].Value : "";
    }

    /// <summary>Joined CSS of every class on an element.</summary>
    private static string Styles(string html, string classes) =>
        string.Join(";", classes.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(c => c != "sprite").Select(c => Rule(html, "." + c)));

    [Fact]
    public void Preview_writes_one_page_with_every_strip_action_and_emotion()
    {
        var html = Render(ExamplePack);

        html.Split('\n')[1].ShouldBe("<!-- DesktopPet.PackTool preview -->");
        Count(html, "data:image/png;base64,").ShouldBe(4);
        html.ShouldContain(Convert.ToBase64String(File.ReadAllBytes(Path.Combine(ExamplePack, "walk.png"))));
        html.ShouldContain("steps(");
        foreach (var action in ActionNames.All)
            html.ShouldContain($">{action}<");
        foreach (var emotion in Enum.GetValues<Emotion>())
            html.ShouldContain($">{emotion.ToString().ToLowerInvariant()}<");
        Count(html, "<td id=\"c-").ShouldBe(225);
        html.ShouldContain("Variant candidates");
    }

    [Fact]
    public void Animations_run_at_the_runtime_speed_and_held_cells_do_not_move()
    {
        var dir = GoodPack(); // walk: 4 frames at 8 fps
        PackFixtures.WritePng(Path.Combine(dir, "idle.png"), 256, 64);

        var html = Render(dir);

        var walk = Styles(html, Thumb(html, "walk", Emotion.Neutral));
        walk.ShouldContain(" 0.5s steps(4) infinite");
        walk.ShouldContain("data:image/png;base64,");
        var run = Styles(html, Thumb(html, "run", Emotion.Neutral)); // walk x 1.6 fps
        run.ShouldContain(" 0.3125s steps(4) infinite");
        var held = Styles(html, Thumb(html, "sleep", Emotion.Neutral)); // idle, held first frame
        held.ShouldNotContain("animation");
        held.ShouldContain("background-position:0 0");
        Thumb(html, "turn", Emotion.Neutral).ShouldBeEmpty();
        html.ShouldContain("skipped");
        html.ShouldContain("fallback: walk (x1.6 fps)");
    }

    [Fact]
    public void Static_strips_warnings_ignored_count_and_candidates_are_shown()
    {
        var dir = VariantPack();
        PackFixtures.WritePng(Path.Combine(dir, "walk.png"), 256, 64,
            (x, y) => x == 70 && y == 20 ? new SkiaSharp.SKColor(200, 100, 50, 100) : PackFixtures.Block(x, y));

        var html = Render(dir);

        html.ShouldContain("WARNING walk.png: soft alpha");
        html.ShouldContain("Ignored variant entries: 1");
        html.ShouldNotContain("zorbly");
        html.ShouldContain("idle (weight 3), idle_b (weight 7)");
        html.ShouldContain("8 fps, 4 frames, loops");
        Regex.Matches(html, "<div class=\"sprite s\\d+ w\\d+\"").Count.ShouldBe(5);
        html.ShouldContain("width:256px");
    }

    [Fact]
    public void Non_looping_animation_is_labelled_plays_once()
    {
        var dir = GoodPack();
        PackFixtures.WriteManifest(dir, PackFixtures.Manifest(
            $"{{ \"idle\": {PackFixtures.Anim("idle.png")}, \"walk\": {{ \"file\": \"walk.png\", \"fps\": 8, \"loop\": false }}, \"held\": {PackFixtures.Anim("held.png")} }}"));

        Render(dir).ShouldContain("8 fps, 4 frames, plays once");
    }

    [Fact]
    public void Author_text_is_only_ever_escaped()
    {
        var dir = GoodPack("hostile", "\"name\": \"<script>&\\\"'\\u202e\",");

        var html = Render(dir);

        html.ShouldContain("&lt;script&gt;&amp;&quot;&#39;?");
        html.ShouldNotContain("<script");
        html.ShouldNotContain("\u202e");
    }

    [Fact]
    public void Page_has_no_script_and_no_external_reference()
    {
        var html = Render(VariantPack());

        html.ShouldNotContain("<script", Case.Insensitive);
        html.ShouldNotContain("href=", Case.Insensitive);
        html.ShouldNotContain("<link", Case.Insensitive);
        html.ShouldNotContain("src=", Case.Insensitive);
        html.ShouldNotContain("@import", Case.Insensitive);
        Count(html, "url(").ShouldBeGreaterThan(0);
        Count(html, "url(data:").ShouldBe(Count(html, "url("));
        html.ShouldContain("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; img-src data:; style-src 'unsafe-inline'\">");
    }

    [Fact]
    public void Invalid_pack_prints_the_problems_and_writes_nothing()
    {
        var dir = GoodPack("broken");
        File.Delete(Path.Combine(dir, "walk.png"));
        var file = Path.Combine(_dir, "broken.html");

        var r = Cli("preview", dir, "--out", file);

        r.Code.ShouldBe(1);
        r.Out.ShouldContain("ERROR walk.png: file is missing");
        r.Out.ShouldContain("fix:");
        File.Exists(file).ShouldBeFalse();
        Cli(dir).Code.ShouldBe(1);
        File.Exists(Path.Combine(_dir, "broken-preview.html")).ShouldBeFalse();
    }

    [Fact]
    public void A_single_existing_folder_runs_preview_into_a_sibling_file()
    {
        var dir = GoodPack("my skin");

        var r = Cli(dir + Path.DirectorySeparatorChar);

        r.Code.ShouldBe(0, r.Out + r.Err);
        var expected = Path.Combine(_dir, "my skin-preview.html");
        File.Exists(expected).ShouldBeTrue();
        r.Out.ShouldContain(expected);
        Directory.EnumerateFiles(dir, "*.html").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("my notes")]
    [InlineData("<!DOCTYPE html>\n<html></html>")]
    [InlineData("")]
    public void A_file_that_is_not_a_preview_is_never_overwritten(string content)
    {
        var dir = GoodPack();
        var file = Path.Combine(_dir, "keep.html");
        File.WriteAllText(file, content);

        var r = Cli("preview", dir, "--out", file);

        r.Code.ShouldBe(1);
        r.Out.ShouldContain("not overwritten");
        File.ReadAllText(file).ShouldBe(content);
    }

    [Fact]
    public void The_manifest_cannot_be_overwritten_through_out()
    {
        var dir = GoodPack();
        var manifest = Path.Combine(dir, "pack.json");
        var before = File.ReadAllText(manifest);

        Cli("preview", dir, "--out", manifest).Code.ShouldBe(1);

        File.ReadAllText(manifest).ShouldBe(before);
    }

    [Fact]
    public void A_previous_preview_is_replaced()
    {
        var dir = GoodPack();
        var file = Path.Combine(_dir, "again.html");
        Cli("preview", dir, "--out", file).Code.ShouldBe(0);
        var first = File.ReadAllText(file);
        File.AppendAllText(file, "stale tail");

        Cli("preview", dir, "--out", file).Code.ShouldBe(0);

        File.ReadAllText(file).ShouldBe(first);
    }

    [Theory]
    [InlineData("preview")]
    [InlineData("preview", " ")]
    [InlineData("preview", "a", "--out")]
    [InlineData("preview", "a", "--out", " ")]
    [InlineData("preview", "a", "--nope", "b")]
    [InlineData("no-such-folder-for-drag-and-drop")]
    public void Wrong_preview_usage_exits_2(params string[] args)
    {
        var r = Cli(args);

        r.Code.ShouldBe(2);
        r.Err.ShouldContain("preview <folder> [--out <file>]");
    }

    [Fact]
    public void Command_dispatch_never_reads_input_or_starts_a_process()
    {
        var tool = Path.Combine(PackFixtures.RepoRoot(), "tools", "DesktopPet.PackTool");
        foreach (var file in Directory.EnumerateFiles(tool, "*.cs"))
        {
            var text = File.ReadAllText(file);
            text.ShouldNotContain("Process.Start");
            text.ShouldNotContain("ProcessStartInfo");
            if (Path.GetFileName(file) != "PackToolProgram.cs")
                Regex.IsMatch(text, @"\bConsole\.\w").ShouldBeFalse(file);
        }
    }
}
