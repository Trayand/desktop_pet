using DesktopPet.Core.Expression;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Packs.Shimeji;
using DesktopPet.PackTool;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>A synthetic folder with every mapped source imports, validates, loads and previews (D-13, D-15).</summary>
public sealed class ShimejiImportFullTests : IDisposable
{
    private const string Marker = "mascot.environment.secretMarker";

    private readonly string _dir = PackFixtures.NewTempDir();

    public void Dispose() => PackFixtures.Delete(_dir);

    private static readonly string[] DroppedActions = { "ThrowIE", "ChaseMouse", "SplitIntoTwo", "Dance" };

    private static (int Code, string Out, string Err) Cli(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = PackToolCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static string ActionsXml() => ShimejiFixture.Xml(
        ShimejiMapping.Targets.SelectMany(t => t.Sources.Select(s => s.Name))
            .Distinct(StringComparer.Ordinal)
            .Concat(DroppedActions)
            .Select((name, i) => ShimejiFixture.Action(name,
                ShimejiFixture.Pose(ShimejiFixture.Images[i % ShimejiFixture.Images.Length], duration: 1),
                ShimejiFixture.Pose(ShimejiFixture.Images[(i + 1) % ShimejiFixture.Images.Length], duration: 2)))
            .ToArray());

    private static string BehaviorsXml() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Mascot><BehaviorList>" +
        "<Behavior Name=\"Stand\" Frequency=\"200\"><NextBehaviorList Add=\"false\">" +
        "<BehaviorReference Name=\"Walk\" Frequency=\"1\" /></NextBehaviorList></Behavior>" +
        "<Behavior Name=\"Stay\" Frequency=\"50\" />" +
        $"<Condition Condition=\"#{{{Marker}}}\"><Behavior Name=\"Sit\" Frequency=\"30\" Condition=\"${{{Marker}}}\" /></Condition>" +
        "<Behavior Name=\"ThrowIE\" Frequency=\"5\" />" +
        "</BehaviorList></Mascot>";

    [Fact]
    public void Full_synthetic_pack_imports_validates_and_previews()
    {
        var source = Path.Combine(_dir, "download");
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ActionsXml());
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "behaviors.xml"), BehaviorsXml());
        ShimejiFixture.WriteImages(Path.Combine(source, "img", "Full Pet"));
        var folder = Path.Combine(_dir, "full-pet");

        var import = Cli("import-shimeji", source);
        import.Code.ShouldBe(0, import.Out + import.Err);

        var validate = Cli("validate", folder);
        validate.Code.ShouldBe(0, validate.Out + validate.Err);
        validate.Out.ShouldContain("Ignored variant entries: 0");
        validate.Out.ShouldNotContain("WARNING");

        var page = Path.Combine(_dir, "page.html");
        var preview = Cli("preview", folder, "--out", page);
        preview.Code.ShouldBe(0, preview.Out + preview.Err);
        File.Exists(page).ShouldBeTrue();

        var loaded = PackLoader.Load(folder, null, new LocalLog(Path.Combine(_dir, "log")));
        loaded.Problems.ShouldBeEmpty();
        var pack = loaded.Pack.ShouldNotBeNull();

        var animations = pack.Manifest.Animations;
        animations.Keys.Order(StringComparer.Ordinal).ShouldBe(
            ShimejiMapping.Targets.Select(t => t.Name).Concat(new[] { "idle_2", "run_2", "sit_2" })
                .Order(StringComparer.Ordinal));
        var variants = pack.Manifest.Variants.ShouldNotBeNull();
        variants.Keys.Order(StringComparer.Ordinal).ShouldBe(new[] { "idle", "run", "sit" });
        variants.Values.SelectMany(v => v).ShouldAllBe(v => v.Emotion == "neutral");
        variants["idle"].Select(v => v.Weight).ShouldBe(new[] { 100, 25 });
        variants["sit"].Select(v => v.Weight).ShouldBe(new[] { 30, 1 });

        foreach (var action in new[] { "grabbed", "fidget_look" })
        {
            var choice = AnimationChains.ForAction(pack, action, Emotion.Neutral, new VariantPicker(new Random(0)));
            choice.ShouldNotBeNull().Animation.ShouldBe(action);
            animations[action].Loop.ShouldBeFalse();
        }

        var report = File.ReadAllText(Path.Combine(folder, "import-report.txt"));
        report.ShouldStartWith("Imported: 18, approximated: ");
        report.ShouldContain(ShimejiReport.Statement);
        report.ShouldContain("[dropped] ThrowIE: moving other windows is unsafe");
        report.ShouldContain("[dropped] ChaseMouse: cursor chase is app-owned");
        report.ShouldContain("[dropped] SplitIntoTwo: breeding is not supported");
        report.ShouldContain("[dropped] Dance: no matching action in Desktop Pet");
        report.ShouldContain("[approximated] Stand: behaviour: frequency used as the weight of this look; " +
                             "1 next-behaviour reference(s) removed");
        report.ShouldContain("[approximated] Sit: behaviour: frequency used as the weight of this look; condition removed");
        report.ShouldContain("[dropped] ThrowIE: behaviour not imported; behaviour order comes from Desktop Pet");
        (report + File.ReadAllText(Path.Combine(folder, "pack.json")) + File.ReadAllText(page)).ShouldNotContain("secretMarker");
    }
}
