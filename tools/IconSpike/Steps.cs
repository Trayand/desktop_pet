using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows;
using DesktopPet.Platform.Windows.Prank;
using DesktopPet.Platform.Windows.Shell;

namespace IconSpike;

/// <summary>
/// D-16 write-capable spike steps (W1, W2, W4, W5, C1, C2, T10) plus the manual-note step.
/// Every write step FIRST calls SpikeWriteGuard.Check and returns before constructing any write-capable adapter
/// when it is not allowed. Only after Allowed is a verified seam built with "() => true": this tool is the one
/// place outside the app where that is permitted (the PrankVerification constants are never touched here; only a
/// human edit flips them). Inside every step: restore any leftover spike journal, save the journal (write-ahead),
/// act, read back, and restore in a finally block. Nothing is written outside the spike folder.
/// Privacy (D-17): indices and 8-character hash prefixes only; no names, titles or paths.
/// </summary>
internal static class Steps
{
    private const string ConsentVar = "DESKTOPPET_SPIKE_CONSENT";
    private const int OffsetPx = 48;

    // ---- dispatcher ---------------------------------------------------------------------------------------------

    internal static int RunWriteStep(string step, bool crash, long hwnd, Action<string> say, Func<string, string> shortHash) => step switch
    {
        "W1" => W1(say, shortHash),
        "W2" => W2(say, shortHash),
        "W4" => W4(say, shortHash),
        "W5" => W5(crash, say, shortHash),
        "C1" => C1(say),
        "C2" => C2(say),
        "T10" => T10(hwnd, say),
        _ => 2,
    };

    // ---- W1: one icon, +48 px, read back, wait, read back, restore ------------------------------------------------

    private static int W1(Action<string> say, Func<string, string> sh)
    {
        var guard = SpikeWriteGuard.Check(Environment.UserName, Environment.GetEnvironmentVariable(ConsentVar), CountItemsReadOnly());
        if (!guard.Allowed) return Refuse("W1", guard, say);

        using var shell = new DesktopShell(() => true);
        var h = Harness.Create(shell, new WindowMover(Environment.ProcessId), say, sh);
        if (!h.RestoreLeftover()) return 4;
        var picks = h.Pick(1);
        if (picks is null) return 5;
        var p = picks[0];
        say("W1 INFO: moving 1 test icon by 48 px, then restoring.");
        try
        {
            h.SaveJournal(picks);
            var w = h.Writer.MoveIcon(p.Hash, p.ToX, p.ToY, MovePurpose.Apply);
            say($"W1 INFO: write failure={w.Failure} readBack={Fmt(w.ReadBack)} expected=({p.ToX},{p.ToY})");
            var ok1 = w.Ok && Near(w.ReadBack!.Value, p.ToX, p.ToY);
            Thread.Sleep(5000);
            var again = h.Reader.ReadPosition(p.Hash);
            var ok2 = again.Ok && Near(again.Position!.Value, p.ToX, p.ToY);
            say($"W1 INFO: after 5 s position={Fmt(again.Position)} (still there={ok2})");
            say(ok1 && ok2 ? "W1 PASS (write read back and still in place after 5 s). The human still judges the restore below." : "W1 FAIL: write not read back or did not hold for 5 s.");
        }
        finally
        {
            var restored = h.RestoreAll();
            var back = h.Reader.ReadPosition(p.Hash);
            say($"W1 {(restored && back.Ok && Near(back.Position!.Value, p.FromX, p.FromY) ? "PASS" : "FAIL")}: restore complete={restored} position={Fmt(back.Position)} original=({p.FromX},{p.FromY})");
        }

        return 0;
    }

    // ---- W2: 30 writes at 10 Hz across two icons -------------------------------------------------------------------

