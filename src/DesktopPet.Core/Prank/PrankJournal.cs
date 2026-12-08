namespace DesktopPet.Core.Prank;

public enum JournalPhase { Planned, Applying, Applied, Restoring, Done }

public enum EntryState { Planned, Moved, Restored, SkippedUserMoved, SkippedMissing, SkippedAmbiguous, SkippedLayout }

/// <summary>One icon the pet moved. Identified by name hash only (D-17); never a name or path.</summary>
public sealed record IconJournalEntry(string NameHash, int FromX, int FromY, int ToX, int ToY, EntryState State);

/// <summary>One window the pet nudged. Carries ids and rects only; never a title (D-17).</summary>
public sealed record WindowJournalEntry(long Hwnd, int Pid, PxRect Original, PxRect Nudged, EntryState State);

/// <summary>Write-ahead record of everything a prank touched (D-17, PRANK-03).</summary>
public sealed record PrankJournal(
    int SchemaVersion,
    JournalPhase Phase,
    string CreatedUtc,
    string Layout,
    IReadOnlyList<IconJournalEntry> Icons,
    IReadOnlyList<WindowJournalEntry> Windows)
{
    public const int CurrentSchema = 1;
    public const long MaxBytes = 64 * 1024;
    public const int MaxIcons = 300;
    public const int MaxWindows = 8;
    public const int MaxLayoutChars = 64;
    public const int CoordinateSlackPx = 2000;
}

public enum JournalLoadStatus { Missing, Ok, Rejected }

public sealed record JournalLoad(JournalLoadStatus Status, PrankJournal? Journal, string? Reason);

/// <summary>Port only; the atomic file implementation lives in the platform/app layer.</summary>
public interface IPrankJournalStore
{
    JournalLoad Load(PxRect virtualScreen);
    bool TrySave(PrankJournal journal);
    void Delete();
}
