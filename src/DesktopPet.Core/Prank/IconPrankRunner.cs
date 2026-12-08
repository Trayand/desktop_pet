using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Prank;

public enum IconRunStatus { Idle, Applying, Applied, Aborted }

public enum IconAbortReason
{
    None, ShellNotReady, AutoArrangeOn, AlignToGridOn, IconsHidden, JournalWriteFailed,
    NothingToMove, VerifyFailed, WriteFailed
}

/// <summary>
/// Write-ahead, stepwise icon prank (PRANK-02/03/04). The complete journal is saved BEFORE the first
/// write; a failed save means zero writes. Step performs at most one teleport per call, re-reading and
/// re-checking the shell first, and verifies each write by read-back within 1 px. The runner never
/// changes the user's Auto-arrange / Align-to-grid settings (it has no API to). Return is the
/// RestoreCoordinator's job (07-14); the only write made here besides Apply is the single immediate
/// Restore-purpose undo after a failed verify. Logs nothing.
/// </summary>
public sealed class IconPrankRunner
{
    private const int VerifyTolerancePx = 1;

    private readonly IDesktopShellReader _reader;
    private readonly IDesktopIconWriter _writer;
    private readonly IPrankJournalStore _store;
    private readonly PrankScheduler _scheduler;
    private readonly IPrankClock _clock;
    private readonly Random _rng;
    private readonly List<PxRect> _workAreas = new();
    private readonly List<PxRect> _occluders = new();
    private IconJournalEntry[] _entries = Array.Empty<IconJournalEntry>();

    public IconPrankRunner(IDesktopShellReader reader, IDesktopIconWriter writer, IPrankJournalStore store,
        PrankScheduler scheduler, IPrankClock clock, Random rng)
    {
        _reader = reader;
        _writer = writer;
        _store = store;
        _scheduler = scheduler;
        _clock = clock;
        _rng = rng;
    }

    public IconRunStatus Status { get; private set; } = IconRunStatus.Idle;
    public IconAbortReason AbortReason { get; private set; }
    public PrankJournal? Journal { get; private set; }
    public TimeSpan? ReturnDueAt { get; private set; }

    public bool ReturnDue() => ReturnDueAt is { } due && _clock.Elapsed >= due;

    public IconAbortReason Begin(IReadOnlyList<PxRect> workAreas, IReadOnlyList<PxRect> occluders, string layout, string createdUtc)
    {
        if (Status is IconRunStatus.Applying or IconRunStatus.Applied) return IconAbortReason.ShellNotReady;

        var read = _reader.ReadSnapshot();
        if (!read.Ok || read.Snapshot is null) return IconAbortReason.ShellNotReady;
        var reason = Check(read.Snapshot);
        if (reason != IconAbortReason.None) return reason;

        _workAreas.Clear();
        _workAreas.AddRange(workAreas);
        _occluders.Clear();
        _occluders.AddRange(occluders);

        var plan = IconPrankPlanner.Plan(read.Snapshot, workAreas, occluders, _rng);
        if (plan.Count == 0) return IconAbortReason.NothingToMove;

        _entries = plan
            .Select(m => new IconJournalEntry(m.NameHash, m.From.X, m.From.Y, m.To.X, m.To.Y, EntryState.Planned))
            .ToArray();
        var journal = new PrankJournal(PrankJournal.CurrentSchema, JournalPhase.Planned, createdUtc, layout, _entries,
            Array.Empty<WindowJournalEntry>());

        // Write-ahead: no shell write may happen unless this save succeeded.
        if (!_store.TrySave(journal)) return IconAbortReason.JournalWriteFailed;

        Journal = journal;
        Status = IconRunStatus.Applying;
        AbortReason = IconAbortReason.None;
        return IconAbortReason.None;
    }

    public void Step()
    {
        if (Status != IconRunStatus.Applying) return;

        var idx = Array.FindIndex(_entries, e => e.State == EntryState.Planned);
        if (idx < 0) { Complete(); return; }

        var read = _reader.ReadSnapshot();
        if (!read.Ok || read.Snapshot is null) { Abort(IconAbortReason.ShellNotReady); return; }
        var reason = Check(read.Snapshot);
        if (reason != IconAbortReason.None) { Abort(reason); return; }

        var e = _entries[idx];
        var dest = new PxPoint(e.ToX, e.ToY);
        if (ShellPreconditions.CanPlace(read.Snapshot, e.NameHash, dest, _workAreas, _occluders, read.Snapshot.IconSizePx) != WriteCheck.Ok)
        {
            Abort(IconAbortReason.WriteFailed);
            return;
        }

        if (!_scheduler.TryReserveWrite()) return;

        var w = _writer.MoveIcon(e.NameHash, e.ToX, e.ToY, MovePurpose.Apply);
        if (w.Failure != ShellFailure.None) { Abort(IconAbortReason.WriteFailed); return; }

        var pos = _reader.ReadPosition(e.NameHash);
        if (!pos.Ok || pos.Position is not { } p || !Near(p, e.ToX, e.ToY))
        {
            // Undo this one icon at once, then stop; remaining entries stay untouched.
            var back = _writer.MoveIcon(e.NameHash, e.FromX, e.FromY, MovePurpose.Restore);
            var undone = back.Ok && back.ReadBack is { } rb && Near(rb, e.FromX, e.FromY);
            _entries[idx] = e with { State = undone ? EntryState.Restored : EntryState.Moved };
            Abort(IconAbortReason.VerifyFailed);
            return;
        }

        _entries[idx] = e with { State = EntryState.Moved };
        if (_entries.All(x => x.State != EntryState.Planned)) Complete();
        else Save(JournalPhase.Applying);
    }

    private void Complete()
    {
        // Measured from the LAST move (D-02).
        ReturnDueAt = _clock.Elapsed + PrankScheduler.ReturnDelay;
        Status = IconRunStatus.Applied;
        Save(JournalPhase.Applied);
    }

    private void Abort(IconAbortReason reason)
    {
        Status = IconRunStatus.Aborted;
        AbortReason = reason;
        Save(JournalPhase.Applying);
    }

    private void Save(JournalPhase phase)
    {
        if (Journal is null) return;
        Journal = Journal with { Phase = phase, Icons = _entries.ToArray() };
        // A failed re-save is tolerable: the earlier journal already lists every planned destination.
        _store.TrySave(Journal);
    }

    private static IconAbortReason Check(DesktopSnapshot snap) =>
        ShellPreconditions.Evaluate(ShellHealthState.Healthy, snap) switch
        {
            IconShellState.Ready => IconAbortReason.None,
            IconShellState.AutoArrangeOn => IconAbortReason.AutoArrangeOn,
            IconShellState.AlignToGridOn => IconAbortReason.AlignToGridOn,
            IconShellState.IconsHidden => IconAbortReason.IconsHidden,
            _ => IconAbortReason.ShellNotReady,
        };

    private static bool Near(PxPoint p, int x, int y) =>
        Math.Abs(p.X - x) <= VerifyTolerancePx && Math.Abs(p.Y - y) <= VerifyTolerancePx;
}