    private static int W2(Action<string> say, Func<string, string> sh)
    {
        var guard = SpikeWriteGuard.Check(Environment.UserName, Environment.GetEnvironmentVariable(ConsentVar), CountItemsReadOnly());
        if (!guard.Allowed) return Refuse("W2", guard, say);

        using var shell = new DesktopShell(() => true);
        var h = Harness.Create(shell, new WindowMover(Environment.ProcessId), say, sh);
        if (!h.RestoreLeftover()) return 4;
        var picks = h.Pick(2);
        if (picks is null || picks.Count < 2) { say("W2 FAIL: need two movable test icons."); return 5; }
        say("W2 INFO: 30 writes at 10 Hz across 2 test icons (about 3 s). Watch the desktop for flicker.");
        var times = new List<double>();
        var failed = 0;
        try
        {
            h.SaveJournal(picks);
            var atTo = new bool[2];
            var next = Stopwatch.StartNew();
            for (var i = 0; i < 30; i++)
            {
                var k = i % 2;
                var target = atTo[k] ? (picks[k].FromX, picks[k].FromY) : (picks[k].ToX, picks[k].ToY);
                var sw = Stopwatch.StartNew();
                var w = h.Writer.MoveIcon(picks[k].Hash, target.Item1, target.Item2, MovePurpose.Apply);
                sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
                if (w.Ok) atTo[k] = !atTo[k]; else failed++;
                var due = (i + 1) * 100;
                var wait = due - (int)next.ElapsedMilliseconds;
                if (wait > 0) Thread.Sleep(wait);
            }

            times.Sort();
            var p95 = times[(int)Math.Ceiling(times.Count * 0.95) - 1];
            say($"W2 INFO: write latency p95={p95:F2} ms, failures={failed}/30");
            Console.WriteLine("Flicker score 1 (none) to 5 (severe), then Enter:");
            var score = Console.ReadLine();
            say($"W2 INFO: owner flicker score={score}");
            say(failed == 0 && p95 <= 20 && int.TryParse(score, out var sc) && sc <= 2
                ? "W2 PASS: no failures, p95 within 20 ms, flicker score 2 or less."
                : "W2 FAIL: failures, slow writes or visible flicker.");
        }
        finally
        {
            var restored = h.RestoreAll();
            say($"W2 INFO: restore complete={restored}");
        }

        return 0;
    }

    // ---- W4: auto-arrange on must block writes ----------------------------------------------------------------------

    private static int W4(Action<string> say, Func<string, string> sh)
    {
        var guard = SpikeWriteGuard.Check(Environment.UserName, Environment.GetEnvironmentVariable(ConsentVar), CountItemsReadOnly());
        if (!guard.Allowed) return Refuse("W4", guard, say);

        using var shell = new DesktopShell(() => true);
        var h = Harness.Create(shell, new WindowMover(Environment.ProcessId), say, sh);
        if (!h.RestoreLeftover()) return 4;
        Console.WriteLine("Turn ON View, 'Auto arrange icons' on the desktop of this test account, then press Enter.");
        Console.ReadLine();
        h.Reader.Invalidate();
        var before = h.Reader.ReadSnapshot();
        if (!before.Ok || before.Snapshot is null) { say($"W4 FAIL: snapshot unavailable, kind {before.Failure}."); return 5; }
        var counting = new CountingWriter(h.Writer);
        var state = ShellPreconditions.Evaluate(ShellHealthState.Healthy, before.Snapshot);
        // Same rule the prank runner follows: write only when the precondition says Ready.
        if (state == IconShellState.Ready && before.Snapshot.Icons.Count > 0)
            counting.MoveIcon(before.Snapshot.Icons[0].NameHash, before.Snapshot.Icons[0].X, before.Snapshot.Icons[0].Y, MovePurpose.Apply);
        h.Reader.Invalidate();
        var after = h.Reader.ReadSnapshot();
        var unchanged = after.Ok && after.Snapshot is not null && after.Snapshot.AutoArrange == before.Snapshot.AutoArrange;
        say($"W4 INFO: AutoArrange={before.Snapshot.AutoArrange} precondition={state} writesAttempted={counting.Count} settingUnchanged={unchanged}");
        say(state == IconShellState.AutoArrangeOn && counting.Count == 0 && unchanged
            ? "W4 PASS: Auto-arrange on is detected, no write attempted, setting unchanged."
            : "W4 FAIL: Auto-arrange not detected as on, a write was attempted, or the setting changed.");
        return 0;
    }

    // ---- W5: crash replay -----------------------------------------------------------------------------------------

    private static int W5(bool crash, Action<string> say, Func<string, string> sh)
    {
        var guard = SpikeWriteGuard.Check(Environment.UserName, Environment.GetEnvironmentVariable(ConsentVar), CountItemsReadOnly());
        if (!guard.Allowed) return Refuse("W5", guard, say);

        using var shell = new DesktopShell(() => true);
        var h = Harness.Create(shell, new WindowMover(Environment.ProcessId), say, sh);
        var hadLeftover = h.Store.Load(h.Vs).Status != JournalLoadStatus.Missing;
        if (!h.RestoreLeftover()) return 4;
        if (hadLeftover) say("W5 INFO: a leftover journal from an earlier run was found and restored first. Check the icon is back, then this is the replay PASS.");
        var picks = h.Pick(1);
        if (picks is null) return 5;
        var p = picks[0];
        try
        {
            h.SaveJournal(picks);
            var w = h.Writer.MoveIcon(p.Hash, p.ToX, p.ToY, MovePurpose.Apply);
            say($"W5 INFO: moved, readBack={Fmt(w.ReadBack)}");
            if (crash)
            {
                say("W5 INFO: --crash given. Exiting WITHOUT restoring. Run W5 again to see the leftover restored first.");
                Environment.Exit(0); // deliberately skips the finally block
            }
        }
        finally
        {
            var restored = h.RestoreAll();
            say($"W5 INFO: restore complete={restored}");
        }

        return 0;
    }

