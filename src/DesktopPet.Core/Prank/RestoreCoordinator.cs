using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Prank;

public sealed record RestoreOutcome(
    int IconsRestored,
    int IconsTotal,
    int IconsSkipped,
    int WindowsRestored,
    int WindowsTotal,
    bool Complete,
    bool Pending,
    int IconsUserMoved = 0,
    int WindowsUserMoved = 0);

/// <summary>
/// Idempotent, conservative replay of a prank journal (PRANK-03, D-17). Restore is a safety
/// action: it never consults prank toggles or the prank gate, and it only ever uses the
/// Restore move purpose. Icon coordinates and layout policy follow research section 6.5:
/// an item is moved back only when it is still exactly where the pet left it (the user
/// always wins, D-02); anything else is left alone. One attempt per entry per call.
/// The coordinator logs nothing; callers log the returned counts.
/// </summary>
public sealed class RestoreCoordinator
{
    private const int IconTolerancePx = 1;

    private readonly IDesktopShellReader _reader;
    private readonly IDesktopIconWriter _writer;
    private readonly IWindowMover _windows;
    private readonly IPrankJournalStore _store;

    public RestoreCoordinator(IDesktopShellReader reader, IDesktopIconWriter writer, IWindowMover windows, IPrankJournalStore store)
    {
        _reader = reader;
        _writer = writer;
        _windows = windows;
        _store = store;
    }

    public RestoreOutcome Restore(PrankJournal journal, string currentLayout)
    {
        var icons = journal.Icons.ToArray();
        var wins = journal.Windows.ToArray();

        _store.TrySave(journal with { Phase = JournalPhase.Restoring });

        var pending = false;
        if (icons.Any(e => !IsTerminal(e.State)))
        {
            var read = _reader.ReadSnapshot();
            if (read.Failure != ShellFailure.None || read.Snapshot is null)
            {
                pending = true;
            }
            else
            {
                var layoutMatches = string.Equals(journal.Layout, currentLayout, StringComparison.Ordinal);
                var present = read.Snapshot.Icons
                    .GroupBy(i => i.NameHash)
                    .ToDictionary(g => g.Key, g => g.ToArray());
                for (var k = 0; k < icons.Length; k++)
                {
                    if (IsTerminal(icons[k].State)) continue;
                    icons[k] = icons[k] with { State = RestoreIcon(icons[k], present, layoutMatches) };
                }
            }
        }

        for (var k = 0; k < wins.Length; k++)
        {
            if (IsTerminal(wins[k].State)) continue;
            wins[k] = wins[k] with { State = RestoreWindow(wins[k]) };
        }

        var complete = !pending && icons.All(e => IsTerminal(e.State)) && wins.All(e => IsTerminal(e.State));
        if (complete)
        {
            _store.Delete();
        }
        else
        {
            _store.TrySave(journal with { Phase = JournalPhase.Restoring, Icons = icons, Windows = wins });
        }

        return new RestoreOutcome(
            icons.Count(e => e.State == EntryState.Restored),
            icons.Length,
            icons.Count(e => IsSkipped(e.State)),
            wins.Count(e => e.State == EntryState.Restored),
            wins.Length,
            complete,
            pending,
            icons.Count(e => e.State == EntryState.SkippedUserMoved),
            wins.Count(e => e.State == EntryState.SkippedUserMoved));
    }

    private EntryState RestoreIcon(IconJournalEntry e, Dictionary<string, IconSnapshot[]> present, bool layoutMatches)
    {
        if (!present.TryGetValue(e.NameHash, out var hits) || hits.Length == 0) return EntryState.SkippedMissing;
        if (hits.Length > 1) return EntryState.SkippedAmbiguous;

        var cur = new PxPoint(hits[0].X, hits[0].Y);
        var atTo = Near(cur, e.ToX, e.ToY);
        var atFrom = Near(cur, e.FromX, e.FromY);

        if (!layoutMatches)
        {
            // Layout changed: only items still at the journaled 'to' spot are touched.
            if (!atTo) return EntryState.SkippedLayout;
        }
        else if (atFrom)
        {
            return EntryState.Restored;
        }
        else if (!atTo)
        {
            return EntryState.SkippedUserMoved;
        }

        var w = _writer.MoveIcon(e.NameHash, e.FromX, e.FromY, MovePurpose.Restore);
        if (w.Failure == ShellFailure.None && w.ReadBack is { } rb && Near(rb, e.FromX, e.FromY))
            return EntryState.Restored;
        return e.State;
    }

    private EntryState RestoreWindow(WindowJournalEntry e)
    {
        if (!_windows.TryGetRect(e.Hwnd, out var rect) || !_windows.TryGetPid(e.Hwnd, out var pid) || pid != e.Pid)
            return EntryState.SkippedMissing;
        if (rect == e.Original) return EntryState.Restored;
        if (rect != e.Nudged) return EntryState.SkippedUserMoved;

        var r = _windows.SetPosition(e.Hwnd, e.Original.Left, e.Original.Top, MovePurpose.Restore);
        if (r.Ok && r.ReadBack == e.Original) return EntryState.Restored;
        return e.State;
    }

    private static bool Near(PxPoint p, int x, int y) =>
        Math.Abs(p.X - x) <= IconTolerancePx && Math.Abs(p.Y - y) <= IconTolerancePx;

    private static bool IsSkipped(EntryState s) =>
        s is EntryState.SkippedUserMoved or EntryState.SkippedMissing or EntryState.SkippedAmbiguous or EntryState.SkippedLayout;

    private static bool IsTerminal(EntryState s) => s == EntryState.Restored || IsSkipped(s);
}
