using System.Text;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>The three required animations translate into a valid pack and every loss is listed (D-08, D-10, D-13).</summary>
public sealed class ShimejiTranslatorTests : IDisposable
{
    private const string Statement =
        "Movement and behaviour order come from Desktop Pet, not the original. Scripts and conditions are never run. " +
        "Emotions are not imported.";

    private static readonly string[] Images = { "shime1.png", "shime2.png", "shime3.png", "shime4.png" };

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-shimeji-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static ShimejiPose Pose(string? image = "/shime1.png", int? duration = 4, int? x = 64, int? y = 128)
        => new(image, x, y, duration);

    private static ShimejiAnimation Block(params ShimejiPose[] poses) => new(false, poses);

    private static ShimejiAnimation Conditioned(params ShimejiPose[] poses) => new(true, poses);

    private static ShimejiAction Action(string name, params ShimejiAnimation[] blocks)
        => new(name, "Stay", false, false, blocks);

    private static ShimejiAction Stand => Action("Stand", Block(Pose()));

    private static ShimejiAction Walk => Action("Walk", Block(Pose("/shime2.png"), Pose("/shime3.png")));

    private static ShimejiAction Dragged => Action("Dragged", Block(Pose("/shime4.png")));

    private static ShimejiTranslation Run(params ShimejiAction[] actions) => Translate(actions);

    private static ShimejiTranslation Translate(
        IReadOnlyList<ShimejiAction> actions,
        ShimejiBehaviors? behaviors = null,
        string packName = "Synthetic",
        int tickMs = 40,
        bool facesLeft = true,
        int expressions = 0,
        int duplicates = 0)
        => ShimejiTranslator.Translate(new ShimejiTranslateInput(
            new ShimejiActions(actions, expressions, duplicates), behaviors, Images, packName, tickMs, facesLeft));

    private static IEnumerable<ReportLine> Lines(ShimejiTranslation result, ReportKind kind, string subject)
        => result.Report.Lines.Where(l => l.Kind == kind && l.Subject == subject);

    private static PlannedStrip Strip(ShimejiTranslation result, string name) => result.Strips.Single(s => s.Name == name);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Required_actions_become_three_strips_and_a_v2_manifest(bool facesLeft)
    {
        var result = Translate(new[] { Stand, Walk, Dragged }, facesLeft: facesLeft);
        result.Ok.ShouldBeTrue();
        result.Failure.ShouldBeNull();
        result.Strips.Select(s => s.Name).ShouldBe(new[] { "idle", "walk", "held" });
        result.Strips.Select(s => s.SourceAction).ShouldBe(new[] { "Stand", "Walk", "Dragged" });
        result.Strips.ShouldAllBe(s => s.Loop);
        Strip(result, "walk").Frames.ShouldBe(new[]
        {
            new PlannedFrame("shime2.png", 64, 128), new PlannedFrame("shime3.png", 64, 128),
        });
        Strip(result, "walk").Fps.ShouldBe(6.25);

        var manifest = result.Manifest.ShouldNotBeNull();
        manifest.SchemaVersion.ShouldBe(2);
        manifest.FrameWidth.ShouldBe(64);
        manifest.FrameHeight.ShouldBe(64);
        manifest.FacesLeft.ShouldBe(facesLeft);
        manifest.Name.ShouldBe("Synthetic");
        manifest.Variants.ShouldBeNull();
        manifest.Animations.Keys.ShouldBe(new[] { "idle", "walk", "held" });
        manifest.Animations["walk"].ShouldBe(new AnimationDef("walk.png", 6.25, true));
        foreach (var name in new[] { "Stand", "Walk", "Dragged" })
            Lines(result, ReportKind.Imported, name).ShouldHaveSingleItem();
    }

    [Fact]
    public void Source_names_match_in_any_case()
        => Run(Action("STAND", Block(Pose())), Action("walk", Block(Pose())), Action("dragged", Block(Pose()))).Ok.ShouldBeTrue();

    [Fact]
    public void Idle_prefers_stand_and_falls_back_to_stay()
    {
        var both = Run(Action("Stay", Block(Pose("/shime2.png"))), Stand, Walk, Dragged);
        Strip(both, "idle").SourceAction.ShouldBe("Stand");
        Strip(both, "idle_2").SourceAction.ShouldBe("Stay");
        Lines(both, ReportKind.Imported, "Stay").ShouldHaveSingleItem();
        Lines(both, ReportKind.Dropped, "Stay").ShouldBeEmpty();

        var stayOnly = Run(Action("Stay", Block(Pose())), Walk, Dragged);
        Strip(stayOnly, "idle").SourceAction.ShouldBe("Stay");
    }