    // ---- C1: SetCursorPos vs last input tick --------------------------------------------------------------------------

    private static int C1(Action<string> say)
    {
        var guard = SpikeWriteGuard.Check(Environment.UserName, Environment.GetEnvironmentVariable(ConsentVar), CountItemsReadOnly());
        if (!guard.Allowed) return Refuse("C1", guard, say);

        var cursor = new CursorHost(() => true);
        say("C1 INFO: the cursor will move 10 times within about 1 s (a few pixels), then return. Do not touch the mouse.");
        if (!cursor.TryGetPos(out var origin)) { say("C1 FAIL: cannot read cursor position."); return 5; }
        JournalCursor(origin, say);
        cursor.TryGetLastInputTick(out var before);
        var okCount = 0;
        try
        {
            for (var i = 0; i < 10; i++)
            {
                if (cursor.TrySetPos(origin.X + (i % 2 == 0 ? 6 : -6), origin.Y)) okCount++;
                Thread.Sleep(100);
            }
        }
        finally
        {
            cursor.TrySetPos(origin.X, origin.Y);
        }

        cursor.TryGetLastInputTick(out var after);
        say($"C1 INFO: setPos succeeded {okCount}/10, lastInputTick changed={before != after}");
        say(okCount == 10 && before == after
            ? "C1 PASS: SetCursorPos does not count as user input."
            : "C1 FAIL: some moves failed, or the last input tick changed (idle detection would be fooled).");
        return 0;
    }

    // ---- C2: SetCursorPos with another app in the foreground -------------------------------------------------------------

    private static int C2(Action<string> say)
    {
        var guard = SpikeWriteGuard.Check(Environment.UserName, Environment.GetEnvironmentVariable(ConsentVar), CountItemsReadOnly());
        if (!guard.Allowed) return Refuse("C2", guard, say);

        var cursor = new CursorHost(() => true);
        Console.WriteLine("Press Enter here, then within 5 s click another ordinary app (for example Notepad) so it is in the foreground.");
        Console.ReadLine();
        Thread.Sleep(5000);
        say("C2 INFO: the cursor will move 10 times within about 1 s (a few pixels), then return.");
        if (!cursor.TryGetPos(out var origin)) { say("C2 FAIL: cannot read cursor position."); return 5; }
        JournalCursor(origin, say);
        var okCount = 0;
        try
        {
            for (var i = 0; i < 10; i++)
            {
                if (cursor.TrySetPos(origin.X + (i % 2 == 0 ? 6 : -6), origin.Y)) okCount++;
                Thread.Sleep(100);
            }
        }
        finally
        {
            cursor.TrySetPos(origin.X, origin.Y);
        }

        say($"C2 INFO: setPos succeeded {okCount}/10 with another app in the foreground");
        say(okCount == 10 ? "C2 PASS: SetCursorPos works while another app is foreground." : "C2 FAIL: some moves were refused.");
        return 0;
    }

    // ---- T10: elevated window must be refused --------------------------------------------------------------------------

    private static int T10(long hwnd, Action<string> say)
    {
        var guard = SpikeWriteGuard.Check(Environment.UserName, Environment.GetEnvironmentVariable(ConsentVar), CountItemsReadOnly());
        if (!guard.Allowed) return Refuse("T10", guard, say);

        if (hwnd == 0) { say("T10 FAIL: pass the handle of an elevated TEST window with --hwnd <number>."); return 5; }
        var mover = new WindowMover(Environment.ProcessId, () => true);
        if (!mover.TryGetRect(hwnd, out var rect) || !mover.TryGetPid(hwnd, out var pid) || pid == Environment.ProcessId)
        {
            say("T10 FAIL: window handle missing, or it is this tool's own window.");
            return 5;
        }

        var root = Program.SpikeRoot;
        var store = new PrankJournalStore(root);
        var vs = VirtualScreen(MonitorProvider.GetMonitors());
        var layout = LayoutSignature.Compute(MonitorProvider.GetMonitors(), vs);
        var journal = new PrankJournal(PrankJournal.CurrentSchema, JournalPhase.Applying, DateTime.UtcNow.ToString("o"), layout,
            Array.Empty<IconJournalEntry>(), new[] { new WindowJournalEntry(hwnd, pid, rect, rect, EntryState.Planned) });
        store.TrySave(journal);
        try
        {
            // Same position: harmless even if (unexpectedly) allowed.
            var r = mover.SetPosition(hwnd, rect.Left, rect.Top, MovePurpose.Apply);
            say($"T10 INFO: SetPosition failure={r.Failure}");
            say(r.Failure == WindowMoveFailure.Denied
                ? "T10 PASS: the elevated window was refused (Denied)."
                : "T10 FAIL: expected Denied for an elevated window. If the window is NOT elevated, rerun with an elevated one.");
        }
        finally
        {
            store.Delete();
        }

        return 0;
    }

