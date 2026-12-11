namespace DesktopPet.Core.Work;

/// <summary>
/// When a resting pet may go and peek at the window in front. The window must have stayed in front for <see cref="Dwell"/>
/// (so Alt-Tabbing through windows never makes a pet chase), the same window is visited at most once per
/// <see cref="PerWindowCooldown"/> (switching back and forth does not reset that), and any two peeks are at least
/// <see cref="GlobalGap"/> apart. Windows are opaque ids, kept in memory only. Pure.
/// </summary>
public sealed class PeekScheduler
{
    public static readonly TimeSpan Dwell = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan PerWindowCooldown = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan GlobalGap = TimeSpan.FromMinutes(2);

    private long _window;
    private TimeSpan _since;
    private TimeSpan? _lastPeek;
    private readonly Dictionary<long, TimeSpan> _visited = new();

    /// <summary>0 means no ordinary window is in front (the desktop, the taskbar or nothing).</summary>
    public void NoteForeground(TimeSpan now, long windowId)
    {
        if (windowId == _window) return;
        _window = windowId;
        _since = now;
    }

    /// <summary>The window to peek at now, or null.</summary>
    public long? Due(TimeSpan now)
    {
        if (_window == 0 || now - _since < Dwell) return null;
        if (_lastPeek is { } last && now - last < GlobalGap) return null;
        if (_visited.TryGetValue(_window, out var at) && now - at < PerWindowCooldown) return null;
        return _window;
    }

    /// <summary>Records a peek (or an attempt that found no reachable spot, so it is not retried every second).</summary>
    public void MarkDone(TimeSpan now, long windowId)
    {
        _lastPeek = now;
        _visited[windowId] = now;
        if (_visited.Count > 32)
            foreach (var old in _visited.Where(kv => now - kv.Value >= PerWindowCooldown).Select(kv => kv.Key).ToList())
                _visited.Remove(old);
    }

    /// <summary>Forgets every cooldown and restarts the dwell at <paramref name="now"/>; the foreground window is kept.</summary>
    public void Reset(TimeSpan now)
    {
        _since = now;
        _lastPeek = null;
        _visited.Clear();
    }
}
