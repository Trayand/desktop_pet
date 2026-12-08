using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

public class IconPrankRunnerTests
{
    private static readonly PxRect[] Work = { new(0, 0, 1920, 1040) };
    private static readonly PxRect[] NoOcc = Array.Empty<PxRect>();
    private const string Layout = "L1";
    private const string Now = "2026-11-06T10:00:00Z";

    private sealed class Rig
    {
        public FakeDesktopShell Shell { get; } = new();
        public InMemoryJournalStore Store { get; } = new();
        public FakePrankClock Clock { get; } = new();
        public PrankScheduler Scheduler { get; }
        public IconPrankRunner Runner { get; }

        public Rig(int seed = 3, bool fileSystem = true)
        {
            // Irregular positions so the grid heuristic does not flag Align-to-grid.
            Shell.Icons.Add(new IconSnapshot("a", 600, 400, fileSystem));
            Shell.Icons.Add(new IconSnapshot("b", 677, 403, fileSystem));
            Shell.Icons.Add(new IconSnapshot("c", 755, 501, fileSystem));
            Shell.Icons.Add(new IconSnapshot("d", 1000, 300, fileSystem));
            Shell.Icons.Add(new IconSnapshot("e", 1200, 700, fileSystem));
            Scheduler = new PrankScheduler(Clock, new Random(1));
            Runner = new IconPrankRunner(Shell, Shell, Store, Scheduler, Clock, new Random(seed));
        }

        public IconAbortReason Begin() => Runner.Begin(Work, NoOcc, Layout, Now);

        public void StepAll()
        {
            for (var i = 0; i < 6; i++)
            {
                Runner.Step();
                Clock.Advance(TimeSpan.FromSeconds(1));
            }
        }
    }

    [Fact]
    public void Begin_saves_planned_journal_with_zero_writes()
    {
        var r = new Rig();
        Assert.Equal(IconAbortReason.None, r.Begin());
        Assert.Equal(IconRunStatus.Applying, r.Runner.Status);
        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Equal(1, r.Store.SaveCount);
        Assert.Equal(JournalPhase.Planned, r.Store.Current!.Phase);
        Assert.Equal(Layout, r.Store.Current.Layout);
        Assert.Equal(Now, r.Store.Current.CreatedUtc);
        Assert.InRange(r.Store.Current.Icons.Count, 1, 2);
        Assert.All(r.Store.Current.Icons, e => Assert.Equal(EntryState.Planned, e.State));
    }

    [Fact]
    public void First_save_happens_before_the_first_move()
    {
        var r = new Rig();
        var writesAtFirstSave = -1;
        r.Store.OnSave = _ => { if (writesAtFirstSave < 0) writesAtFirstSave = r.Shell.WriteCount; };
        r.Begin();
        Assert.Equal(0, writesAtFirstSave);
        Assert.Equal(0, r.Shell.WriteCount);
        r.Runner.Step();
        Assert.Equal(1, r.Shell.WriteCount);
    }

    [Fact]
    public void Failed_save_means_zero_writes()
    {
        var r = new Rig();
        r.Store.FailSaves = true;
        Assert.Equal(IconAbortReason.JournalWriteFailed, r.Begin());
        r.StepAll();
        Assert.Equal(0, r.Shell.WriteCount);
        Assert.NotEqual(IconRunStatus.Applying, r.Runner.Status);
    }

