using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class RestoreCoordinatorTests
{
    private const string Layout = "L1";
    private static readonly string H1 = IconNameHash.Compute("one");
    private static readonly string H2 = IconNameHash.Compute("two");

    private sealed class MemStore : IPrankJournalStore
    {
        public int Saves { get; private set; }
        public int Deletes { get; private set; }
        public PrankJournal? Last { get; private set; }
        public JournalLoad Load(PxRect virtualScreen) => new(JournalLoadStatus.Missing, null, null);
        public bool TrySave(PrankJournal journal) { Saves++; Last = journal; return true; }
        public void Delete() => Deletes++;
    }

    private readonly FakeDesktopShell _shell = new();
    private readonly FakeWindowMover _win = new();
    private readonly MemStore _store = new();

    private RestoreCoordinator Sut() => new(_shell, _shell, _win, _store);

    private static PrankJournal J(IconJournalEntry[]? icons = null, WindowJournalEntry[]? wins = null, string layout = Layout) =>
        new(1, JournalPhase.Applied, "t", layout, icons ?? Array.Empty<IconJournalEntry>(), wins ?? Array.Empty<WindowJournalEntry>());

    private static IconJournalEntry E(string h, int fx = 10, int fy = 10, int tx = 300, int ty = 300) =>
        new(h, fx, fy, tx, ty, EntryState.Moved);

    private void Icon(string h, int x, int y) => _shell.Icons.Add(new IconSnapshot(h, x, y, true));

    [Fact]
    public void IconAtTo_IsWrittenBack_WithRestorePurpose()
    {
        Icon(H1, 300, 300);
        var o = Sut().Restore(J(new[] { E(H1) }), Layout);
        _shell.WriteCount.ShouldBe(1);
        _shell.LastPurpose.ShouldBe(MovePurpose.Restore);
        _shell.Icons[0].X.ShouldBe(10);
        o.IconsRestored.ShouldBe(1);
        o.Complete.ShouldBeTrue();
        _store.Deletes.ShouldBe(1);
    }

    [Fact]
    public void IconAlreadyAtFrom_CountsRestored_NoWrites()
    {
        Icon(H1, 10, 10);
        var o = Sut().Restore(J(new[] { E(H1) }), Layout);
        _shell.WriteCount.ShouldBe(0);
        o.IconsRestored.ShouldBe(1);
        o.Complete.ShouldBeTrue();
    }

    [Fact]
    public void IconElsewhere_IsUserMoved_Untouched()
    {
        Icon(H1, 555, 555);
        var o = Sut().Restore(J(new[] { E(H1) }), Layout);
        _shell.WriteCount.ShouldBe(0);
        o.IconsSkipped.ShouldBe(1);
        o.IconsRestored.ShouldBe(0);
        _shell.Icons[0].X.ShouldBe(555);
        o.Complete.ShouldBeTrue();
    }

    [Fact]
    public void MissingHash_IsSkipped()
    {
        var o = Sut().Restore(J(new[] { E(H1) }), Layout);
        _shell.WriteCount.ShouldBe(0);
        o.IconsSkipped.ShouldBe(1);
    }

    [Fact]
    public void DuplicateHash_IsAmbiguous_Skipped()
    {
        Icon(H1, 300, 300);
        Icon(H1, 300, 300);
        var o = Sut().Restore(J(new[] { E(H1) }), Layout);
        _shell.WriteCount.ShouldBe(0);
        o.IconsSkipped.ShouldBe(1);
    }

    [Fact]
    public void LayoutMismatch_RestoresOnlyItemsAtTo()
    {
        Icon(H1, 300, 300);
        Icon(H2, 10, 10);
        var o = Sut().Restore(J(new[] { E(H1), E(H2) }, layout: "OLD"), "NEW");
        _shell.WriteCount.ShouldBe(1);
        o.IconsRestored.ShouldBe(1);
        o.IconsSkipped.ShouldBe(1);
        o.Complete.ShouldBeTrue();
    }

    [Theory]
    [InlineData(ShellFailure.NotReady)]
    [InlineData(ShellFailure.Timeout)]
    [InlineData(ShellFailure.DeadObject)]
    [InlineData(ShellFailure.Abandoned)]
    [InlineData(ShellFailure.Unsupported)]
    public void ShellReadFailure_IsPending_NoWrites_JournalKept(ShellFailure f)
    {
        Icon(H1, 300, 300);
        _shell.ReadFailure = f;
        var j = J(new[] { E(H1) });
        var o = Sut().Restore(j, Layout);
        o.Pending.ShouldBeTrue();
        o.Complete.ShouldBeFalse();
        _shell.WriteCount.ShouldBe(0);
        _store.Deletes.ShouldBe(0);
        _store.Last!.Phase.ShouldBe(JournalPhase.Restoring);
        _store.Last.Icons.ShouldBe(j.Icons);
    }

    [Fact]
    public void ReadBackMismatch_LeavesEntryNonTerminal_OneAttempt()
    {
        Icon(H1, 300, 300);
        _shell.AutoRevertAfterWrites = 1;
        var o = Sut().Restore(J(new[] { E(H1) }), Layout);
        _shell.WriteCount.ShouldBe(1);
        o.Complete.ShouldBeFalse();
        o.IconsRestored.ShouldBe(0);
        _store.Deletes.ShouldBe(0);
        _store.Last!.Icons[0].State.ShouldBe(EntryState.Moved);
    }

    [Fact]
    public void WriteFailure_LeavesEntryNonTerminal()
    {
        Icon(H1, 300, 300);
        _shell.NextWriteFailure = ShellFailure.Timeout;
        var o = Sut().Restore(J(new[] { E(H1) }), Layout);
        o.Complete.ShouldBeFalse();
        _shell.WriteCount.ShouldBe(1);
    }

    [Fact]
    public void RetryAfterIncomplete_ThenCompletes()
    {
        Icon(H1, 300, 300);
        _shell.AutoRevertAfterWrites = 1;
        var c = Sut();
        c.Restore(J(new[] { E(H1) }), Layout);
        var o = c.Restore(_store.Last!, Layout);
        o.Complete.ShouldBeTrue();
        _shell.WriteCount.ShouldBe(2);
    }

    private static WindowJournalEntry W(long hwnd = 77, int pid = 5) =>
        new(hwnd, pid, new PxRect(100, 100, 400, 300), new PxRect(120, 110, 420, 310), EntryState.Moved);

    private void Win(PxRect rect, long hwnd = 77, int pid = 5) =>
        _win.Candidates.Add(new WindowCandidate(hwnd, pid, rect, "Cls", new PxRect(0, 0, 1920, 1080),
            true, false, false, false, false, true, false, false, false));

    [Fact]
    public void Window_AtNudged_IsRestoredExactly()
    {
        Win(new PxRect(120, 110, 420, 310));
        var o = Sut().Restore(J(wins: new[] { W() }), Layout);
        o.WindowsRestored.ShouldBe(1);
        o.WindowsTotal.ShouldBe(1);
        _win.SetPositionCalls.ShouldBe(1);
        _win.TryGetRect(77, out var r).ShouldBeTrue();
        r.ShouldBe(new PxRect(100, 100, 400, 300));
        o.Complete.ShouldBeTrue();
    }

    [Fact]
    public void Window_AtOriginal_RestoredWithoutWrite()
    {
        Win(new PxRect(100, 100, 400, 300));
        var o = Sut().Restore(J(wins: new[] { W() }), Layout);
        o.WindowsRestored.ShouldBe(1);
        _win.SetPositionCalls.ShouldBe(0);
    }

    [Fact]
    public void Window_UserMoved_LeftAlone()
    {
        Win(new PxRect(500, 500, 800, 700));
        var o = Sut().Restore(J(wins: new[] { W() }), Layout);
        o.WindowsRestored.ShouldBe(0);
        _win.SetPositionCalls.ShouldBe(0);
        o.Complete.ShouldBeTrue();
    }

    [Fact]
    public void Window_Missing_OrPidMismatch_Skipped()
    {
        Win(new PxRect(120, 110, 420, 310), hwnd: 78, pid: 9);
        var o = Sut().Restore(J(wins: new[] { W(77), W(78, 5) }), Layout);
        o.WindowsRestored.ShouldBe(0);
        _win.SetPositionCalls.ShouldBe(0);
        o.Complete.ShouldBeTrue();
    }

    [Fact]
    public void Window_Denied_StaysNonTerminal()
    {
        Win(new PxRect(120, 110, 420, 310));
        _win.DeniedHwnds.Add(77);
        var o = Sut().Restore(J(wins: new[] { W() }), Layout);
        o.Complete.ShouldBeFalse();
        _store.Deletes.ShouldBe(0);
    }

    [Fact]
    public void Incomplete_SavesAtMostTwice_AndDeletesNothing()
    {
        Icon(H1, 300, 300);
        _shell.AutoRevertAfterWrites = 1;
        Sut().Restore(J(new[] { E(H1) }), Layout);
        _store.Saves.ShouldBeLessThanOrEqualTo(2);
        _store.Deletes.ShouldBe(0);
    }

    [Fact]
    public void Complete_DeletesOnce_AndNeverSavesAtEnd()
    {
        Icon(H1, 300, 300);
        Sut().Restore(J(new[] { E(H1) }), Layout);
        _store.Deletes.ShouldBe(1);
        _store.Saves.ShouldBe(1);
    }

    [Fact]
    public void MixedIconsAndWindows_CountsMapCorrectly()
    {
        Icon(H1, 300, 300);
        Icon(H2, 9999, 9999);
        Win(new PxRect(120, 110, 420, 310));
        var o = Sut().Restore(J(new[] { E(H1), E(H2) }, new[] { W() }), Layout);
        o.IconsRestored.ShouldBe(1);
        o.IconsTotal.ShouldBe(2);
        o.IconsSkipped.ShouldBe(1);
        o.WindowsRestored.ShouldBe(1);
        o.Complete.ShouldBeTrue();
    }
}
