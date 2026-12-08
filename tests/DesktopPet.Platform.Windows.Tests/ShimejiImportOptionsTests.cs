using System.Text.Json;
using DesktopPet.Core.Persistence;
using DesktopPet.PackTool;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>Shared helpers for the import tests that go through the CLI entry point.</summary>
internal static class ShimejiCli
{
    public const string Rights = "Importing grants no rights; check the creator's terms before sharing.";

    public static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = PackToolCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    public static (int Code, string Out, string Err) Import(params string[] args) =>
        Run(new[] { "import-shimeji" }.Concat(args).ToArray());

    /// <summary>Names of everything directly in a folder: shows new packs, report folders and leftover temp folders.</summary>
    public static List<string> Entries(string dir) =>
        Directory.GetFileSystemEntries(dir).Select(p => Path.GetFileName(p)).Order(StringComparer.Ordinal).ToList();

    public static string Snapshot(string dir) => string.Join("\n", Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal)
        .Select(p => p + "|" + (File.Exists(p) ? Convert.ToBase64String(File.ReadAllBytes(p)) : "d")));
}

public sealed class ShimejiImportOptionsTests : IDisposable
{
    private const int NoteLimit = 64 * 1024;

    private readonly string _dir = PackFixtures.NewTempDir();

    public void Dispose() => PackFixtures.Delete(_dir);

