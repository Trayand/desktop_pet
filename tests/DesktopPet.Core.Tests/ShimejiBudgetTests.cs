using System.Text;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>The 384-frame budget drops whole strips in a fixed order, and the report stays complete (D-11, D-13).</summary>
public sealed class ShimejiBudgetTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-budget-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static readonly string[] AllSources =
        ShimejiMapping.Targets.SelectMany(t => t.Sources.Select(s => s.Name)).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>An action that fills exactly <paramref name="poses"/> slots.</summary>
    private static ShimejiAction Action(string name, int poses = 32)
        => new(name, "Stay", false, false, new[]
        {
            new ShimejiAnimation(false, Enumerable.Range(0, poses).Select(_ => new ShimejiPose("/shime1.png", 64, 128, 4)).ToList()),
        });

    private static ShimejiTranslation Translate(IEnumerable<ShimejiAction> actions)
        => ShimejiTranslator.Translate(new ShimejiTranslateInput(
            new ShimejiActions(actions.ToList(), 0, 0), null, new[] { "shime1.png" }, "Synthetic", 40, true));

    private void ShouldValidate(ShimejiTranslation result)
    {
        Directory.CreateDirectory(_dir);
        var manifest = result.Manifest.ShouldNotBeNull();
        File.WriteAllText(Path.Combine(_dir, "pack.json"), ShimejiManifestWriter.ToJson(manifest), new UTF8Encoding(false));
        foreach (var strip in result.Strips)
            File.WriteAllBytes(Path.Combine(_dir, strip.Name + ".png"), Png(64 * strip.Frames.Count, 64));
        var check = PackValidator.Validate(_dir);
        check.Problems.ShouldBeEmpty();
        check.IgnoredVariantEntries.ShouldBe(0);
    }

    [Fact]
    public void Primary_strips_win_in_mapping_order_and_the_rest_are_dropped_whole()
    {
        var result = Translate(AllSources.Select(n => Action(n)));

        result.Ok.ShouldBeTrue(result.Failure);
        result.Strips.Select(s => s.Name).ShouldBe(new[]
        {
            "idle", "walk", "held", "fall", "thrown", "sit", "sleep", "run", "jump", "land", "struggle", "grabbed",
        });
        result.Strips.ShouldAllBe(s => s.Frames.Count == 32);
        result.Strips.Sum(s => s.Frames.Count).ShouldBe(PackLimits.MaxV2Frames);
        result.Manifest.ShouldNotBeNull().Variants.ShouldBeNull();
        foreach (var source in new[] { "ClimbWall", "SitAndLookUp", "SitAndSpinHead", "Stay", "SitWhileDanglingLegs", "Dash" })
        {
            var lines = result.Report.Lines.Where(l => l.Subject == source).ToList();
            lines.ShouldHaveSingleItem().Kind.ShouldBe(ReportKind.Dropped);
            lines[0].Reason.ShouldContain("frame budget");
        }
        result.Report.Count(ReportKind.Imported).ShouldBe(12);
        ShouldValidate(result);
    }

    [Fact]
    public void A_later_strip_that_fits_is_still_admitted()
    {
        var sizes = new Dictionary<string, int> { ["Pinched"] = 18, ["SitAndLookUp"] = 8, ["Stay"] = 6 };
        var result = Translate(AllSources.Select(n => Action(n, sizes.GetValueOrDefault(n, 32))));

        // Eleven full primaries (352), grabbed 18, climb does not fit, fidget_look 8, then the extra look idle_2 6.
        result.Strips.Select(s => s.Name).ShouldBe(new[]
        {
            "idle", "idle_2", "walk", "held", "fall", "thrown", "sit", "sleep", "run", "jump", "land", "struggle",
            "grabbed", "fidget_look",
        });
        result.Strips.Sum(s => s.Frames.Count).ShouldBe(PackLimits.MaxV2Frames);
        var variants = result.Manifest.ShouldNotBeNull().Variants.ShouldNotBeNull();
        variants.Keys.ShouldBe(new[] { "idle" });
        variants.Values.SelectMany(v => v).ShouldAllBe(v => result.Manifest!.Animations.ContainsKey(v.Animation));
        result.Report.Lines.Single(l => l.Subject == "ClimbWall").Reason.ShouldContain("frame budget");
        ShouldValidate(result);
    }

    [Fact]
    public void Repeated_slots_count_against_the_budget()
    {
        // Two poses of 31 and 1 ticks need 32 slots although they use one image.
        ShimejiAction Long(string name) => new(name, "Stay", false, false, new[]
        {
            new ShimejiAnimation(false, new[]
            {
                new ShimejiPose("/shime1.png", 64, 128, 31), new ShimejiPose("/shime1.png", 64, 128, 1),
            }),
        });
        var names = new[]
        {
            "Walk", "Dragged", "Falling", "Thrown", "Run", "Jumping", "Bouncing", "Resisting", "Pinched", "ClimbWall", "Dash",
        };
        var result = Translate(new[] { Action("Stand"), Action("Sit"), Action("LieDown") }.Concat(names.Select(Long)));

        result.Strips.Sum(s => s.Frames.Count).ShouldBe(PackLimits.MaxV2Frames);
        result.Strips.Select(s => s.Name).ShouldNotContain("run_2");
        result.Report.Lines.ShouldContain(l => l.Subject == "Dash" && l.Reason.Contains("frame budget"));
    }

    [Fact]
    public void Extra_looks_of_resting_targets_are_planned_as_rest_clips()
    {
        var result = Translate(new[] { "Stand", "Stay", "Walk", "Dragged", "Sit", "SitWhileDanglingLegs" }.Select(n =>
            new ShimejiAction(n, "Stay", false, false, new[]
            {
                new ShimejiAnimation(false, new[] { new ShimejiPose("/shime1.png", 64, 128, 1) }),
            })));

        foreach (var name in new[] { "idle", "idle_2", "sit", "sit_2" })
            result.Strips.Single(s => s.Name == name).Fps.ShouldBeLessThanOrEqualTo(PackLimits.MaxRestFps);
        ShouldValidate(result);
    }

    [Fact]
    public void Long_reports_are_summarised_while_the_counts_stay_exact()
    {
        var report = new ShimejiReport();
        for (var i = 0; i < 620; i++)
            report.Add(ReportKind.Dropped, "action" + i, "no matching action in Desktop Pet");

        var lines = report.ToText().TrimEnd('\n').Split('\n');
        lines[0].ShouldBe("Imported: 0, approximated: 0, dropped: 620");
        lines.Length.ShouldBe(2 + 500 + 1);
        lines[^2].ShouldContain("action499");
        lines[^1].ShouldBe("and 120 more");
        report.Lines.Count.ShouldBe(620);
    }

    [Fact]
    public void A_report_of_exactly_500_lines_is_not_summarised()
    {
        var report = new ShimejiReport();
        for (var i = 0; i < 500; i++)
            report.Add(ReportKind.Dropped, "action" + i, "reason");

        var text = report.ToText();
        text.ShouldNotContain(" more");
        text.TrimEnd('\n').Split('\n').Length.ShouldBe(502);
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
