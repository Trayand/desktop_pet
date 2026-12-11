using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

public class WindowNudgeRunnerTests
{
    private const long Hwnd = 100;
    private static readonly PxRect Orig = new(200, 200, 800, 600);

    /// <summary>Wraps the fake mover to record purposes and to script misbehaviour. Fakes only.</summary>
    private sealed class ScriptedMover : IWindowMover
    {
        public FakeWindowMover Inner { get; } = new();
        public List<MovePurpose> Purposes { get; } = new();
        public int? LieOnCall { get; set; }
        public bool DenyRestore { get; set; }
        private int _calls;

        public IReadOnlyList<WindowCandidate> EnumerateCandidates() => Inner.EnumerateCandidates();
        public bool TryGetRect(long hwnd, out PxRect rect) => Inner.TryGetRect(hwnd, out rect);
        public bool TryGetPid(long hwnd, out int pid) => Inner.TryGetPid(hwnd, out pid);

        public WindowMoveResult SetPosition(long hwnd, int x, int y, MovePurpose purpose)
        {
            _calls++;
            Purposes.Add(purpose);
            if (DenyRestore && purpose == MovePurpose.Restore) return new WindowMoveResult(WindowMoveFailure.Denied, null);
            if (LieOnCall == _calls) return Inner.SetPosition(hwnd, x + 10, y, purpose);
            return Inner.SetPosition(hwnd, x, y, purpose);
        }
    }

    private sealed class Rig
    {
        public ScriptedMover Mover { get; } = new();
        public InMemoryJournalStore Store { get; } = new();
        public FakePrankClock Clock { get; } = new();
        public WindowNudgeRunner Runner { get; }
        public HashSet<long> Ineligible { get; } = new();
        public WindowCandidate Target { get; }

        public Rig(bool maximized = false)
        {
            Target = new WindowCandidate(Hwnd, 4242, Orig, "Notepad", new PxRect(0, 0, 1920, 1040),
                true, false, maximized, false, false, true, false, false, false);
            Mover.Inner.Candidates.Add(Target);
            Runner = new WindowNudgeRunner(Mover, Store, Clock);
        }

        public NudgeBeginResult Begin() => Runner.Begin(Target, "L1", "2026-11-06T10:00:00Z", Ineligible);

        public PxRect Rect()
        {
            Mover.TryGetRect(Hwnd, out var r);
            return r;
        }

        public void RunToEnd()
        {
            for (var i = 0; i < 10 && Runner.Status == NudgeRunStatus.Running; i++)
            {
                Runner.Step();
                if (Runner.UntilNextStep is { } w) Clock.Advance(w);
            }
        }
    }

    [Fact]
    public void Begin_saves_journal_entry_before_any_move()
    {
        var r = new Rig();
        var movesAtSave = -1;
        r.Store.OnSave = _ => { if (movesAtSave < 0) movesAtSave = r.Mover.Inner.SetPositionCalls; };
        Assert.Equal(NudgeBeginResult.Started, r.Begin());
        Assert.Equal(0, movesAtSave);
        Assert.Equal(0, r.Mover.Inner.SetPositionCalls);
        var e = Assert.Single(r.Store.Current!.Windows);
        Assert.Equal((Hwnd, 4242, Orig, Orig.Offset(WindowEligibility.Amplitude, 0), EntryState.Planned), (e.Hwnd, e.Pid, e.Original, e.Nudged, e.State));
        Assert.Empty(r.Store.Current.Icons);
    }

    [Fact]
    public void Failed_save_means_no_move()
    {
        var r = new Rig();
        r.Store.FailSaves = true;
        Assert.Equal(NudgeBeginResult.JournalWriteFailed, r.Begin());
        r.Runner.Step();
        Assert.Equal(0, r.Mover.Inner.SetPositionCalls);
        Assert.Equal(NudgeRunStatus.Idle, r.Runner.Status);
    }

    [Fact]
    public void Ineligible_window_is_refused_without_save()
    {
        var r = new Rig(maximized: true);
        Assert.Equal(NudgeBeginResult.NotEligible, r.Begin());
        Assert.Equal(0, r.Store.SaveCount);
    }

    [Fact]
    public void Session_ineligible_window_is_refused()
    {
        var r = new Rig();
        r.Ineligible.Add(Hwnd);
        Assert.Equal(NudgeBeginResult.NotEligible, r.Begin());
    }

    [Fact]
    public void Existing_journal_means_busy()
    {
        var r = new Rig();
        r.Store.Current = new PrankJournal(1, JournalPhase.Applied, "t", "L", Array.Empty<IconJournalEntry>(), Array.Empty<WindowJournalEntry>());
        Assert.Equal(NudgeBeginResult.JournalBusy, r.Begin());
        Assert.Equal(0, r.Store.SaveCount);
        Assert.Equal(0, r.Mover.Inner.SetPositionCalls);
    }