    private string MissingWalk()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ShimejiFixture.XmlWithoutWalk());
        return source;
    }

    private static string Report(string folder) => File.ReadAllText(Path.Combine(folder, "import-report.txt"));

    private static JsonElement Manifest(string pack) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(pack, "pack.json"))).RootElement.Clone();

    [Fact]
    public void Failed_import_keeps_a_report_beside_where_the_pack_would_be()
    {
        var source = MissingWalk();

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download", "test-pet-import-report" });
        var folder = Path.Combine(_dir, "test-pet-import-report");
        ShimejiCli.Entries(folder).ShouldBe(new[] { "import-report.txt" });
        var lines = Report(folder).Split('\n');
        lines[0].ShouldStartWith("Imported: 0, approximated: ");
        lines[1].ShouldStartWith("Import failed, no pack was written: ");
        lines[1].ShouldContain("missing required animation \"walk\"");
        r.Out.ShouldStartWith("Imported: 0, approximated: ");
        r.Out.ShouldContain(ShimejiCli.Rights);
        r.Out.ShouldContain(folder);
    }

    [Fact]
    public void A_second_failure_gets_its_own_report_folder()
    {
        var source = MissingWalk();
        ShimejiCli.Import(source).Code.ShouldBe(1);
        var first = Path.Combine(_dir, "test-pet-import-report");
        ShimejiFixture.WriteText(Path.Combine(first, "import-report.txt"), "kept as it was");
        var before = ShimejiCli.Snapshot(first);

        ShimejiCli.Import(source).Code.ShouldBe(1);

        ShimejiCli.Snapshot(first).ShouldBe(before);
        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download", "test-pet-import-report", "test-pet-import-report-2" });
        Report(Path.Combine(_dir, "test-pet-import-report-2")).ShouldContain("Import failed");
    }

    [Fact]
    public void The_report_folder_follows_an_explicit_out()
    {
        var source = MissingWalk();

        ShimejiCli.Import(source, "--out", Path.Combine(_dir, "mine")).Code.ShouldBe(1);

        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download", "mine-import-report" });
    }

    [Fact]
    public void An_unreadable_actions_file_still_leaves_a_report()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), "<not closed");

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(1, r.Out + r.Err);
        var lines = Report(Path.Combine(_dir, "test-pet-import-report")).Split('\n');
        lines[0].ShouldBe("Imported: 0, approximated: 0, dropped: 0");
        lines[1].ShouldContain("actions.xml: ");
    }

    [Fact]
    public void Source_notes_travel_with_the_pack_under_generated_names()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "LICENSE.txt"), "invented licence text");
        ShimejiFixture.WriteText(Path.Combine(source, "readme.md"), "invented readme text");
        ShimejiFixture.WriteText(Path.Combine(source, "license.exe"), "not a note");
        ShimejiFixture.WriteText(Path.Combine(source, "notes.txt"), "not a note");
        var untouched = ShimejiCli.Snapshot(source);

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        var pack = Path.Combine(_dir, "test-pet");
        ShimejiCli.Entries(pack).ShouldBe(new[]
            { "held.png", "idle.png", "import-report.txt", "pack.json", "source-note-1.txt", "source-note-2.txt", "walk.png" });
        File.ReadAllText(Path.Combine(pack, "source-note-1.txt")).ShouldBe("invented licence text");
        File.ReadAllText(Path.Combine(pack, "source-note-2.txt")).ShouldBe("invented readme text");
        var report = Report(pack);
        report.ShouldContain("source-note-1.txt: copy of LICENSE.txt");
        report.ShouldContain("source-note-2.txt: copy of readme.md");
        r.Out.ShouldContain(ShimejiCli.Rights);
        r.Out.IndexOf(ShimejiCli.Rights, StringComparison.Ordinal)
            .ShouldBeGreaterThan(r.Out.IndexOf("source-note-2.txt", StringComparison.Ordinal));
        (r.Out + r.Err + report).ShouldNotContain("invented");
        PackCheck.Run(pack).Ok.ShouldBeTrue();
        ShimejiCli.Snapshot(source).ShouldBe(untouched);
    }

    [Fact]
    public void Notes_of_the_image_set_are_copied_after_those_of_the_folder()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteText(Path.Combine(source, "Credits"), "top");
        ShimejiFixture.WriteText(Path.Combine(source, "img", "Test Pet", "COPYING.md"), "set");

        ShimejiCli.Import(source).Code.ShouldBe(0);

        var pack = Path.Combine(_dir, "test-pet");
        File.ReadAllText(Path.Combine(pack, "source-note-1.txt")).ShouldBe("top");
        File.ReadAllText(Path.Combine(pack, "source-note-2.txt")).ShouldBe("set");
        Report(pack).ShouldContain("copy of img/Test Pet/COPYING.md");
    }

    [Fact]
    public void Notes_of_a_flat_source_are_copied_once()
    {
        var source = Path.Combine(_dir, "flat");
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ShimejiFixture.StandardXml());
        ShimejiFixture.WriteImages(source);
        ShimejiFixture.WriteText(Path.Combine(source, "licence"), "once");

        ShimejiCli.Import(source, "--out", Path.Combine(_dir, "out")).Code.ShouldBe(0);

        Directory.GetFiles(Path.Combine(_dir, "out"), "source-note-*").Length.ShouldBe(1);
    }

    [Fact]
    public void A_large_note_is_skipped_and_listed_and_binary_bytes_are_copied_unchanged()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        File.WriteAllBytes(Path.Combine(source, "license-big.txt"), new byte[NoteLimit + 1]);
        var binary = new byte[] { 0, 27, 91, 50, 74, 255, 254, 7 };
        File.WriteAllBytes(Path.Combine(source, "readme"), binary);
        File.WriteAllBytes(Path.Combine(source, "readme-edge.txt"), new byte[NoteLimit]);

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        var pack = Path.Combine(_dir, "test-pet");
        File.ReadAllBytes(Path.Combine(pack, "source-note-1.txt")).ShouldBe(binary);
        new FileInfo(Path.Combine(pack, "source-note-2.txt")).Length.ShouldBe(NoteLimit);
        Directory.GetFiles(pack, "source-note-*").Length.ShouldBe(2);
        Report(pack).ShouldContain($"skipped license-big.txt: larger than {NoteLimit} bytes");
        r.Out.ShouldNotContain("\u001b");
    }

    [Fact]
    public void Only_eight_notes_are_copied_and_the_rest_are_listed()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        for (var i = 0; i < 10; i++)
            ShimejiFixture.WriteText(Path.Combine(source, $"readme{i}.txt"), $"note {i}");

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        var pack = Path.Combine(_dir, "test-pet");
        Directory.GetFiles(pack, "source-note-*").Length.ShouldBe(8);
        Report(pack).ShouldContain("skipped readme8.txt: only 8 notes are copied");
        Report(pack).ShouldContain("skipped readme9.txt: only 8 notes are copied");
    }

    [Fact]
    public void A_linked_note_is_skipped()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var outside = Path.Combine(_dir, "outside.txt");
        File.WriteAllText(outside, "canary-linked-note");
        try { File.CreateSymbolicLink(Path.Combine(source, "LICENSE.txt"), outside); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("file links cannot be created here");
        }

        var r = ShimejiCli.Import(source);

        r.Code.ShouldBe(0, r.Out + r.Err);
        var pack = Path.Combine(_dir, "test-pet");
        Directory.GetFiles(pack, "source-note-*").ShouldBeEmpty();
        Report(pack).ShouldContain("skipped LICENSE.txt: links (symlink/junction)");
    }

    [Fact]
    public void Notes_are_kept_with_the_report_of_a_failed_import()
    {
        var source = MissingWalk();
        ShimejiFixture.WriteText(Path.Combine(source, "LICENSE.txt"), "terms");

        ShimejiCli.Import(source).Code.ShouldBe(1);

        var folder = Path.Combine(_dir, "test-pet-import-report");
        ShimejiCli.Entries(folder).ShouldBe(new[] { "import-report.txt", "source-note-1.txt" });
        Report(folder).ShouldContain("source-note-1.txt: copy of LICENSE.txt");
    }

    private double WalkFps(string source, string name, params string[] options)
    {
        var pack = Path.Combine(_dir, name);
        var r = ShimejiCli.Import(new[] { source, "--out", pack }.Concat(options).ToArray());
        r.Code.ShouldBe(0, r.Out + r.Err);
        return Manifest(pack).GetProperty("animations").GetProperty("walk").GetProperty("fps").GetDouble();
    }

    [Fact]
    public void Doubling_the_tick_length_halves_the_rate()
    {
        var source = ShimejiFixture.WriteStandard(_dir);

        var at40 = WalkFps(source, "at40", "--tick-ms", "40");
        var at80 = WalkFps(source, "at80", "--tick-ms", "80");

        at80.ShouldBe(at40 / 2, 0.001);
        WalkFps(source, "by-default").ShouldBe(at40, 0.001);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1000")]
    public void Tick_length_limits_are_accepted(string tick)
    {
        var source = ShimejiFixture.WriteStandard(_dir);

        WalkFps(source, "pack", "--tick-ms", tick).ShouldBeGreaterThan(0);
    }

    [Theory]
    [InlineData("right", false)]
    [InlineData("left", true)]
    public void Facing_can_be_chosen(string faces, bool facesLeft)
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        var pack = Path.Combine(_dir, "pack");

        ShimejiCli.Import(source, "--faces", faces, "--out", pack).Code.ShouldBe(0);

        Manifest(pack).GetProperty("facesLeft").GetBoolean().ShouldBe(facesLeft);
    }

    [Theory]
    [InlineData("--tick-ms", "0")]
    [InlineData("--tick-ms", "1001")]
    [InlineData("--tick-ms", "fast")]
    [InlineData("--tick-ms", "-5")]
    [InlineData("--tick-ms", "40.5")]
    [InlineData("--tick-ms")]
    [InlineData("--faces", "up")]
    [InlineData("--faces")]
    [InlineData("--pack")]
    [InlineData("--pack", " ")]
    [InlineData("--out")]
    [InlineData("--pack", "--faces", "left")]
    [InlineData("--faces", "left", "--faces", "right")]
    [InlineData("--speed", "3")]
    [InlineData("extra")]
    public void Bad_options_print_usage_and_write_nothing(params string[] options)
    {
        var source = ShimejiFixture.WriteStandard(_dir);

        var r = ShimejiCli.Import(new[] { source }.Concat(options).ToArray());

        r.Code.ShouldBe(2, r.Out + r.Err);
        r.Err.ShouldContain("[--tick-ms <1-1000>] [--faces left|right] [--pack <name>]");
        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download" });
    }

    [Fact]
    public void Pack_option_chooses_one_image_set()
    {
        var source = ShimejiFixture.WriteStandard(_dir);
        ShimejiFixture.WriteImages(Path.Combine(source, "img", "Other Pet"));

        var r = ShimejiCli.Import(source, "--pack", "Other Pet");

        r.Code.ShouldBe(0, r.Out + r.Err);
        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download", "other-pet" });
    }

    [Theory]
    [InlineData("Nobody")]
    [InlineData("..")]
    [InlineData("a/b")]
    public void Unknown_image_set_is_refused(string name)
    {
        var source = ShimejiFixture.WriteStandard(_dir);

        var r = ShimejiCli.Import(source, "--pack", name);

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("image set");
        ShimejiCli.Entries(_dir).ShouldBe(new[] { "download" });
    }

    [Fact]
    public void Pack_option_is_not_ignored_for_a_flat_source()
    {
        var source = Path.Combine(_dir, "flat");
        ShimejiFixture.WriteText(Path.Combine(source, "conf", "actions.xml"), ShimejiFixture.StandardXml());
        ShimejiFixture.WriteImages(source);

        var r = ShimejiCli.Import(source, "--pack", "Nobody");

        r.Code.ShouldBe(1, r.Out + r.Err);
        r.Err.ShouldContain("there is no image set");
    }

    private static ImportOptions Options(string source, string? target, string skins) =>
        new(source, target, 40, true, null) { SkinsFolder = skins };

    [Fact]
    public void Default_output_inside_the_skins_folder_is_refused_and_writes_nothing()
    {
        // A stand-in skins folder in the temp directory: the real one is never read or written.
        var skins = Path.Combine(_dir, "skins");
        var source = ShimejiFixture.WriteStandard(skins);
        var before = ShimejiCli.Snapshot(_dir);
        var error = new StringWriter();

        var code = ImportCommand.Run(Options(source, null, skins), new StringWriter(), error);

        code.ShouldBe(1);
        error.ToString().ShouldContain("inside the pet's skins folder");
        ShimejiCli.Snapshot(_dir).ShouldBe(before);
    }

    [Fact]
    public void Naming_the_output_allows_writing_in_the_skins_folder()
    {
        var skins = Path.Combine(_dir, "skins");
        var source = ShimejiFixture.WriteStandard(skins);
        var error = new StringWriter();

        var code = ImportCommand.Run(Options(source, Path.Combine(skins, "named"), skins), new StringWriter(), error);

        code.ShouldBe(0, error.ToString());
        PackCheck.Run(Path.Combine(skins, "named")).Ok.ShouldBeTrue();
    }

    [Fact]
    public void The_guarded_skins_folder_is_the_pets_own()
    {
        new ImportOptions("source", null, 40, true, null).SkinsFolder.ShouldBe(Path.Combine(AppPaths.DataRoot, "skins"));
    }
}
