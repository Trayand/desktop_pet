using System.Diagnostics;
using DesktopPet.Core.Packs.Shimeji;
using DesktopPet.PackTool;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public sealed class ShimejiImportTests : IDisposable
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

    private static (int Code, string Out, string Err) Import(params string[] args) =>
        Cli(new[] { "import-shimeji" }.Concat(args).ToArray());

    /// <summary>Names of everything directly in the temp folder: shows new packs and leftover temp folders.</summary>
    private List<string> Entries() =>
        Directory.GetFileSystemEntries(_dir).Select(p => Path.GetFileName(p)).Order(StringComparer.Ordinal).ToList();

    private static string Snapshot(string dir) => string.Join("\n", Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal)
        .Select(p => p + "|" + (File.Exists(p) ? Convert.ToBase64String(File.ReadAllBytes(p)) : "d")));

    private static void ShouldBeAGoodPack(string pack)
    {
        var check = PackCheck.Run(pack);
        check.Ok.ShouldBeTrue(string.Join(" | ", check.Problems.Select(p => p.File + ": " + p.Message)));
        check.SoftAlphaFiles.ShouldBeEmpty();
    }

    private void ShouldFailLeavingNothing(string source, params string[] expected)
    {
        var before = Entries();

        var r = Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        foreach (var text in expected)
            (r.Out + r.Err).ShouldContain(text);
        Entries().ShouldBe(before);
    }

    /// <summary>A failure after the source was accepted: only a report folder appears, and it holds only the report.</summary>
    private void ShouldFailLeavingOnlyAReport(string source, params string[] expected)
    {
        var before = Entries();

        var r = Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        foreach (var text in expected)
            (r.Out + r.Err).ShouldContain(text);
        Entries().ShouldBe(before.Append("test-pet-import-report").Order(StringComparer.Ordinal).ToList());
        Directory.GetFileSystemEntries(Path.Combine(_dir, "test-pet-import-report")).Select(p => Path.GetFileName(p))
            .ShouldBe(new[] { "import-report.txt" });
    }

    [Fact]
    public void Standard_layout_becomes_a_pack_the_app_accepts()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var untouched = Snapshot(source);

        var r = Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        var pack = Path.Combine(_dir, "test-pet");
        Entries().ShouldBe(new[] { "download", "test-pet" });
        Directory.GetFiles(pack).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)
            .ShouldBe(new[] { "held.png", "idle.png", "import-report.txt", "pack.json", "walk.png" });
        ShouldBeAGoodPack(pack);
        var report = File.ReadAllText(Path.Combine(pack, "import-report.txt"));
        report.ShouldStartWith("Imported: 3, approximated: ");
        report.ShouldContain(ShimejiReport.Statement);
        report.ShouldContain("Scale factor: 2");
        r.Out.ShouldStartWith("Imported: 3, approximated: ");
        r.Out.ShouldContain(pack);
        Snapshot(source).ShouldBe(untouched);

        var preview = Cli("preview", pack, "--out", Path.Combine(_dir, "page.html"));
        preview.Code.ShouldBe(0, preview.Out + preview.Err);
    }

    [Fact]
    public void Small_art_is_kept_at_its_own_size()
    {
        var source = ShimejiFixture.WriteStandard(_dir, side: 64);

        var r = Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        r.Out.ShouldContain("Scale factor: 1");
        r.Out.ShouldNotContain("clipped");
        ShouldBeAGoodPack(Path.Combine(_dir, "test-pet"));
    }

    [Fact]
    public void Clipped_frames_are_counted_in_the_report()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ShimejiFixture.StandardXml("0,128"));

        var r = Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        var report = File.ReadAllText(Path.Combine(_dir, "test-pet", "import-report.txt"));
        report.ShouldContain("[approximated] idle: 1 of 1 frame(s) had art outside");
    }

    [Fact]
    public void Flat_layout_works()
    {
        var source = Path.Combine(_dir, "Flat Source");
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ShimejiFixture.StandardXml());
        ShimejiFixture.WriteImages(source);

        var r = Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        ShouldBeAGoodPack(Path.Combine(_dir, "flat-source"));
    }

    [Fact]
    public void Actions_file_of_the_image_set_wins_over_the_shared_one()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ShimejiFixture.XmlWithoutWalk());
        ShimejiFixture.WriteText(Path.Combine(source, "img", "Test Pet", "conf", "actions.xml"), ShimejiFixture.StandardXml());

        var r = Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        ShouldBeAGoodPack(Path.Combine(_dir, "test-pet"));
    }

    [Fact]
    public void Actions_file_may_sit_at_the_top_of_the_folder()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        File.Move(Path.Combine(source, "conf", "actions.xml"), Path.Combine(source, "actions.xml"));

        Import(source).Code.ShouldBe(0);
    }

    [Fact]
    public void Existing_out_folder_is_refused_and_left_alone()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var target = Path.Combine(_dir, "mine");
        ShimejiFixture.WriteText(Path.Combine(target, "keep.txt"), "keep");
        var before = Snapshot(target);

        var r = Import(source, "--out", target);

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("already exists");
        Snapshot(target).ShouldBe(before);
        Entries().ShouldBe(new[] { "download", "mine" });
    }

    [Fact]
    public void Explicit_out_folder_is_used()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var target = Path.Combine(_dir, "my_pack-1");

        var r = Import(source, "--out", target);

        r.Code.ShouldBe(0, r.Out + r.Err);
        ShouldBeAGoodPack(target);
        Entries().ShouldBe(new[] { "download", "my_pack-1" });
    }

    [Theory]
    [InlineData("Bad Name", "folder name")]
    [InlineData("con", "folder name")]
    [InlineData("download/inside", "inside the source folder")]
    [InlineData("nowhere/pack", "does not exist")]
    public void Unusable_out_folder_is_refused(string relative, string reason)
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var untouched = Snapshot(source);

        var r = Import(source, "--out", Path.Combine(_dir, relative.Replace('/', Path.DirectorySeparatorChar)));

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain(reason);
        Entries().ShouldBe(new[] { "download" });
        Snapshot(source).ShouldBe(untouched);
    }

    [Fact]
    public void Default_name_never_overwrites()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var taken = Path.Combine(_dir, "test-pet");
        ShimejiFixture.WriteText(Path.Combine(taken, "keep.txt"), "keep");
        var before = Snapshot(taken);

        Import(source).Code.ShouldBe(0);
        Import(source).Code.ShouldBe(0);

        Snapshot(taken).ShouldBe(before);
        Entries().ShouldBe(new[] { "download", "test-pet", "test-pet-2", "test-pet-3" });
        ShouldBeAGoodPack(Path.Combine(_dir, "test-pet-2"));
    }

    [Fact]
    public void Numbered_default_name_stays_within_32_characters()
    {
        var set = new string('a', 40);
        var source = ShimejiFixture.WriteStandard(_dir, set: set);
        Directory.CreateDirectory(Path.Combine(_dir, new string('a', 32)));

        var r = Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        ShouldBeAGoodPack(Path.Combine(_dir, new string('a', 30) + "-2"));
    }

    [Fact]
    public void Missing_walk_action_leaves_no_pack_and_no_temp_folder()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ShimejiFixture.XmlWithoutWalk());

        ShouldFailLeavingOnlyAReport(source, "missing required animation \"walk\"", "Imported: 0, approximated: ");
    }

    [Fact]
    public void Zip_file_is_asked_to_be_unzipped()
    {
        var zip = Path.Combine(_dir, "pet.zip");
        File.WriteAllBytes(zip, new byte[] { 0x50, 0x4B, 3, 4 });

        ShouldFailLeavingNothing(zip, "unzip the pack first");
    }

    [Fact]
    public void Missing_folder_is_reported()
    {
        ShouldFailLeavingNothing(Path.Combine(_dir, "not-here"), "source folder not found");
    }

    [Fact]
    public void Network_path_is_refused()
    {
        ShouldFailLeavingNothing(@"\\localhost\no-such-share\pet", "local folder");
    }

    [Fact]
    public void Two_image_sets_are_listed()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteImages(Path.Combine(source, "img", "Other Pet"));

        ShouldFailLeavingNothing(source, "Other Pet, Test Pet");
    }

    [Fact]
    public void Missing_actions_file_is_reported()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        File.Delete(Path.Combine(source, "conf", "actions.xml"));

        ShouldFailLeavingNothing(source, "no actions.xml found");
    }

    [Fact]
    public void Oversized_actions_file_is_refused()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"),
            ShimejiFixture.StandardXml() + new string(' ', ShimejiConstants.MaxXmlBytes));

        ShouldFailLeavingNothing(source, "actions.xml", "larger than");
    }

    [Fact]
    public void Unreadable_behaviours_file_fails_the_import()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "behaviors.xml"), "<not closed");

        ShouldFailLeavingOnlyAReport(source, "behaviors.xml: ", "not well formed");
    }

    [Theory]
    [InlineData(129, 129, "129 x 129")]
    [InlineData(0, 0, "not a readable PNG")]
    public void Bad_referenced_image_fails_the_import(int width, int height, string reason)
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var image = Path.Combine(source, "img", "Test Pet", "shime2.png");
        if (width == 0) File.WriteAllText(image, "not an image");
        else PackFixtures.WritePng(image, width, height);

        ShouldFailLeavingOnlyAReport(source, "shime2.png", reason, "Imported: ");
    }

    [Fact]
    public void Unreferenced_images_are_never_decoded()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        File.WriteAllText(Path.Combine(source, "img", "Test Pet", "unused.png"), "not an image");

        Import(source).Code.ShouldBe(0);
    }

    [Fact]
    public void Oversized_png_file_is_refused()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        File.WriteAllBytes(Path.Combine(source, "img", "Test Pet", "shime1.png"), new byte[ShimejiConstants.MaxPngBytes + 1]);

        ShouldFailLeavingOnlyAReport(source, "shime1.png", "larger than");
    }

    [Fact]
    public void Too_many_images_are_refused()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        for (var i = 0; i < ShimejiConstants.MaxPngFiles; i++)
            File.WriteAllBytes(Path.Combine(source, "img", "Test Pet", $"extra{i}.png"), Array.Empty<byte>());

        ShouldFailLeavingNothing(source, "more than 128 PNG files");
    }

    [Fact]
    public void Too_many_entries_are_refused()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        for (var i = 0; i <= 2000; i++)
            File.WriteAllBytes(Path.Combine(source, "img", "Test Pet", $"note{i}.txt"), Array.Empty<byte>());

        ShouldFailLeavingNothing(source, "more than 2000");
    }

    [Theory]
    [InlineData("img/Test Pet/linked")]
    [InlineData("img/linked")]
    public void Junction_below_the_source_is_refused(string link)
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var outside = Path.Combine(_dir, "outside");
        ShimejiFixture.WriteImages(outside);
        if (!TryJunction(Path.Combine(source, link.Replace('/', Path.DirectorySeparatorChar)), outside))
            Assert.Skip("junctions cannot be created here");

        ShouldFailLeavingNothing(source, "links (symlink/junction)");
    }

    [Fact]
    public void Source_folder_may_itself_be_a_junction()
    {
        var real = ShimejiFixture.WriteStandard(_dir, "real");
        var link = Path.Combine(_dir, "download");
        if (!TryJunction(link, real))
            Assert.Skip("junctions cannot be created here");

        var r = Import(link);

        r.Code.ShouldBe(0, r.Out + r.Err);
        ShouldBeAGoodPack(Path.Combine(_dir, "test-pet"));
        Directory.Delete(link);
    }

    [Theory]
    [InlineData("import-shimeji")]
    [InlineData("import-shimeji", " ")]
    [InlineData("import-shimeji", "a", "--out")]
    public void Bad_arguments_print_usage(params string[] args)
    {
        var r = Cli(args);

        r.Code.ShouldBe(2);
        r.Err.ShouldContain("import-shimeji <folder> [--out <folder>]");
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