    [Fact]
    public void Held_falls_back_to_pinched_when_dragged_has_no_usable_pose()
    {
        // A Dragged action that holds only references has no animation blocks of its own.
        var references = new ShimejiAction("Dragged", "Sequence", false, false, Array.Empty<ShimejiAnimation>());
        var result = Run(Stand, Walk, references, Action("Pinched", Block(Pose("/shime4.png"))));
        result.Ok.ShouldBeTrue();
        Strip(result, "held").SourceAction.ShouldBe("Pinched");
        Lines(result, ReportKind.Dropped, "Dragged").ShouldHaveSingleItem();
    }

    [Fact]
    public void Conditioned_block_is_skipped_for_the_first_unconditioned_one()
    {
        var walk = Action("Walk", Conditioned(Pose("/shime1.png")), Block(Pose("/shime3.png")));
        var result = Run(Stand, walk, Dragged);
        Strip(result, "walk").Frames.Single().Image.ShouldBe("shime3.png");
        Lines(result, ReportKind.Dropped, "Walk").ShouldHaveSingleItem().Reason.ShouldContain("1 conditioned");
    }

    [Fact]
    public void Action_with_only_conditioned_blocks_is_dropped_and_counted()
    {
        var sit = Action("Sit", Conditioned(Pose()), Conditioned(Pose()));
        var result = Run(Stand, Walk, Dragged, sit);
        var reason = Lines(result, ReportKind.Dropped, "Sit").ShouldHaveSingleItem().Reason;
        reason.ShouldContain("only conditioned");
        reason.ShouldContain("2");

        var required = Run(Stand, Action("Walk", Conditioned(Pose())), Dragged);
        required.Ok.ShouldBeFalse();
        Lines(required, ReportKind.Dropped, "Walk").ShouldHaveSingleItem().Reason.ShouldContain("only conditioned");
    }

    [Fact]
    public void Further_unconditioned_blocks_are_reported_as_unused()
    {
        var result = Run(Stand, Action("Walk", Block(Pose()), Block(Pose("/shime2.png"))), Dragged);
        Strip(result, "walk").Frames.Single().Image.ShouldBe("shime1.png");
        Lines(result, ReportKind.Dropped, "Walk").ShouldHaveSingleItem().Reason.ShouldContain("further");
    }

    [Theory]
    [InlineData("Embedded", true)]
    [InlineData("EMBEDDED", false)]
    [InlineData("Stay", true)]
    public void Java_backed_action_with_direct_poses_is_imported_as_approximated(string type, bool javaClass)
    {
        var walk = new ShimejiAction("Walk", type, false, javaClass, new[] { Block(Pose()) });
        var result = Run(Stand, walk, Dragged);
        result.Ok.ShouldBeTrue();
        Lines(result, ReportKind.Imported, "Walk").ShouldHaveSingleItem();
        Lines(result, ReportKind.Approximated, "Walk").ShouldContain(l => l.Reason == "Java code ignored, frames used");
    }

    [Fact]
    public void Embedded_action_without_direct_poses_is_dropped()
    {
        var fall = new ShimejiAction("Fall", "embedded", false, true, Array.Empty<ShimejiAnimation>());
        var result = Run(Stand, Walk, Dragged, fall);
        Lines(result, ReportKind.Dropped, "Fall").ShouldHaveSingleItem().Reason.ShouldBe("no direct poses (code-driven action)");
    }

    [Fact]
    public void Action_condition_is_not_evaluated_and_is_reported()
    {
        var walk = new ShimejiAction("Walk", "Move", true, false, new[] { Block(Pose()) });
        var result = Run(Stand, walk, Dragged);
        result.Ok.ShouldBeTrue();
        Lines(result, ReportKind.Approximated, "Walk").ShouldContain(l => l.Reason.Contains("condition"));
    }

    [Fact]
    public void Missing_walk_fails_with_the_accepted_names_and_a_filled_report()
    {
        var result = Run(Stand, Dragged, Action("Sit", Block(Pose())));
        result.Ok.ShouldBeFalse();
        var failure = result.Failure.ShouldNotBeNull();
        failure.ShouldContain("walk");
        failure.ShouldContain("Walk");
        result.Strips.ShouldBeEmpty();
        result.Manifest.ShouldBeNull();
        result.Report.Count(ReportKind.Imported).ShouldBe(0);
        foreach (var name in new[] { "Stand", "Dragged", "Sit" })
            Lines(result, ReportKind.Dropped, name).ShouldHaveSingleItem();
    }

