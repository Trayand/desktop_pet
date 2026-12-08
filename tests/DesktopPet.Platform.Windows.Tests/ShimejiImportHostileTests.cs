using System.Diagnostics;
using System.Text;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// Hostile source folders against the CLI entry point (D-09, D-12, D-15). Every case is synthetic: exit 1, no pack, no
/// temp folder, a reason without file contents, and the source left as it was.
/// </summary>
public sealed class ShimejiImportHostileTests : IDisposable
{
    private const string Canary = "canary-5b1e0f";
    private const string ReportFolder = "test-pet-import-report";

    private readonly string _dir = PackFixtures.NewTempDir();
    private readonly List<string> _links = new();

    public void Dispose()
    {
        foreach (var link in _links)
            Directory.Delete(link); // removes the link only
        PackFixtures.Delete(_dir);
    }

    private string Standard() => ShimejiFixture.WriteStandard(_dir);

    private static string ActionsFile(string source) => Path.Combine(source, "conf", "actions.xml");

    private static string BehaviorsFile(string source) => Path.Combine(source, "conf", "behaviors.xml");

    private static string Image(string source, string name) => Path.Combine(source, "img", "Test Pet", name);

    /// <summary>Refused while the folder is read: nothing at all is written.</summary>
    private void RefusedWritingNothing(string source, params string[] expected) => Refused(source, null, expected);

    /// <summary>Refused after the folder was accepted: only the report folder appears, holding only the report.</summary>
    private void RefusedWithAReport(string source, params string[] expected) => Refused(source, ReportFolder, expected);

    private void Refused(string source, string? report, string[] expected)
    {
        var entries = ShimejiCli.Entries(_dir);
        var untouched = ShimejiCli.Snapshot(source);

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        var said = r.Out + r.Err;
        r.Err.ShouldContain("ERROR ");
        r.Err.ShouldContain("No pack was written.");
        foreach (var text in expected)
            said.ShouldContain(text);
        said.ShouldNotContain(Canary);
        if (report is not null)
        {
            entries.Add(report);
            entries.Sort(StringComparer.Ordinal);
        }
        ShimejiCli.Entries(_dir).ShouldBe(entries); // no pack folder and no ".tmp-" folder
        if (report is not null)
        {
            var folder = Path.Combine(_dir, report);
            ShimejiCli.Entries(folder).ShouldBe(new[] { "import-report.txt" });
            var written = File.ReadAllText(Path.Combine(folder, "import-report.txt"));
            written.ShouldContain("Import failed, no pack was written: ");
            foreach (var text in expected)
                written.ShouldContain(text);
            written.ShouldNotContain(Canary);
        }
        ShimejiCli.Snapshot(source).ShouldBe(untouched);
    }

    [Theory]
    [InlineData("actions.xml")]
    [InlineData("behaviors.xml")]
    public void Doctype_with_an_external_entity_is_refused(string file)
    {
        var source = Standard();
        var secret = Path.Combine(_dir, "secret.txt");
        File.WriteAllText(secret, Canary);
        var root = file == "actions.xml" ? "ActionList" : "BehaviorList";
        ShimejiFixture.WriteText(Path.Combine(source, "conf", file),
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
            $"<!DOCTYPE Mascot [<!ENTITY leak SYSTEM \"{new Uri(secret).AbsoluteUri}\">]>\n" +
            $"<Mascot><{root}><Action Name=\"&leak;\"/><Behavior Name=\"&leak;\"/></{root}></Mascot>");

        RefusedWithAReport(source, $"{file}: ", "DOCTYPE");
    }

    [Theory]
    [InlineData("actions.xml")]
    [InlineData("behaviors.xml")]
    public void Xml_one_byte_over_the_limit_is_refused(string file)
    {
        var source = Standard();
        var start = Encoding.UTF8.GetBytes($"<Mascot><!-- {Canary} --></Mascot>");
        var bytes = Enumerable.Repeat((byte)' ', ShimejiConstants.MaxXmlBytes + 1).ToArray();
        start.CopyTo(bytes, 0);
        File.WriteAllBytes(Path.Combine(source, "conf", file), bytes);

        RefusedWritingNothing(source, file, "larger than");
    }

    [Theory]
    [InlineData("actions.xml")]
    [InlineData("behaviors.xml")]
    public void Unknown_encoding_is_refused(string file)
    {
        var source = Standard();
        ShimejiFixture.WriteText(Path.Combine(source, "conf", file),
            $"<?xml version=\"1.0\" encoding=\"x-invented\"?>\n<Mascot><!-- {Canary} --></Mascot>");

        RefusedWithAReport(source, $"{file}: unsupported or unknown encoding");
    }

    [Fact]
    public void Broken_behaviours_file_is_a_failure()
    {
        var source = Standard();
        File.WriteAllText(BehaviorsFile(source), $"<Mascot><{Canary}");

        RefusedWithAReport(source, "behaviors.xml: ", "not well formed");
    }

    [Fact]
    public void Png_over_the_byte_limit_is_refused()
    {
        var source = Standard();
        File.WriteAllBytes(Image(source, "shime2.png"), new byte[ShimejiConstants.MaxPngBytes + 1]);

        RefusedWithAReport(source, "shime2.png", "larger than");
    }