    [Fact]
    public void Full_run_visits_plus_minus_original_and_ends_exact()
    {
        var r = new Rig();
        r.Begin();
        var seen = new List<PxRect>();
        for (var i = 0; i < 3; i++)
        {
            r.Runner.Step();
            seen.Add(r.Rect());
            if (r.Runner.UntilNextStep is { } w) r.Clock.Advance(w);
        }

        Assert.Equal(new[] { Orig.Offset(WindowEligibility.Amplitude, 0), Orig.Offset(-WindowEligibility.Amplitude, 0), Orig }, seen);
        Assert.Equal(NudgeRunStatus.Finished, r.Runner.Status);
        Assert.Equal(NudgeEnd.Completed, r.Runner.End);
        Assert.Equal(Orig, r.Rect());
        Assert.Null(r.Store.Current);
        Assert.True(r.Clock.Elapsed < TimeSpan.FromSeconds(0.6));
    }

    [Fact]
    public void Size_is_never_changed_and_purposes_are_apply_apply_restore()
    {
        var r = new Rig();
        r.Begin();
        r.RunToEnd();
        Assert.Equal(new[] { MovePurpose.Apply, MovePurpose.Apply, MovePurpose.Restore }, r.Mover.Purposes);
        Assert.Equal(Orig.Width, r.Rect().Width);
        Assert.Equal(Orig.Height, r.Rect().Height);
    }

    [Fact]
    public void Journal_is_updated_after_a_move_so_a_crash_is_replayable()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Step();
        var e = Assert.Single(r.Store.Current!.Windows);
        Assert.Equal(EntryState.Moved, e.State);
        Assert.Equal(Orig, e.Original);
    }

    [Fact]
    public void User_moved_window_is_left_alone()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Step();
        r.Mover.Inner.ExternalMove(Hwnd, 900, 300);
        r.Clock.Advance(TimeSpan.FromMilliseconds(200));
        var calls = r.Mover.Inner.SetPositionCalls;
        r.Runner.Step();
        Assert.Equal(NudgeEnd.UserMoved, r.Runner.End);
        Assert.Equal(calls, r.Mover.Inner.SetPositionCalls);
        Assert.Equal(new PxRect(900, 300, 1500, 700), r.Rect());
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Denied_first_write_ends_without_displacement_and_marks_ineligible()
    {
        var r = new Rig();
        r.Mover.Inner.DeniedHwnds.Add(Hwnd);
        r.Begin();
        r.Runner.Step();
        Assert.Equal(NudgeEnd.VerifyFailed, r.Runner.End);
        Assert.Equal(Orig, r.Rect());
        Assert.Equal(1, r.Mover.Inner.SetPositionCalls);
        Assert.Contains(Hwnd, r.Ineligible);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Bad_readback_restores_at_once_and_marks_ineligible()
    {
        var r = new Rig();
        r.Mover.LieOnCall = 1;
        r.Begin();
        r.Runner.Step();
        Assert.Equal(NudgeEnd.VerifyFailed, r.Runner.End);
        Assert.Equal(Orig, r.Rect());
        Assert.Equal(MovePurpose.Restore, r.Mover.Purposes[^1]);
        Assert.Contains(Hwnd, r.Ineligible);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Window_closed_mid_run_ends_missing_and_deletes_journal()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Step();
        r.Mover.Inner.Candidates.Clear();
        r.Clock.Advance(TimeSpan.FromMilliseconds(200));
        r.Runner.Step();
        Assert.Equal(NudgeEnd.Missing, r.Runner.End);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Cancel_restores_exactly()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Step();
        Assert.NotEqual(Orig, r.Rect());
        r.Runner.Cancel();
        Assert.Equal(Orig, r.Rect());
        Assert.Equal(NudgeEnd.Completed, r.Runner.End);
        Assert.Equal(MovePurpose.Restore, r.Mover.Purposes[^1]);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Cancel_before_any_write_makes_no_move()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Cancel();
        Assert.Equal(0, r.Mover.Inner.SetPositionCalls);
        Assert.Null(r.Store.Current);
        Assert.Equal(NudgeRunStatus.Finished, r.Runner.Status);
    }

    [Fact]
    public void Cancel_leaves_a_user_moved_window()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Step();
        r.Mover.Inner.ExternalMove(Hwnd, 50, 50);
        var calls = r.Mover.Inner.SetPositionCalls;
        r.Runner.Cancel();
        Assert.Equal(calls, r.Mover.Inner.SetPositionCalls);
        Assert.Equal(NudgeEnd.UserMoved, r.Runner.End);
    }

    [Fact]
    public void Failed_final_restore_keeps_the_journal_entry()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Step();
        r.Mover.DenyRestore = true;
        r.Runner.Cancel();
        Assert.Equal(NudgeEnd.RestoreFailed, r.Runner.End);
        var e = Assert.Single(r.Store.Current!.Windows);
        Assert.Equal(EntryState.Moved, e.State);
        Assert.Equal(Orig, e.Original);
        Assert.Contains(Hwnd, r.Ineligible);
    }

    [Fact]
    public void Until_next_step_follows_the_200ms_cadence()
    {
        var r = new Rig();
        Assert.Null(r.Runner.UntilNextStep);
        r.Begin();
        Assert.Equal(TimeSpan.Zero, r.Runner.UntilNextStep);
        r.Runner.Step();
        Assert.Equal(TimeSpan.FromMilliseconds(200), r.Runner.UntilNextStep);
        r.Runner.Step();
        Assert.Equal(1, r.Mover.Inner.SetPositionCalls);
    }
}
