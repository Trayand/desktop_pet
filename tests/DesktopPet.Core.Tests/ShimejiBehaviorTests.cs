using System.Text;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Behaviour frequency becomes neutral variant weights; behaviours are data and are never run (D-10, D-13).</summary>
public sealed class ShimejiBehaviorTests
{
    private const string Used = "frequency used as the weight of this look";
    private const string NotUsed = "behaviour order comes from Desktop Pet";

    private static ShimejiAction Posed(string name)
        => new(name, "Stay", false, false,
            new[] { new ShimejiAnimation(false, new[] { new ShimejiPose("/shime1.png", 64, 128, 4) }) });

    private static ShimejiBehavior Behavior(string name, int? frequency, bool conditioned = false, int next = 0)
        => new(name, frequency, conditioned, next);

    private static ShimejiTranslation Translate(string[] actions, params ShimejiBehavior[] behaviors)
        => ShimejiTranslator.Translate(new ShimejiTranslateInput(
            new ShimejiActions(actions.Select(Posed).ToList(), 0, 0), new ShimejiBehaviors(behaviors, 0),
            new[] { "shime1.png" }, "Synthetic", 40, true));

    private static readonly string[] TwoIdles = { "Stand", "Stay", "Walk", "Dragged" };

    private static int[] Weights(ShimejiTranslation result, string action)
        => result.Manifest.ShouldNotBeNull().Variants.ShouldNotBeNull()[action].Select(v => v.Weight).ToArray();

    [Fact]
    public void Frequencies_become_scaled_neutral_variant_weights()
    {
        var result = Translate(TwoIdles, Behavior("Stand", 200), Behavior("stay", 50));
        var variants = result.Manifest.ShouldNotBeNull().Variants.ShouldNotBeNull();
        variants.Keys.ShouldBe(new[] { "idle" });
        variants["idle"].ShouldBe(new[] { new VariantDef("idle", "neutral", 100), new VariantDef("idle_2", "neutral", 25) });
    }

    [Theory]
    [InlineData(null, null, 1, 1)]
    [InlineData(0, 40, 1, 40)]
    [InlineData(null, 100, 1, 100)]
    [InlineData(100, 101, 99, 100)]
    [InlineData(1, 1000, 1, 100)]
    [InlineData(500, null, 100, 1)]
    [InlineData(int.MaxValue, int.MaxValue, 100, 100)]
    [InlineData(-7, 3, 1, 3)]
    public void Weights_are_always_between_1_and_100(int? stand, int? stay, int expectedStand, int expectedStay)
        => Weights(Translate(TwoIdles, Behavior("Stand", stand), Behavior("Stay", stay)), "idle")
            .ShouldBe(new[] { expectedStand, expectedStay });

    [Fact]
    public void Looks_without_a_behaviour_weigh_one()
        => Weights(Translate(TwoIdles), "idle").ShouldBe(new[] { 1, 1 });

    [Fact]
    public void A_target_with_one_strip_gets_no_variants()
    {
        var result = Translate(new[] { "Stand", "Walk", "Dragged" }, Behavior("Stand", 200), Behavior("Walk", 5));
        result.Manifest.ShouldNotBeNull().Variants.ShouldBeNull();
        result.Report.Lines.Where(l => l.Subject is "Stand" or "Walk" && l.Reason.StartsWith("behaviour", StringComparison.Ordinal))
            .ShouldAllBe(l => l.Kind == ReportKind.Dropped && l.Reason.Contains(NotUsed));
        result.Report.Lines.ShouldNotContain(l => l.Reason.Contains(Used));
    }

    [Fact]
    public void Only_neutral_is_ever_written()
    {
        var result = Translate(
            new[] { "Stand", "Stay", "Walk", "Dragged", "Sit", "SitWhileDanglingLegs", "Run", "Dash" },
            Behavior("Happy", 10), Behavior("Sit", 30), Behavior("Dash", 60));
        var variants = result.Manifest.ShouldNotBeNull().Variants.ShouldNotBeNull();
        variants.Keys.ShouldBe(new[] { "idle", "sit", "run" });
        variants.Values.SelectMany(v => v).ShouldAllBe(v => v.Emotion == "neutral");
        Weights(result, "sit").ShouldBe(new[] { 30, 1 });
        Weights(result, "run").ShouldBe(new[] { 1, 60 });
    }