    [Fact]
    public void Png_one_pixel_too_large_is_refused()
    {
        var source = Standard();
        PackFixtures.WritePng(Image(source, "shime2.png"), ShimejiConstants.MaxPngSide + 1, ShimejiConstants.MaxPngSide + 1);

        RefusedWithAReport(source, "shime2.png", "129 x 129");
    }

    [Fact]
    public void One_png_too_many_is_refused()
    {
        var source = Standard();
        // Three images exist already, so this makes exactly 129.
        for (var i = ShimejiFixture.Images.Length; i <= ShimejiConstants.MaxPngFiles; i++)
            File.WriteAllText(Image(source, $"extra{i}.png"), Canary);

        RefusedWritingNothing(source, "more than 128 PNG files");
    }

    [Fact]
    public void Truncated_png_used_by_walk_is_refused()
    {
        var source = Standard();
        var image = Image(source, "shime2.png"); // only walk uses it
        PackFixtures.Truncate(image, (int)new FileInfo(image).Length / 2);

        RefusedWithAReport(source, "shime2.png: ");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Image_reference_leaving_the_folder_is_never_read(bool absolute)
    {
        var source = Standard();
        var outside = Path.Combine(_dir, "outside.png");
        File.WriteAllText(outside, Canary);
        var reference = absolute ? outside : "/../../outside.png";
        var walk = $"<Action Name=\"Walk\" Type=\"Move\"><Animation><Pose Image=\"{reference}\" /></Animation></Action>";
        ShimejiFixture.WriteText(ActionsFile(source), ShimejiFixture.Xml(
            ShimejiFixture.Action("Stand", ShimejiFixture.Pose("shime1.png")), walk,
            ShimejiFixture.Action("Dragged", ShimejiFixture.Pose("shime3.png"))));
        // Held open without sharing: any attempt to read it would change the reason for the failure.
        using var locked = new FileStream(outside, FileMode.Open, FileAccess.Read, FileShare.None);
        var entries = ShimejiCli.Entries(_dir);

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("missing required animation \"walk\"");
        r.Out.ShouldContain(absolute ? "path must not contain ':'" : "path must not contain '..'");
        (r.Out + r.Err).ShouldNotContain("IOException");
        (r.Out + r.Err).ShouldNotContain(Canary);
        entries.Add(ReportFolder);
        entries.Sort(StringComparer.Ordinal);
        ShimejiCli.Entries(_dir).ShouldBe(entries);
        File.ReadAllText(Path.Combine(_dir, ReportFolder, "import-report.txt")).ShouldNotContain(Canary);
    }

    [Fact]
    public void Junction_inside_the_image_root_is_refused()
    {
        var source = Standard();
        var outside = Path.Combine(_dir, "outside");
        ShimejiFixture.WriteImages(outside);
        var link = Image(source, "linked");
        if (!TryJunction(link, outside))
            Assert.Skip("junctions cannot be created here");
        _links.Add(link);
        var kept = ShimejiCli.Snapshot(outside);
        var entries = ShimejiCli.Entries(_dir);

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("links (symlink/junction)");
        ShimejiCli.Entries(_dir).ShouldBe(entries);
        ShimejiCli.Snapshot(outside).ShouldBe(kept);
    }

    [Theory]
    [InlineData("conf/actions.xml", false)]
    [InlineData("img/Test Pet/shime2.png", true)]
    public void A_file_that_cannot_be_opened_fails_by_exception_type_only(string relative, bool accepted)
    {
        var source = Standard();
        var entries = ShimejiCli.Entries(_dir);
        (int Code, string Out, string Err) r;
        using (new FileStream(Path.Combine(source, relative.Replace('/', Path.DirectorySeparatorChar)),
                   FileMode.Open, FileAccess.Read, FileShare.None))
            r = ShimejiCli.Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("the import could not be completed (IOException)");
        r.Err.ShouldNotContain(_dir);
        if (accepted) entries.Add(ReportFolder);
        entries.Sort(StringComparer.Ordinal);
        ShimejiCli.Entries(_dir).ShouldBe(entries);
    }

    [Theory]
    [InlineData("con", "device name")]
    [InlineData("nul", "device name")]
    [InlineData("Bad Name", "folder name")]
    [InlineData("download/inside", "inside the source folder")]
    [InlineData("download/img/inside", "inside the source folder")]
    public void Hostile_output_names_are_refused(string relative, string reason)
    {
        var source = Standard();
        var untouched = ShimejiCli.Snapshot(source);

        var r = ShimejiCli.Import(source, "--out", Path.Combine(_dir, relative.Replace('/', Path.DirectorySeparatorChar)));

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain(reason);
        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download" });
        ShimejiCli.Snapshot(source).ShouldBe(untouched);
    }

    [Fact]
    public void A_successful_import_leaves_the_source_as_it_was()
    {
        var source = Standard();
        ShimejiFixture.WriteText(Path.Combine(source, "LICENSE.txt"), "terms");
        var untouched = ShimejiCli.Snapshot(source);

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        ShimejiCli.Snapshot(source).ShouldBe(untouched);
        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download", "test-pet" });
    }

    private static bool TryJunction(string link, string target)
    {
        var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var p = Process.Start(psi)!;
        p.WaitForExit(10000);
        return p.ExitCode == 0 && Directory.Exists(link);
    }
}