    [Fact]
    public void Every_missing_requirement_is_named()
    {
        var failure = Run(Action("Sit", Block(Pose()))).Failure.ShouldNotBeNull();
        foreach (var text in new[] { "idle", "Stand", "Stay", "walk", "Walk", "held", "Dragged", "Pinched" })
            failure.ShouldContain(text);
    }

    [Fact]
    public void Unresolved_images_are_dropped_with_a_reason()
    {
        var walk = Action("Walk", Block(Pose("/nope.png"), Pose("../shime1.png"), Pose(null), Pose("/shime2.png")));
        var result = Run(Stand, walk, Dragged);
        result.Ok.ShouldBeTrue();
        Strip(result, "walk").Frames.Single().Image.ShouldBe("shime2.png");
        var reasons = Lines(result, ReportKind.Dropped, "Walk").Select(l => l.Reason).ToList();
        reasons.Count.ShouldBe(3);
        reasons[0].ShouldContain("pose 1");
        reasons[0].ShouldContain("no matching image");
        reasons[1].ShouldContain("..");
        reasons[2].ShouldContain("no image");
    }

    [Fact]
    public void Missing_duration_and_anchor_get_defaults_and_are_reported()
    {
        var walk = Action("Walk", Block(Pose(duration: null, x: null, y: null), Pose("/shime2.png", 10)));
        var result = Run(Stand, walk, Dragged);
        var strip = Strip(result, "walk");
        strip.Frames[0].ShouldBe(new PlannedFrame("shime1.png", null, null));
        // 5 default ticks and 10 ticks share a base of 5: three slots at 5 fps.
        strip.Frames.Count.ShouldBe(3);
        strip.Fps.ShouldBe(5);
        var reasons = Lines(result, ReportKind.Approximated, "Walk").Select(l => l.Reason).ToList();
        reasons.ShouldContain(r => r.Contains("duration") && r.Contains("5 ticks"));
        reasons.ShouldContain(r => r.Contains("anchor"));
    }

    [Fact]
    public void Resampled_timing_and_dropped_poses_are_reported()
    {
        var walk = Action("Walk", Block(Enumerable.Range(0, 40).Select(_ => Pose(duration: 1)).ToArray()));
        var result = Run(Stand, walk, Dragged);
        Strip(result, "walk").Frames.Count.ShouldBe(32);
        Lines(result, ReportKind.Approximated, "Walk").ShouldContain(l => l.Reason.Contains("timing"));
        Lines(result, ReportKind.Dropped, "Walk").ShouldContain(l => l.Reason.Contains("8 pose"));
    }

    [Fact]
    public void Idle_is_planned_as_a_rest_clip()
    {
        var result = Run(Action("Stand", Block(Pose(duration: 1), Pose("/shime2.png", 1))), Walk, Dragged);
        Strip(result, "idle").Fps.ShouldBeLessThanOrEqualTo(PackLimits.MaxRestFps);
    }

    [Fact]
    public void Every_source_action_and_behaviour_appears_in_the_report()
    {
        var mapped = new[] { "Sit", "Jump" }.Select(n => Action(n, Block(Pose()))).ToArray();
        var others = new[] { "Climb", "ChaseMouse" }.Select(n => Action(n, Block(Pose()))).ToArray();
        var behaviors = new ShimejiBehaviors(
            new[] { new ShimejiBehavior("SitDown", 100, false, 0), new ShimejiBehavior("Roam", null, true, 2) }, 1);
        var result = Translate(
            new[] { Stand, Walk, Dragged }.Concat(mapped).Concat(others).ToArray(), behaviors, expressions: 3, duplicates: 2);
        foreach (var action in mapped)
        {
            Lines(result, ReportKind.Imported, action.Name).ShouldHaveSingleItem();
            Lines(result, ReportKind.Dropped, action.Name).ShouldBeEmpty();
        }
        foreach (var action in others)
            Lines(result, ReportKind.Dropped, action.Name).ShouldHaveSingleItem();
        foreach (var name in new[] { "SitDown", "Roam" })
            Lines(result, ReportKind.Dropped, name).ShouldHaveSingleItem().Reason.ShouldContain("behaviour order comes from Desktop Pet");
        result.Report.Lines.ShouldContain(l => l.Kind == ReportKind.Dropped && l.Reason.Contains("4 expression"));
        result.Report.Lines.ShouldContain(l => l.Kind == ReportKind.Dropped && l.Reason.Contains("2 duplicate"));
    }