    // ---- NOTES: manual-only items -----------------------------------------------------------------------------------

    internal static void Notes(Action<string> say)
    {
        say("NOTES: manual-only items. No code runs for these; the human observes and records.");
        say("W3 (multi-monitor): with two monitors in the test account, repeat S0 and W1 and confirm positions on the second monitor are consistent with the coordinate hypothesis chosen in S0.");
        say("P1 (pet over icons): watch that the pet window sits above desktop icons and never steals clicks from them.");
        say("P2 (DPI change): change display scaling in the test account, rerun S0, and confirm spacing/positions scale as expected.");
        say("P3 (icon size change): change desktop icon size (small, medium, large), rerun S0, confirm IconSizePx follows.");
        say("C3 (grab release): with a cursor prank running (only after C1 and C2 pass), press any key and confirm control returns at once.");
        say("T9 (window nudge on normal windows): nudge a normal test window by the app's prank and confirm it moves, then is restored.");
        say("RESULTS TEMPLATE (copy into docs/ICON-SPIKE.md):");
        say("| Step | PASS/FAIL | Date | Notes |");
        say("|------|-----------|------|-------|");
        foreach (var s in new[] { "S0", "S1", "S2", "S3", "S4", "W1", "W2", "W3", "W4", "W5", "P1", "P2", "P3", "C1", "C2", "C3", "T9", "T10" })
            say($"| {s} |  |  |  |");
    }

    // ---- shared helpers ----------------------------------------------------------------------------------------------

    private static int Refuse(string step, SpikeGuardResult g, Action<string> say)
    {
        say($"{step} REFUSED: write steps are blocked ({g.Reason}). They need a Windows user name ending in {SpikeWriteGuard.RequiredSuffix}, " +
            $"{ConsentVar} set to the consent sentence in docs/ICON-SPIKE.md, and at most {SpikeWriteGuard.MaxItems} desktop items. Nothing was changed.");
        return 3;
    }

    /// <summary>Read-only item count; unknown counts as too many (fail closed).</summary>
    private static int CountItemsReadOnly()
    {
        using var shell = new DesktopShell();
        IDesktopShellReader reader = shell;
        var r = reader.ReadSnapshot();
        return r.Ok && r.Snapshot is not null ? r.Snapshot.Icons.Count : int.MaxValue;
    }

    private static string Fmt(PxPoint? p) => p is { } v ? $"({v.X},{v.Y})" : "none";

    private static bool Near(PxPoint p, int x, int y) => Math.Abs(p.X - x) <= 1 && Math.Abs(p.Y - y) <= 1;

    private static PxRect VirtualScreen(IReadOnlyList<MonitorInfo> m) => m.Count == 0
        ? new PxRect(0, 0, 0, 0)
        : new PxRect(m.Min(x => x.Bounds.Left), m.Min(x => x.Bounds.Top), m.Max(x => x.Bounds.Right), m.Max(x => x.Bounds.Bottom));

    private static void JournalCursor(PxPoint origin, Action<string> say)
    {
        // The cursor returns on its own at the next move; the note is for the human if the tool is killed.
        Directory.CreateDirectory(Program.SpikeRoot);
        File.WriteAllText(Path.Combine(Program.SpikeRoot, "cursor-origin.txt"), $"{origin.X},{origin.Y}");
        say("C INFO: cursor origin noted in the spike folder before moving.");
    }

    private sealed record PickedIcon(string Hash, int FromX, int FromY, int ToX, int ToY);

    private sealed class CountingWriter : IDesktopIconWriter
    {
        private readonly IDesktopIconWriter _inner;
        public int Count { get; private set; }
        public CountingWriter(IDesktopIconWriter inner) => _inner = inner;

