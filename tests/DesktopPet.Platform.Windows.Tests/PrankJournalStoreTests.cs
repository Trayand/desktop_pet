using DesktopPet.Core;
using DesktopPet.Core.Prank;
using DesktopPet.Platform.Windows.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public sealed class PrankJournalStoreTests : IDisposable
{
    private static readonly PxRect Screen = new(0, 0, 1920, 1080);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "PrankJournalStoreTests-" + Guid.NewGuid().ToString("N"));

    public PrankJournalStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static PrankJournal Sample(string layout = "lay") => new(
        PrankJournal.CurrentSchema, JournalPhase.Applied, "2026-01-01T00:00:00Z", layout,
        new List<IconJournalEntry>(),
        new List<WindowJournalEntry> { new(10, 20, new PxRect(0, 0, 100, 100), new PxRect(5, 5, 105, 105), EntryState.Moved) });

    private string JournalPath => Path.Combine(_dir, "prank-journal.json");

    [Fact]
    public void Save_then_load_round_trips()
    {
        var s = new PrankJournalStore(_dir);
        s.TrySave(Sample()).ShouldBeTrue();
        var l = s.Load(Screen);
        l.Status.ShouldBe(JournalLoadStatus.Ok);
        l.Journal!.Windows.Count.ShouldBe(1);
        l.Journal.Windows[0].Hwnd.ShouldBe(10);
    }

    [Fact]
    public void File_name_is_prank_journal_json_and_no_tmp_remains()
    {
        new PrankJournalStore(_dir).TrySave(Sample()).ShouldBeTrue();
        File.Exists(JournalPath).ShouldBeTrue();
        Directory.GetFiles(_dir).Select(Path.GetFileName).ShouldBe(new[] { "prank-journal.json" });
    }

    [Fact]
    public void Missing_file_is_Missing()
        => new PrankJournalStore(_dir).Load(Screen).Status.ShouldBe(JournalLoadStatus.Missing);

    [Fact]
    public void Save_fails_closed_when_root_is_a_file()
    {
        var rootFile = Path.Combine(_dir, "notadir");
        File.WriteAllText(rootFile, "x");
        new PrankJournalStore(rootFile).TrySave(Sample()).ShouldBeFalse();
    }

    [Fact]
    public void Failed_save_leaves_previous_journal_untouched()
    {
        var s = new PrankJournalStore(_dir);
        s.TrySave(Sample("first")).ShouldBeTrue();
        var before = File.ReadAllBytes(JournalPath);
        // block the temp path with a directory so the write fails
        Directory.CreateDirectory(JournalPath + ".tmp");
        s.TrySave(Sample("second")).ShouldBeFalse();
        File.ReadAllBytes(JournalPath).ShouldBe(before);
    }

    [Fact]
    public void Oversized_file_is_Rejected_and_kept()
    {
        File.WriteAllBytes(JournalPath, new byte[65537]);
        var l = new PrankJournalStore(_dir).Load(Screen);
        l.Status.ShouldBe(JournalLoadStatus.Rejected);
        File.Exists(JournalPath).ShouldBeTrue();
    }

    [Fact]
    public void Non_json_is_Rejected_and_kept()
    {
        File.WriteAllText(JournalPath, "not json at all");
        new PrankJournalStore(_dir).Load(Screen).Status.ShouldBe(JournalLoadStatus.Rejected);
        File.Exists(JournalPath).ShouldBeTrue();
    }

    [Fact]
    public void Wrong_schema_is_Rejected_and_kept()
    {
        File.WriteAllText(JournalPath, "{\"SchemaVersion\":99,\"Phase\":\"Applied\"}");
        new PrankJournalStore(_dir).Load(Screen).Status.ShouldBe(JournalLoadStatus.Rejected);
        File.Exists(JournalPath).ShouldBeTrue();
    }

    [Fact]
    public void Over_cap_counts_are_Rejected_and_kept()
    {
        var wins = string.Join(",", Enumerable.Range(0, 9).Select(i =>
            "{\"Hwnd\":" + (i + 1) + ",\"Pid\":1,\"Original\":{\"Left\":0,\"Top\":0,\"Right\":10,\"Bottom\":10},\"Nudged\":{\"Left\":1,\"Top\":1,\"Right\":11,\"Bottom\":11},\"State\":\"Moved\"}"));
        File.WriteAllText(JournalPath, "{\"SchemaVersion\":1,\"Phase\":\"Applied\",\"CreatedUtc\":\"x\",\"Layout\":\"l\",\"Icons\":[],\"Windows\":[" + wins + "]}");
        new PrankJournalStore(_dir).Load(Screen).Status.ShouldBe(JournalLoadStatus.Rejected);
        File.Exists(JournalPath).ShouldBeTrue();
    }

    [Fact]
    public void Delete_removes_file_and_tolerates_missing()
    {
        var s = new PrankJournalStore(_dir);
        s.TrySave(Sample()).ShouldBeTrue();
        s.Delete();
        File.Exists(JournalPath).ShouldBeFalse();
        Should.NotThrow(() => s.Delete());
    }

    [Fact]
    public void Path_like_layout_writes_only_the_one_file()
    {
        new PrankJournalStore(_dir).TrySave(Sample(@"..\..\evil\x")).ShouldBeTrue();
        Directory.GetFileSystemEntries(_dir).Length.ShouldBe(1);
    }
}