    [Fact]
    public void Auto_arrange_on_aborts_with_no_save_and_no_write()
    {
        var r = new Rig();
        r.Shell.AutoArrange = true;
        Assert.Equal(IconAbortReason.AutoArrangeOn, r.Begin());
        Assert.Equal(0, r.Store.SaveCount);
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Align_to_grid_on_aborts()
    {
        var r = new Rig();
        r.Shell.SnapToGrid = true;
        Assert.Equal(IconAbortReason.AlignToGridOn, r.Begin());
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Unknown_grid_setting_fails_closed()
    {
        var r = new Rig();
        r.Shell.SnapToGrid = null;
        Assert.Equal(IconAbortReason.AlignToGridOn, r.Begin());
    }

    [Fact]
    public void Hidden_icons_abort()
    {
        var r = new Rig();
        r.Shell.IconsHidden = true;
        Assert.Equal(IconAbortReason.IconsHidden, r.Begin());
        Assert.Equal(0, r.Store.SaveCount);
    }

    [Fact]
    public void Unreadable_shell_aborts_not_ready()
    {
        var r = new Rig();
        r.Shell.ReadFailure = ShellFailure.Timeout;
        Assert.Equal(IconAbortReason.ShellNotReady, r.Begin());
        Assert.Equal(0, r.Store.SaveCount);
    }

    [Fact]
    public void Nothing_to_move_when_no_file_system_icons()
    {
        var r = new Rig(fileSystem: false);
        Assert.Equal(IconAbortReason.NothingToMove, r.Begin());
        Assert.Equal(0, r.Store.SaveCount);
    }

    [Fact]
    public void Step_writes_at_most_once_per_call_and_throttles_to_one_second()
    {
        var r = new Rig();
        r.Begin();
        r.Runner.Step();
        r.Runner.Step();
        Assert.Equal(1, r.Shell.WriteCount);
        r.Clock.Advance(TimeSpan.FromMilliseconds(999));
        r.Runner.Step();
        Assert.Equal(1, r.Shell.WriteCount);
    }

    [Fact]
    public void Writes_are_apply_purpose_and_total_at_most_two()
    {
        var r = new Rig();
        r.Begin();
        var count = r.Store.Current!.Icons.Count;
        r.StepAll();
        Assert.Equal(count, r.Shell.WriteCount);
        Assert.True(r.Shell.WriteCount <= 2);
        Assert.Equal(MovePurpose.Apply, r.Shell.LastPurpose);
        Assert.Equal(IconRunStatus.Applied, r.Runner.Status);
    }

    [Fact]
    public void Journal_is_resaved_after_each_move()
    {
        var r = new Rig();
        r.Begin();
        var before = r.Store.SaveCount;
        r.Runner.Step();
        Assert.True(r.Store.SaveCount > before);
        Assert.Contains(r.Store.Current!.Icons, e => e.State == EntryState.Moved);
    }

    [Fact]
    public void After_all_moves_phase_is_applied_and_icons_are_at_destination()
    {
        var r = new Rig();
        r.Begin();
        r.StepAll();
        Assert.Equal(JournalPhase.Applied, r.Store.Current!.Phase);
        foreach (var e in r.Store.Current.Icons)
        {
            Assert.Equal(EntryState.Moved, e.State);
            var icon = r.Shell.Icons.Single(i => i.NameHash == e.NameHash);
            Assert.Equal((e.ToX, e.ToY), (icon.X, icon.Y));
        }
    }

    [Fact]
    public void Verify_failure_undoes_with_restore_purpose_and_stops()
    {
        var r = new Rig();
        r.Begin();
        var first = r.Store.Current!.Icons[0];
        r.Shell.AutoRevertAfterWrites = 1;
        r.Runner.Step();
        Assert.Equal(IconRunStatus.Aborted, r.Runner.Status);
        Assert.Equal(IconAbortReason.VerifyFailed, r.Runner.AbortReason);
        Assert.Equal(MovePurpose.Restore, r.Shell.LastPurpose);
        var icon = r.Shell.Icons.Single(i => i.NameHash == first.NameHash);
        Assert.Equal((first.FromX, first.FromY), (icon.X, icon.Y));
        Assert.Equal(EntryState.Restored, r.Store.Current.Icons[0].State);
        Assert.All(r.Store.Current.Icons.Skip(1), e => Assert.Equal(EntryState.Planned, e.State));
        var writes = r.Shell.WriteCount;
        r.StepAll();
        Assert.Equal(writes, r.Shell.WriteCount);
    }

    [Fact]
    public void Write_failure_aborts()
    {
        var r = new Rig();
        r.Begin();
        r.Shell.NextWriteFailure = ShellFailure.Refused;
        r.Runner.Step();
        Assert.Equal(IconRunStatus.Aborted, r.Runner.Status);
        Assert.Equal(IconAbortReason.WriteFailed, r.Runner.AbortReason);
    }

    [Fact]
    public void Auto_arrange_turning_on_between_steps_stops_further_writes()
    {
        var r = new Rig();
        r.Begin();
        if (r.Store.Current!.Icons.Count < 2) return;
        r.Runner.Step();
        Assert.Equal(1, r.Shell.WriteCount);
        r.Shell.AutoArrange = true;
        r.Clock.Advance(TimeSpan.FromSeconds(2));
        r.Runner.Step();
        Assert.Equal(1, r.Shell.WriteCount);
        Assert.Equal(IconRunStatus.Aborted, r.Runner.Status);
        Assert.Equal(IconAbortReason.AutoArrangeOn, r.Runner.AbortReason);
    }

    [Fact]
    public void Return_is_due_two_minutes_after_the_last_move()
    {
        var r = new Rig();
        r.Begin();
        Assert.False(r.Runner.ReturnDue());
        Assert.Null(r.Runner.ReturnDueAt);
        r.StepAll();
        Assert.Equal(IconRunStatus.Applied, r.Runner.Status);
        var due = r.Runner.ReturnDueAt!.Value;
        Assert.True(due >= PrankScheduler.ReturnDelay);
        Assert.False(r.Runner.ReturnDue());
        r.Clock.Advance(due - r.Clock.Elapsed - TimeSpan.FromMilliseconds(1));
        Assert.False(r.Runner.ReturnDue());
        r.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(r.Runner.ReturnDue());
    }

    [Fact]
    public void Return_via_coordinator_restores_icons_and_leaves_user_moved_ones()
    {
        var r = new Rig();
        r.Begin();
        r.StepAll();
        var journal = r.Runner.Journal!;
        var entries = journal.Icons;
        // The user drags the first moved icon somewhere else.
        var moved = entries[0];
        var idx = r.Shell.Icons.FindIndex(i => i.NameHash == moved.NameHash);
        r.Shell.Icons[idx] = r.Shell.Icons[idx] with { X = 1500, Y = 900 };

        var coord = new RestoreCoordinator(r.Shell, r.Shell, new FakeWindowMover(), r.Store);
        var outcome = coord.Restore(journal, Layout);

        Assert.True(outcome.Complete);
        Assert.Equal(1, outcome.IconsSkipped);
        Assert.Equal((1500, 900), (r.Shell.Icons[idx].X, r.Shell.Icons[idx].Y));
        foreach (var e in entries.Skip(1))
        {
            var icon = r.Shell.Icons.Single(i => i.NameHash == e.NameHash);
            Assert.Equal((e.FromX, e.FromY), (icon.X, icon.Y));
        }
    }

    [Fact]
    public void Runner_has_no_way_to_change_user_settings()
    {
        // The runner only holds a reader and an icon writer; neither exposes AutoArrange/SnapToGrid setters.
        var members = typeof(IDesktopIconWriter).GetMethods().Select(m => m.Name).ToArray();
        Assert.Equal(new[] { "MoveIcon" }, members);
    }
}