        public ShellWriteResult MoveIcon(string nameHash, int x, int y, MovePurpose purpose)
        {
            Count++;
            return _inner.MoveIcon(nameHash, x, y, purpose);
        }
    }

    private sealed class Harness
    {
        public IDesktopShellReader Reader { get; }
        public IDesktopIconWriter Writer { get; }
        public PrankJournalStore Store { get; }
        public RestoreCoordinator Coord { get; }
        public string Layout { get; }
        public PxRect Vs { get; }
        private readonly Action<string> _say;
        private readonly Func<string, string> _short;
        private readonly IReadOnlyList<MonitorInfo> _monitors;

        private Harness(DesktopShell shell, IWindowMover windows, Action<string> say, Func<string, string> sh)
        {
            Reader = shell;
            Writer = shell;
            _say = say;
            _short = sh;
            _monitors = MonitorProvider.GetMonitors();
            Vs = VirtualScreen(_monitors);
            Layout = LayoutSignature.Compute(_monitors, Vs);
            Store = new PrankJournalStore(Program.SpikeRoot);
            Coord = new RestoreCoordinator(Reader, Writer, windows, Store);
        }

        public static Harness Create(DesktopShell shell, IWindowMover windows, Action<string> say, Func<string, string> sh)
            => new(shell, windows, say, sh);

        public bool RestoreLeftover()
        {
            var l = Store.Load(Vs);
            if (l.Status == JournalLoadStatus.Missing) return true;
            _say("INFO: restoring a leftover spike journal before doing anything else.");
            return RestoreAll();
        }

        public bool RestoreAll()
        {
            for (var pass = 0; pass < 2; pass++)
            {
                var l = Store.Load(Vs);
                if (l.Status == JournalLoadStatus.Missing) return true;
                if (l.Status == JournalLoadStatus.Rejected || l.Journal is null)
                {
                    _say("FAIL: spike journal rejected; left on disk for the human to inspect.");
                    return false;
                }

                Reader.Invalidate();
                var o = Coord.Restore(l.Journal, Layout);
                _say($"INFO: restore pass {pass + 1}: icons {o.IconsRestored}/{o.IconsTotal} skipped={o.IconsSkipped} complete={o.Complete}");
                if (o.Complete) return true;
            }

            return false;
        }

        public void SaveJournal(IReadOnlyList<PickedIcon> picks)
        {
            var entries = picks.Select(p => new IconJournalEntry(p.Hash, p.FromX, p.FromY, p.ToX, p.ToY, EntryState.Planned)).ToArray();
            var j = new PrankJournal(PrankJournal.CurrentSchema, JournalPhase.Applying, DateTime.UtcNow.ToString("o"), Layout,
                entries, Array.Empty<WindowJournalEntry>());
            if (!Store.TrySave(j)) throw new InvalidOperationException("journal save failed; refusing to write");
            for (var i = 0; i < picks.Count; i++) _say($"INFO: journaled icon #{i} hash={_short(picks[i].Hash)}");
        }

        /// <summary>Picks up to n unique-hash file-system icons that can move 48 px right (or left) to a free, on-screen spot.</summary>
        public IReadOnlyList<PickedIcon>? Pick(int n)
        {
            Reader.Invalidate();
            var r = Reader.ReadSnapshot();
            if (!r.Ok || r.Snapshot is null) { _say($"FAIL: snapshot unavailable, kind {r.Failure}."); return null; }
            var s = r.Snapshot;
            if (s.AutoArrange || s.IconsHidden) { _say("FAIL: Auto-arrange is on or icons are hidden; fix the test account first."); return null; }
            var work = _monitors.Select(m => m.WorkArea).ToArray();
            var dupes = s.Icons.GroupBy(i => i.NameHash).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            var picks = new List<PickedIcon>();
            foreach (var ic in s.Icons)
            {
                if (picks.Count >= n) break;
                if (!ic.IsFileSystem || dupes.Contains(ic.NameHash)) continue;
                foreach (var dx in new[] { OffsetPx, -OffsetPx })
                {
                    var dest = new PxPoint(ic.X + dx, ic.Y);
                    if (ShellPreconditions.CanPlace(s, ic.NameHash, dest, work, Array.Empty<PxRect>(), s.IconSizePx) != WriteCheck.Ok) continue;
                    picks.Add(new PickedIcon(ic.NameHash, ic.X, ic.Y, dest.X, dest.Y));
                    break;
                }
            }

            if (picks.Count == 0) { _say("FAIL: no movable test icon found (need a free spot 48 px to the side)."); return null; }
            return picks;
        }
    }
}
