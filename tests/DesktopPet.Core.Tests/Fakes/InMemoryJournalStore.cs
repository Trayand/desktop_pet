using DesktopPet.Core.Prank;

namespace DesktopPet.Core.Tests.Fakes;

/// <summary>In-memory journal store. Never touches the real %APPDATA%\DesktopPet (D-16).</summary>
public sealed class InMemoryJournalStore : IPrankJournalStore
{
    public PrankJournal? Current { get; set; }
    public bool FailSaves { get; set; }
    public int SaveCount { get; private set; }
    public int DeleteCount { get; private set; }

    /// <summary>Called on every save attempt (before the failure check) so tests can snapshot other fakes.</summary>
    public Action<PrankJournal>? OnSave { get; set; }

    public JournalLoad Load(PxRect virtualScreen) =>
        Current is null
            ? new JournalLoad(JournalLoadStatus.Missing, null, null)
            : new JournalLoad(JournalLoadStatus.Ok, Current, null);

    public bool TrySave(PrankJournal journal)
    {
        OnSave?.Invoke(journal);
        if (FailSaves) return false;
        SaveCount++;
        Current = journal;
        return true;
    }

    public void Delete()
    {
        DeleteCount++;
        Current = null;
    }
}
