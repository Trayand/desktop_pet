using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Prank;

public enum NudgeRunStatus { Idle, Running, Finished }

public enum NudgeBeginResult { Started, JournalBusy, JournalWriteFailed, NotEligible }

/// <summary>
/// Journaled window nudge driver (PRANK-06, D-05). The journal entry (hwnd, pid, exact original rect,
/// nudged rect) is saved BEFORE the first SetPosition; a failed save means no move. Runs the pure
/// <see cref="WindowNudgeRun"/> sequence (+4, -4, original), verifying every step. Any failure restores
/// at once and marks the window ineligible; a window the user moved is left alone. The runner owns the
/// journal file while running, so it refuses to start when one already exists. Logs nothing.
/// </summary>
public sealed class WindowNudgeRunner
{
    private readonly IWindowMover _mover;
    private readonly IPrankJournalStore _store;
    private readonly IPrankClock _clock;

    private WindowNudgeRun? _run;
    private PrankJournal? _journal;
    private ISet<long> _ineligible = new HashSet<long>();
    private bool _started;
    private int _writes;
    private TimeSpan _nextAt;

    public WindowNudgeRunner(IWindowMover mover, IPrankJournalStore store, IPrankClock clock)
    {
        _mover = mover;
        _store = store;
        _clock = clock;
    }

    public NudgeRunStatus Status { get; private set; } = NudgeRunStatus.Idle;
    public NudgeEnd? End { get; private set; }

    public TimeSpan? UntilNextStep
    {
        get
        {
            if (Status != NudgeRunStatus.Running) return null;
            var d = _nextAt - _clock.Elapsed;
            return d < TimeSpan.Zero ? TimeSpan.Zero : d;
        }
    }

    public NudgeBeginResult Begin(WindowCandidate target, string layout, string createdUtc, ISet<long> ineligible)
    {
        if (Status == NudgeRunStatus.Running) return NudgeBeginResult.JournalBusy;
        if (WindowEligibility.Check(target, Environment.ProcessId, ineligible) != EligibilityResult.Ok)
            return NudgeBeginResult.NotEligible;
        if (!_mover.TryGetRect(target.Hwnd, out var observed) || observed != target.Rect)
            return NudgeBeginResult.NotEligible;

        if (_store.Load(target.MonitorWork).Status != JournalLoadStatus.Missing) return NudgeBeginResult.JournalBusy;

        var nudged = target.Rect.Offset(WindowEligibility.Amplitude, 0);
        var entry = new WindowJournalEntry(target.Hwnd, target.Pid, target.Rect, nudged, EntryState.Planned);
        var journal = new PrankJournal(PrankJournal.CurrentSchema, JournalPhase.Planned, createdUtc, layout,
            Array.Empty<IconJournalEntry>(), new[] { entry });

        // Write-ahead: no SetPosition unless this save succeeded.
        if (!_store.TrySave(journal)) return NudgeBeginResult.JournalWriteFailed;

        _journal = journal;
        _ineligible = ineligible;
        _run = new WindowNudgeRun(target);
        _started = false;
        _writes = 0;
        _nextAt = _clock.Elapsed;
        End = null;
        Status = NudgeRunStatus.Running;
        return NudgeBeginResult.Started;
    }

    public void Step()
    {
        if (Status != NudgeRunStatus.Running || _run is null) return;
        if (_clock.Elapsed < _nextAt) return;

        var hwnd = _run.Target.Hwnd;
        var haveRect = _mover.TryGetRect(hwnd, out var observed);
        NudgeCommand cmd;
        if (!_started)
        {
            _started = true;
            cmd = haveRect ? _run.Start(observed) : new NudgeCommand(NudgeAction.Done, 0, 0, NudgeEnd.Missing, null);
        }
        else
        {
            cmd = _run.Due(_clock.Elapsed, haveRect ? observed : null);
        }

        while (cmd.Action == NudgeAction.Move)
        {
            var isOriginal = cmd.X == _run.Original.Left && cmd.Y == _run.Original.Top;
            var res = _mover.SetPosition(hwnd, cmd.X, cmd.Y, isOriginal ? MovePurpose.Restore : MovePurpose.Apply);
            _writes++;

            PxRect? readBack = res.Ok ? res.ReadBack : (_mover.TryGetRect(hwnd, out var again) ? again : null);
            if (!res.Ok && !isOriginal && readBack == _run.Original)
            {
                // The write was refused and nothing moved: nothing to restore.
                Finish(NudgeEnd.VerifyFailed);
                return;
            }

            cmd = _run.AfterWrite(readBack);
            if (cmd.Action != NudgeAction.Done && _run.LastWritten != _run.Original && readBack is { } rb)
                SaveProgress(rb);
        }

        if (cmd.Action == NudgeAction.Wait)
            _nextAt = _clock.Elapsed + (cmd.WaitFor ?? WindowNudgeRun.StepInterval);
        else if (cmd.Action == NudgeAction.Done)
            Finish(cmd.End ?? NudgeEnd.UserMoved);
    }

    public void Cancel()
    {
        if (Status != NudgeRunStatus.Running || _run is null) return;
        var hwnd = _run.Target.Hwnd;

        if (_writes == 0) { Finish(NudgeEnd.Completed); return; }
        if (!_mover.TryGetRect(hwnd, out var cur)) { Finish(NudgeEnd.Missing); return; }
        if (cur == _run.Original) { Finish(NudgeEnd.Completed); return; }
        if (cur != _run.LastWritten) { Finish(NudgeEnd.UserMoved); return; }

        var res = _mover.SetPosition(hwnd, _run.Original.Left, _run.Original.Top, MovePurpose.Restore);
        Finish(res.Ok && res.ReadBack == _run.Original ? NudgeEnd.Completed : NudgeEnd.RestoreFailed);
    }

    private void SaveProgress(PxRect current)
    {
        if (_journal is null || _journal.Windows.Count == 0) return;
        var e = _journal.Windows[0] with { Nudged = current, State = EntryState.Moved };
        _journal = _journal with { Phase = JournalPhase.Applying, Windows = new[] { e } };
        // Tolerable if this fails: the earlier journal already names the original rect.
        _store.TrySave(_journal);
    }

    private void Finish(NudgeEnd end)
    {
        End = end;
        Status = NudgeRunStatus.Finished;
        if (_run is not null && end is NudgeEnd.VerifyFailed or NudgeEnd.RestoreFailed)
            _ineligible.Add(_run.Target.Hwnd);

        if (end == NudgeEnd.RestoreFailed)
        {
            // Keep a replayable record so startup restore retries.
            if (_journal is { Windows.Count: > 0 })
            {
                var e = _journal.Windows[0] with { State = EntryState.Moved };
                _store.TrySave(_journal with { Phase = JournalPhase.Restoring, Windows = new[] { e } });
            }
        }
        else
        {
            _store.Delete();
        }
    }
}