    [Fact]
    public void Every_behaviour_gets_exactly_one_line_with_its_removed_parts()
    {
        var result = Translate(TwoIdles,
            Behavior("Stand", 200, conditioned: true, next: 3), Behavior("Stay", null),
            Behavior("Roam", 10, next: 2), Behavior("Hide", 5, conditioned: true), Behavior("Stand", 7));
        var lines = result.Report.Lines.Where(l => l.Reason.StartsWith("behaviour", StringComparison.Ordinal)).ToList();
        lines.Select(l => l.Subject).ShouldBe(new[] { "Stand", "Stay", "Roam", "Hide", "Stand" });

        lines[0].Kind.ShouldBe(ReportKind.Approximated);
        lines[0].Reason.ShouldContain(Used);
        lines[0].Reason.ShouldContain("condition removed");
        lines[0].Reason.ShouldContain("3 next-behaviour reference(s) removed");
        // No frequency to use.
        lines[1].Kind.ShouldBe(ReportKind.Dropped);
        lines[1].Reason.ShouldContain(NotUsed);
        lines[2].Kind.ShouldBe(ReportKind.Dropped);
        lines[2].Reason.ShouldContain("2 next-behaviour reference(s) removed");
        lines[2].Reason.ShouldNotContain("condition");
        lines[3].Reason.ShouldContain("condition removed");
        lines[3].Reason.ShouldNotContain("next-behaviour");
        // A second behaviour of the same name is not used.
        lines[4].Kind.ShouldBe(ReportKind.Dropped);
        Weights(result, "idle").ShouldBe(new[] { 100, 1 });
    }

    [Fact]
    public void A_failed_import_uses_no_behaviour()
    {
        var result = Translate(new[] { "Stand", "Stay", "Dragged" }, Behavior("Stand", 200));
        result.Ok.ShouldBeFalse();
        result.Report.Lines.ShouldNotContain(l => l.Reason.Contains(Used));
        result.Report.Lines.ShouldContain(l => l.Kind == ReportKind.Dropped && l.Reason.Contains(NotUsed));
    }

    [Fact]
    public void Expression_text_never_reaches_the_report_or_the_manifest()
    {
        const string marker = "mascot.environment.secretMarker";
        var actions = string.Concat(new[] { "Stand", "Stay", "Walk", "Dragged" }.Select(n =>
            $"<Action Name=\"{n}\" Type=\"Stay\"><Animation><Pose Image=\"/shime1.png\" ImageAnchor=\"64,128\" Duration=\"4\"/></Animation></Action>"));
        var behaviors =
            $"<Mascot><BehaviorList><Condition Condition=\"#{{{marker}}}\">" +
            $"<Behavior Name=\"Stand\" Frequency=\"200\" Condition=\"${{{marker}}}\">" +
            $"<NextBehaviorList><BehaviorReference Name=\"Stay\" Frequency=\"#{{{marker}}}\"/></NextBehaviorList></Behavior>" +
            "</Condition><Behavior Name=\"Stay\" Frequency=\"50\"/></BehaviorList></Mascot>";

        var readActions = ShimejiReader.ReadActions(Encoding.UTF8.GetBytes($"<Mascot><ActionList>{actions}</ActionList></Mascot>"));
        var readBehaviors = ShimejiReader.ReadBehaviors(Encoding.UTF8.GetBytes(behaviors));
        var result = ShimejiTranslator.Translate(new ShimejiTranslateInput(
            readActions.Value.ShouldNotBeNull(), readBehaviors.Value.ShouldNotBeNull(),
            new[] { "shime1.png" }, "Synthetic", 40, true));

        result.Ok.ShouldBeTrue(result.Failure);
        Weights(result, "idle").ShouldBe(new[] { 100, 25 });
        var line = result.Report.Lines.Single(l => l.Subject == "Stand" && l.Reason.StartsWith("behaviour", StringComparison.Ordinal));
        line.Reason.ShouldContain("condition removed");
        line.Reason.ShouldContain("1 next-behaviour reference(s) removed");
        result.Report.Lines.ShouldContain(l => l.Reason.Contains("expression(s) found"));
        var written = result.Report.ToText() + ShimejiManifestWriter.ToJson(result.Manifest!);
        written.ShouldNotContain("secretMarker");
        written.ShouldNotContain("${");
        written.ShouldNotContain("#{");
    }
}
