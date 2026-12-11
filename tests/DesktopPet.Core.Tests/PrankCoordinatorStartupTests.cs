using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Fake-only harness for the coordinator tests. No real desktop, cursor, registry or AppData is touched.</summary>
internal sealed class CoordRig
{
    public static readonly PxRect Work = new(0, 0, 1920, 1040);

    public FakeDesktopShell Shell { get; } = new();
    public FakeWindowMover Windows { get; } = new();
    public FakeCursorPort Cursor { get; } = new();
    public FakeForegroundProbe Probe { get; } = new();
    public InMemoryJournalStore Store { get; } = new();
    public FakePrankClock Clock { get; } = new();
    public FakePrankPet Pet { get; }
    public Func<PrankKind, PrankDecision> Evaluate { get; set; } = _ => new PrankDecision(false, PrankBlockReason.ToggleOff);
    public ActivityLevel Level { get; set; } = ActivityLevel.Normal;
    public string LayoutText { get; set; } = "L1";
    public PrankCoordinator Coord { get; }

    public CoordRig(int seed = 5, Func<FakeDesktopShell, IDesktopShellReader>? wrapReader = null)
    {
        Shell.Icons.Add(new IconSnapshot("a", 600, 400, true));
        Shell.Icons.Add(new IconSnapshot("b", 677, 403, true));
        Shell.Icons.Add(new IconSnapshot("c", 755, 501, true));
        Shell.Icons.Add(new IconSnapshot("d", 1000, 300, true));
        Shell.Icons.Add(new IconSnapshot("e", 1200, 700, true));
        Cursor.Idle = TimeSpan.FromSeconds(30);
        Cursor.Position = new PxPoint(500, 500);
        Pet = new FakePrankPet(Clock);

        var ports = new PrankCoordinatorPorts(wrapReader?.Invoke(Shell) ?? Shell, Shell, Windows, Cursor, Probe, Store, Clock, new Random(seed), Pet);
        var inputs = new PrankCoordinatorInputs(
            k => Evaluate(k),
            () => Level,
            () => new[] { Work },
            () => Array.Empty<PxRect>(),
            () => Work,
            () => LayoutText,
            () => "2026-11-06T10:00:00Z",
            () => new PxPoint(900, 600),
            () => Work,
            () => 4242);
        Coord = new PrankCoordinator(ports, inputs);
    }

    public static PrankDecision Allow => new(true, PrankBlockReason.Allowed);

    public void AllowAll() => Evaluate = _ => Allow;

    public void Advance(double seconds) => Clock.Advance(TimeSpan.FromSeconds(seconds));

    /// <summary>A journal of one moved icon plus the icon sitting at its 'to' spot (so restore succeeds).</summary>
    public PrankJournal MovedIconJournal(string hash = "a", int toX = 800, int toY = 500, EntryState state = EntryState.Moved)
    {
        var i = Shell.Icons.FindIndex(x => x.NameHash == hash);
        var orig = Shell.Icons[i];
        Shell.Icons[i] = orig with { X = toX, Y = toY };
        return new PrankJournal(PrankJournal.CurrentSchema, JournalPhase.Applied, "2026-11-06T09:00:00Z", LayoutText,
            new[] { new IconJournalEntry(hash, orig.X, orig.Y, toX, toY, state) }, Array.Empty<WindowJournalEntry>());
    }

    public List<PrankNotice> Collect()
    {
        var list = new List<PrankNotice>();
        Coord.Subscribe(list.Add);
        return list;
    }
}

public class PrankCoordinatorStartupTests
{
    [Fact]
    public void Constructor_never_starts_the_replay()
    {
        var r = new CoordRig();
        r.Store.Current = r.MovedIconJournal();
        Assert.Equal(0, r.Shell.ReadCount);
        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Equal(0, r.Store.SaveCount);
    }

