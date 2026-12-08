using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// D-17: golden/shimeji-mapping.json is written by hand from the mapping table and only ever read here; there is no
/// update switch. A change of the table has to be made in both places.
/// </summary>
public sealed class ShimejiMappingGoldenTests
{
    private static string GoldenPath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "golden", "shimeji-mapping.json");

    private static JsonNode Table()
    {
        var targets = new JsonArray();
        foreach (var target in ShimejiMapping.Targets)
        {
            var sources = new JsonArray();
            foreach (var source in target.Sources)
                sources.Add((JsonNode)new JsonObject { ["name"] = source.Name, ["approximated"] = source.Approximated });
            targets.Add((JsonNode)new JsonObject
            {
                ["target"] = target.Name,
                ["mode"] = target.Looks ? "looks" : "first",
                ["loop"] = target.Loop,
                ["sources"] = sources,
            });
        }
        var dropped = new JsonObject();
        foreach (var (name, reason) in ShimejiMapping.Dropped)
            dropped[name] = reason;
        return new JsonObject { ["targets"] = targets, ["dropped"] = dropped, ["otherNames"] = ShimejiMapping.NoMatch };
    }

    private static ShimejiAction Action(string name, params ShimejiAnimation[] blocks)
        => new(name, "Stay", false, false, blocks);

    private static ShimejiAction Posed(string name)
        => Action(name, new ShimejiAnimation(false, new[] { new ShimejiPose("/shime1.png", 64, 128, 4) }));

    private static ShimejiTranslation Translate(IEnumerable<ShimejiAction> actions)
        => ShimejiTranslator.Translate(new ShimejiTranslateInput(
            new ShimejiActions(actions.ToList(), 0, 0), null, new[] { "shime1.png" }, "Synthetic", 40, true));

    private static IEnumerable<string> EveryListedName()
        => ShimejiMapping.Targets.SelectMany(t => t.Sources.Select(s => s.Name))
            .Concat(ShimejiMapping.Dropped.Keys)
            .Distinct(StringComparer.Ordinal);

    [Fact]
    public void Table_equals_the_golden_file()
    {
        var golden = JsonNode.Parse(File.ReadAllText(GoldenPath()))!;
        var table = Table();
        JsonNode.DeepEquals(table, golden).ShouldBeTrue(table.ToJsonString());
    }

    [Fact]
    public void Every_target_is_a_known_action_and_required_ones_lead()
    {
        ShimejiMapping.Targets.ShouldAllBe(t => ActionNames.All.Contains(t.Name));
        ShimejiMapping.Targets.Take(3).Select(t => t.Name).ShouldBe(PackLimits.RequiredAnimations);
    }

    [Fact]
    public void No_name_is_both_mapped_and_dropped()
        => ShimejiMapping.Targets.SelectMany(t => t.Sources).ShouldAllBe(s => !ShimejiMapping.Dropped.ContainsKey(s.Name));

    [Fact]
    public void Every_listed_name_yields_strips_approximations_and_drop_reasons()
    {
        var result = Translate(EveryListedName().Append("Dance").Select(Posed));

        result.Ok.ShouldBeTrue(result.Failure);
        result.Strips.Select(s => (s.Name, s.SourceAction)).ShouldBe(new[]
        {
            ("idle", "Stand"), ("idle_2", "Stay"), ("walk", "Walk"), ("held", "Dragged"), ("fall", "Falling"),
            ("thrown", "Thrown"), ("sit", "Sit"), ("sit_2", "SitWhileDanglingLegs"), ("sleep", "LieDown"), ("run", "Run"),
            ("run_2", "Dash"), ("jump", "Jumping"), ("land", "Bouncing"), ("struggle", "Resisting"), ("grabbed", "Pinched"),
            ("climb", "ClimbWall"), ("fidget_look", "SitAndLookUp"), ("fidget_stretch", "SitAndSpinHead"),
        });
        result.Strips.Where(s => !s.Loop).Select(s => s.Name)
            .ShouldBe(new[] { "jump", "land", "grabbed", "fidget_look", "fidget_stretch" });
        result.Manifest.ShouldNotBeNull().Animations.Keys.ShouldBe(result.Strips.Select(s => s.Name));
        result.Manifest!.Animations["jump"].Loop.ShouldBeFalse();

        var lines = result.Report.Lines;
        foreach (var (source, target) in new[]
                 {
                     ("SitWhileDanglingLegs", "sit"), ("Dash", "run"), ("Bouncing", "land"),
                     ("SitAndLookUp", "fidget_look"), ("SitAndSpinHead", "fidget_stretch"),
                 })
            lines.ShouldContain(l => l.Kind == ReportKind.Approximated && l.Subject == source
                                     && l.Reason == $"approximated as {target}");

        foreach (var (name, reason) in ShimejiMapping.Dropped)
            lines.Where(l => l.Subject == name).ShouldBe(new[] { new ReportLine(ReportKind.Dropped, name, reason) });
        lines.Single(l => l.Subject == "Dance").Reason.ShouldBe("no matching action in Desktop Pet");
        foreach (var name in new[] { "Fall", "Sleep", "Jump", "HoldOntoWall" })
            lines.Single(l => l.Subject == name).Reason.ShouldContain("another source was used");
        result.Report.Count(ReportKind.Imported).ShouldBe(18);
    }

    [Fact]
    public void Pinched_feeds_held_only_without_dragged_and_grabbed_always()
    {
        var result = Translate(new[] { "Stand", "Walk", "Pinched" }.Select(Posed));
        result.Ok.ShouldBeTrue(result.Failure);
        result.Strips.Where(s => s.SourceAction == "Pinched").Select(s => s.Name).ShouldBe(new[] { "held", "grabbed" });
        result.Report.Lines.ShouldNotContain(l => l.Subject == "Pinched" && l.Kind == ReportKind.Dropped);
    }

    [Fact]
    public void Second_look_alone_takes_the_plain_target_name()
    {
        var result = Translate(new[] { "Stand", "Walk", "Dragged", "Dash" }.Select(Posed));
        result.Strips.Single(s => s.SourceAction == "Dash").Name.ShouldBe("run");
    }

    [Fact]
    public void Mapped_source_with_only_conditioned_blocks_says_why()
    {
        var pose = new ShimejiPose("/shime1.png", 64, 128, 4);
        var thrown = Action("Thrown", new ShimejiAnimation(true, new[] { pose }));
        var result = Translate(new[] { "Stand", "Walk", "Dragged" }.Select(Posed).Append(thrown));

        result.Strips.ShouldNotContain(s => s.Name == "thrown");
        var line = result.Report.Lines.Single(l => l.Subject == "Thrown");
        line.Kind.ShouldBe(ReportKind.Dropped);
        line.Reason.ShouldContain("needs a condition (conditions are never run)");
    }
}
