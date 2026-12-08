namespace DesktopPet.Core.Playful;

/// <summary>
/// Counts NEW window ids (D-21). Only numbers cross this boundary: no titles, no process names. The first
/// observation seeds the set; ids of every enumerated window (cloaked included) are remembered so
/// minimize/restore, desktop switches and uncloaking are not openings; observations shortly after a settle
/// (display or session change) count 0.
/// </summary>
public sealed class WindowIdTracker
{
    public static readonly TimeSpan SettleWindow = TimeSpan.FromSeconds(2);
    public const int MaxSeen = 2048;

    private readonly HashSet<long> _seen = new();
    private readonly HashSet<long> _countable = new();
    private bool _seeded;
    private TimeSpan? _settleUntil;

    public int Observe(IReadOnlyCollection<long> allIds, IReadOnlyCollection<long> countableIds, TimeSpan now)
    {
        if (!_seeded)
        {
            Remember(allIds, countableIds);
            _seeded = true;
            if (_seen.Count > MaxSeen) Reset();
            return 0;
        }

        var fresh = 0;
        var settling = _settleUntil is { } until && now < until;
        if (!settling)
        {
            foreach (var id in countableIds)
            {
                if (!_seen.Contains(id)) fresh++;
            }
        }

        Remember(allIds, countableIds);
        if (_seen.Count > MaxSeen)
        {
            Reset();
            return 0;
        }
        return fresh;
    }

    public void NoteSettle(TimeSpan now) => _settleUntil = now + SettleWindow;

    /// <summary>
    /// A destroyed window counts as closed only if its id was earlier seen as a countable window (never-seen,
    /// cloaked-only and helper windows are ignored). The id is always forgotten so a reused handle can count as
    /// a new opening. Numbers only (D-21).
    /// </summary>
    public bool NoteClosed(long id, TimeSpan now)
    {
        if (!_seeded) return false;
        var known = _countable.Remove(id);
        _seen.Remove(id);
        if (!known) return false;
        return !(_settleUntil is { } until && now < until);
    }

    private void Remember(IReadOnlyCollection<long> allIds, IReadOnlyCollection<long> countableIds)
    {
        foreach (var id in allIds) _seen.Add(id);
        foreach (var id in countableIds) { _seen.Add(id); _countable.Add(id); }
    }

    // An overflow forgets everything and reseeds on the next observation (counts 0 there too).
    private void Reset()
    {
        _seen.Clear();
        _countable.Clear();
        _seeded = false;
    }
}

/// <summary>
/// A burst is 3 or more NEW windows counted within 5 seconds (D-08). Fires once, then clears so the same
/// windows cannot fire twice. Closes are tracked in a separate list (ObserveClose) and never combine with opens;
/// closes became an input by the 2026-12-06 product-owner ruling, which amends D-08.
/// </summary>
public sealed class WindowBurstTracker
{
    public const int Needed = 3;
    public static readonly TimeSpan Within = TimeSpan.FromSeconds(5);

    private readonly List<(TimeSpan At, int Count)> _events = new();

    private readonly List<TimeSpan> _closes = new();

    public bool ObserveClose(TimeSpan now)
    {
        _closes.RemoveAll(t => now - t > Within);
        _closes.Add(now);
        if (_closes.Count < Needed) return false;

        _closes.Clear();
        return true;
    }

    public bool Observe(int newWindows, TimeSpan now)
    {
        _events.RemoveAll(e => now - e.At > Within);
        if (newWindows <= 0) return false;

        _events.Add((now, newWindows));
        var total = 0;
        foreach (var e in _events) total += e.Count;
        if (total < Needed) return false;

        _events.Clear();
        return true;
    }
}