    [Fact]
    public void Start_without_journal_does_nothing()
    {
        var r = new CoordRig();
        var got = r.Collect();
        r.Coord.Start();
        Assert.Empty(got);
        Assert.False(r.Coord.RestorePending);
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Start_restores_leftover_journal_with_all_toggles_off()
    {
        var r = new CoordRig(); // Evaluate denies everything (toggles off, constants false)
        r.Store.Current = r.MovedIconJournal();
        r.Coord.Start();
        Assert.Equal(1, r.Shell.WriteCount);
        Assert.Equal(MovePurpose.Restore, r.Shell.LastPurpose);
        Assert.Equal(600, r.Shell.Icons[0].X);
        Assert.Equal(400, r.Shell.Icons[0].Y);
        Assert.Null(r.Store.Current);
        Assert.False(r.Coord.RestorePending);
    }

    [Fact]
    public void Notice_raised_before_subscribe_is_delivered_once_on_subscribe()
    {
        var r = new CoordRig();
        r.Store.Current = r.MovedIconJournal();
        r.Coord.Start(); // nobody subscribed yet
        var first = new List<PrankNotice>();
        r.Coord.Subscribe(first.Add);
        var n = Assert.Single(first);
        Assert.Equal(PrankNoticeKind.StartupRestored, n.Kind);
        Assert.Equal(new RestoreCounts(1, 1), n.Counts);

        var second = new List<PrankNotice>();
        r.Coord.Subscribe(second.Add);
        Assert.Empty(second);
        Assert.Single(first);
    }

    [Fact]
    public void Notice_after_subscribe_is_delivered_directly()
    {
        var r = new CoordRig();
        var got = r.Collect();
        r.Store.Current = r.MovedIconJournal();
        r.Coord.Start();
        Assert.Equal(PrankNoticeKind.StartupRestored, Assert.Single(got).Kind);
    }

    [Fact]
    public void Throwing_handler_never_propagates_out_of_Start_or_Tick()
    {
        var r = new CoordRig();
        r.Coord.Subscribe(_ => throw new InvalidOperationException("boom"));
        r.Store.Current = r.MovedIconJournal();
        r.Coord.Start();
        r.Coord.Tick();
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Queue_caps_the_backlog_at_eight_dropping_oldest()
    {
        var q = new PrankNoticeQueue();
        for (var i = 0; i < 12; i++) q.Publish(new PrankNotice(PrankNoticeKind.StartupRestored, new RestoreCounts(i, i)));
        var got = new List<PrankNotice>();
        q.Subscribe(got.Add);
        Assert.Equal(8, got.Count);
        Assert.Equal(4, got[0].Counts.Restored);
    }

    [Fact]
    public void Disposed_subscription_stops_receiving_and_queues_again()
    {
        var q = new PrankNoticeQueue();
        var got = new List<PrankNotice>();
        var sub = q.Subscribe(got.Add);
        sub.Dispose();
        q.Publish(new PrankNotice(PrankNoticeKind.JournalRejected, new RestoreCounts(0, 0)));
        Assert.Empty(got);
        Assert.Equal(1, q.BacklogCount);
    }

    [Fact]
    public void Nothing_restored_publishes_no_notice()
    {
        var r = new CoordRig();
        var got = r.Collect();
        var j = r.MovedIconJournal();
        r.Store.Current = j with { Icons = new[] { j.Icons[0] with { ToX = 1, ToY = 1 } } }; // icon is elsewhere: user moved
        r.Coord.Start();
        Assert.Empty(got);
        Assert.Equal(0, r.Shell.WriteCount);
    }

    [Fact]
    public void Pending_shell_keeps_journal_reports_once_and_blocks_pranks()
    {
        var r = new CoordRig();
        r.AllowAll();
        var got = r.Collect();
        r.Store.Current = r.MovedIconJournal();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Coord.Start();
        Assert.True(r.Coord.RestorePending);
        Assert.NotNull(r.Store.Current);
        Assert.Equal(PrankNoticeKind.StartupRestorePending, Assert.Single(got).Kind);

        r.Advance(60 * 60);
        for (var i = 0; i < 20; i++) { r.Coord.Tick(); r.Advance(70); }
        Assert.Single(got);
        Assert.Null(r.Coord.Active);
    }

    [Fact]
    public void Retry_schedule_is_2_4_8_16_32_then_60_second_steps()
    {
        var r = new CoordRig();
        r.Store.Current = r.MovedIconJournal();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Coord.Start();

        var waits = new List<double>();
        var t0 = r.Clock.Elapsed;
        waits.Add(r.Coord.Tick().Until!.Value.TotalSeconds);
        for (var i = 0; i < 6; i++)
        {
            r.Advance(waits[^1]);
            var info = r.Coord.Tick(); // attempt fails, next wait begins
            waits.Add(info.Until!.Value.TotalSeconds);
        }

        Assert.Equal(new double[] { 2, 4, 8, 16, 32, 60, 60 }, waits.Take(7).ToArray());
        Assert.Equal(62, waits.Take(5).Sum());
    }

    [Fact]
    public void Retry_success_restores_publishes_restored_and_clears_pending()
    {
        var r = new CoordRig();
        var got = r.Collect();
        r.Store.Current = r.MovedIconJournal();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Coord.Start();
        r.Shell.ReadFailure = ShellFailure.None;
        r.Advance(2);
        r.Coord.Tick();
        Assert.False(r.Coord.RestorePending);
        Assert.Null(r.Store.Current);
        Assert.Equal(new[] { PrankNoticeKind.StartupRestorePending, PrankNoticeKind.StartupRestored }, got.Select(n => n.Kind).ToArray());
    }

    [Theory]
    [InlineData("taskbar")]
    [InlineData("resume")]
    [InlineData("unlock")]
    public void Pending_restore_retries_immediately_on_event(string ev)
    {
        var r = new CoordRig();
        r.Store.Current = r.MovedIconJournal();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Coord.Start();
        r.Shell.ReadFailure = ShellFailure.None;
        switch (ev)
        {
            case "taskbar": r.Coord.OnTaskbarCreated(); break;
            case "resume": r.Coord.OnResume(); break;
            default: r.Coord.OnUnlock(); break;
        }

        Assert.False(r.Coord.RestorePending);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void Rejected_journal_is_kept_and_reported_once()
    {
        var r = new CoordRig();
        var got = r.Collect();
        var store = new RejectingStore();
        var ports = new PrankCoordinatorPorts(r.Shell, r.Shell, r.Windows, r.Cursor, r.Probe, store, r.Clock, new Random(1));
        var inputs = new PrankCoordinatorInputs(_ => CoordRig.Allow, () => ActivityLevel.Normal, () => new[] { CoordRig.Work },
            () => Array.Empty<PxRect>(), () => CoordRig.Work, () => "L1", () => "t", () => null, () => null, () => 1);
        using var c = new PrankCoordinator(ports, inputs);
        c.Subscribe(got.Add);
        c.Start();
        c.OnResume();
        c.Tick();
        Assert.Equal(PrankNoticeKind.JournalRejected, Assert.Single(got).Kind);
        Assert.Equal(0, store.Deletes);
        Assert.Equal(0, store.Saves);
        Assert.Equal(0, r.Shell.WriteCount);
        Assert.Null(c.Active);
    }

    private sealed class RejectingStore : IPrankJournalStore
    {
        public int Deletes { get; private set; }
        public int Saves { get; private set; }
        public JournalLoad Load(PxRect virtualScreen) => new(JournalLoadStatus.Rejected, null, "bad");
        public bool TrySave(PrankJournal journal) { Saves++; return true; }
        public void Delete() => Deletes++;
    }

    [Fact]
    public void Mapping_restored_is_icons_plus_windows()
    {
        var c = PrankCoordinator.Map(new RestoreOutcome(2, 2, 0, 1, 1, true, false));
        Assert.Equal(new RestoreCounts(3, 3), c);
    }

    [Fact]
    public void Mapping_total_adds_only_user_moved_entries()
    {
        // 1 restored icon, 1 user-moved icon, 1 missing icon, 1 user-moved window, 1 missing window.
        var o = new RestoreOutcome(1, 3, 2, 0, 2, true, false, IconsUserMoved: 1, WindowsUserMoved: 1);
        Assert.Equal(new RestoreCounts(1, 3), PrankCoordinator.Map(o));
    }

    [Fact]
    public void Mapping_missing_or_pending_entries_never_inflate_total()
    {
        var o = new RestoreOutcome(0, 3, 1, 0, 0, false, true);
        var c = PrankCoordinator.Map(o);
        Assert.Equal(new RestoreCounts(0, 0), c);
        Assert.DoesNotContain("moved them", PrankCopy.RestoreMessage(c));
    }

    [Fact]
    public void Start_notice_for_user_moved_icon_uses_moved_them_wording()
    {
        var r = new CoordRig();
        var got = r.Collect();
        var j = r.MovedIconJournal("a");
        // second entry: icon 'b' was moved by the user elsewhere
        var b = new IconJournalEntry("b", 677, 403, 900, 900, EntryState.Moved);
        r.Shell.Icons[1] = r.Shell.Icons[1] with { X = 1500, Y = 950 };
        r.Store.Current = j with { Icons = new[] { j.Icons[0], b } };
        r.Coord.Start();
        var n = Assert.Single(got);
        Assert.Equal(new RestoreCounts(1, 2), n.Counts);
        Assert.Contains("moved them", PrankCopy.RestoreMessage(n.Counts));
    }

    [Fact]
    public void RestoreNow_without_journal_returns_zero_zero()
    {
        var r = new CoordRig();
        r.Coord.Start();
        Assert.Equal(new RestoreCounts(0, 0), r.Coord.RestoreNow());
    }

    [Fact]
    public void RestoreNow_replays_leftover_journal_without_toggles_or_gate()
    {
        var r = new CoordRig(); // everything denied
        r.Coord.Start();
        r.Store.Current = r.MovedIconJournal();
        var c = r.Coord.RestoreNow();
        Assert.Equal(new RestoreCounts(1, 1), c);
        Assert.Equal(MovePurpose.Restore, r.Shell.LastPurpose);
        Assert.Null(r.Store.Current);
    }

    [Fact]
    public void RestoreNow_partial_when_user_moved_one_icon()
    {
        var r = new CoordRig();
        r.Coord.Start();
        var j = r.MovedIconJournal("a");
        var b = new IconJournalEntry("b", 677, 403, 900, 900, EntryState.Moved);
        r.Shell.Icons[1] = r.Shell.Icons[1] with { X = 1500, Y = 950 };
        r.Store.Current = j with { Icons = new[] { j.Icons[0], b } };
        var c = r.Coord.RestoreNow();
        Assert.True(c.Restored < c.Total);
    }

    [Fact]
    public void Start_never_begins_a_prank_before_replay_and_Tick_before_Start_is_inert()
    {
        var r = new CoordRig();
        r.AllowAll();
        r.Advance(3600);
        var info = r.Coord.Tick();
        Assert.Null(info.Until);
        Assert.Null(r.Coord.Active);
        Assert.Equal(0, r.Shell.ReadCount);
    }
}