    [Fact]
    public void Report_text_leads_with_counts_and_the_fixed_sentences()
    {
        var hostile = "Evil\nImported: 99‮" + new string('x', 200);
        var result = Run(Stand, Walk, Dragged, Action(hostile, Block(Pose())));
        var report = result.Report;
        var lines = report.ToText().Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        lines[0].ShouldBe(
            $"Imported: {report.Count(ReportKind.Imported)}, approximated: {report.Count(ReportKind.Approximated)}, " +
            $"dropped: {report.Count(ReportKind.Dropped)}");
        report.Count(ReportKind.Imported).ShouldBe(3);
        lines[1].ShouldBe(Statement);
        lines.Length.ShouldBe(2 + report.Lines.Count);
        var text = report.ToText();
        text.ShouldNotContain(hostile);
        text.ShouldNotContain("‮");
        text.ShouldContain(ShimejiText.Display(hostile));
    }

    [Fact]
    public void Added_report_lines_are_cleaned()
    {
        var report = new ShimejiReport();
        report.Add(ReportKind.Dropped, "a\r\nb", "c\nd");
        report.Lines.Single().ShouldBe(new ReportLine(ReportKind.Dropped, "a??b", "c?d"));
    }

    [Fact]
    public void Pack_name_is_cleaned_and_cut_to_forty_characters()
    {
        var result = Translate(new[] { Stand, Walk, Dragged }, packName: "A\n" + new string('b', 100));
        result.Manifest.ShouldNotBeNull().Name.ShouldBe("A?" + new string('b', 38));
        Translate(new[] { Stand, Walk, Dragged }, packName: "").Manifest.ShouldNotBeNull().Name.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public void Bad_tick_length_fails_without_throwing(int tickMs)
    {
        var result = Translate(new[] { Stand, Walk, Dragged }, tickMs: tickMs);
        result.Ok.ShouldBeFalse();
        result.Failure.ShouldNotBeNull().ShouldContain("tick");
        foreach (var name in new[] { "Stand", "Walk", "Dragged" })
            Lines(result, ReportKind.Dropped, name).ShouldHaveSingleItem();
    }

    [Fact]
    public void Out_of_range_durations_do_not_throw()
    {
        var walk = Action("Walk", Block(Pose(duration: -5), Pose(duration: 0), Pose(duration: int.MaxValue)));
        var result = Run(Stand, walk, Dragged);
        result.Ok.ShouldBeTrue();
        Strip(result, "walk").Frames.Count.ShouldBeLessThanOrEqualTo(PackLimits.MaxFramesPerAnimation);
    }

    [Fact]
    public void Written_manifest_passes_the_shared_validator()
    {
        var result = Translate(new[] { Stand, Walk, Dragged }, packName: "Quote \" <b> \\ name");
        var manifest = result.Manifest.ShouldNotBeNull();
        var json = ShimejiManifestWriter.ToJson(manifest);
        json.ShouldNotContain("null");
        json.ShouldNotContain("variants");

        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "pack.json"), json, new UTF8Encoding(false));
        foreach (var strip in result.Strips)
            File.WriteAllBytes(Path.Combine(_dir, strip.Name + ".png"), Png(64 * strip.Frames.Count, 64));

        var check = PackValidator.Validate(_dir);
        check.Problems.ShouldBeEmpty();
        check.IsValid.ShouldBeTrue();
        var read = check.Manifest.ShouldNotBeNull();
        read.SchemaVersion.ShouldBe(2);
        read.Name.ShouldBe(manifest.Name);
        read.FacesLeft.ShouldBeTrue();
        read.Animations["walk"].ShouldBe(manifest.Animations["walk"]);
    }

    [Fact]
    public void Writer_includes_variants_and_omits_a_missing_name()
    {
        var manifest = new PackManifest(
            2, 64, 64, new Dictionary<string, AnimationDef> { ["idle"] = new("idle.png", 4, false) },
            Variants: new Dictionary<string, List<VariantDef>> { ["idle"] = new() { new("idle", "happy", 3) } });
        var json = ShimejiManifestWriter.ToJson(manifest);
        json.ShouldNotContain("\"name\"");
        json.ShouldNotContain("null");
        json.ShouldContain("\"loop\": false");
        json.ShouldContain("\"variants\"");
        json.ShouldContain("\"animation\": \"idle\"");
        json.ShouldContain("\"emotion\": \"happy\"");
        json.ShouldContain("\"weight\": 3");
    }

    // The validator reads only the signature and IHDR dimensions, so a header-only file is enough.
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
}
