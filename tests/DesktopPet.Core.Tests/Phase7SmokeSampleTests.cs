using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Keeps the journals planted by scripts/phase7-smoke.ps1 in sync with the real parser: the valid sample must parse,
/// the oversized filler must be rejected as too large and the malformed text must be rejected. Pure text and the
/// real codec; no app, no files outside the repo script, no environment.
/// </summary>
public class Phase7SmokeSampleTests
{
    /// <summary>The exact text the smoke writes for case C2. Keep identical to the literal in the script.</summary>
    public const string ValidJournal =
        "{\"schemaVersion\":1,\"phase\":\"Applied\",\"createdUtc\":\"2026-11-06T09:00:00Z\",\"layout\":\"phase7-smoke-layout\"," +
        "\"icons\":[{\"nameHash\":\"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef\"," +
        "\"fromX\":100,\"fromY\":100,\"toX\":300,\"toY\":200,\"state\":\"Moved\"}],\"windows\":[]}";

    public const string MalformedJournal = "{not json";

    /// <summary>Size of the oversized filler the smoke writes for case C3.</summary>
    public const int OversizedBytes = 70000;

    private static readonly PxRect Screen = new(0, 0, 3840, 2160);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    [Fact]
    public void The_valid_sample_journal_is_accepted_by_the_real_parser()
    {
        Assert.True(PrankJournalCodec.TryParse(ValidJournal, ValidJournal.Length, Screen, out var j, out var reason), reason);
        Assert.NotNull(j);
        Assert.Equal(1, j!.SchemaVersion);
        Assert.Equal(JournalPhase.Applied, j.Phase);
        var icon = Assert.Single(j.Icons);
        Assert.Equal(EntryState.Moved, icon.State);
        Assert.True(IconNameHash.IsValid(icon.NameHash));
        Assert.Empty(j.Windows);
    }

    [Fact]
    public void The_valid_sample_is_small_enough_to_be_under_the_size_cap()
    {
        Assert.True(ValidJournal.Length < PrankJournal.MaxBytes);
    }

    [Fact]
    public void A_70000_byte_filler_is_rejected_as_too_large()
    {
        Assert.True(OversizedBytes > PrankJournal.MaxBytes);
        var filler = ValidJournal + new string(' ', OversizedBytes - ValidJournal.Length);
        Assert.Equal(OversizedBytes, filler.Length);
        Assert.False(PrankJournalCodec.TryParse(filler, filler.Length, Screen, out var j, out var reason));
        Assert.Null(j);
        Assert.Equal("too-large", reason);
    }

    [Fact]
    public void The_malformed_text_is_rejected_by_the_real_parser()
    {
        Assert.False(PrankJournalCodec.TryParse(MalformedJournal, MalformedJournal.Length, Screen, out var j, out var reason));
        Assert.Null(j);
        Assert.Equal("malformed", reason);
    }

    [Fact]
    public void The_smoke_script_plants_exactly_these_texts()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "scripts", "phase7-smoke.ps1"));
        Assert.Contains(ValidJournal, script);
        Assert.Contains("'" + MalformedJournal + "'", script);
        Assert.Contains(OversizedBytes.ToString(), script);
    }
}
