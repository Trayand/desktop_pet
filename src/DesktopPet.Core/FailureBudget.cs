namespace DesktopPet.Core;

/// <summary>
/// Pure sliding-window failure cap plus rate-bounded logging helpers. The caller passes the clock; not thread-safe
/// (UI thread only).
/// </summary>
public sealed class FailureBudget
{
    private const int FullLogsPerWindow = 20;

    private readonly int _maxFailures;
    private readonly TimeSpan _window;
    private readonly Queue<TimeSpan> _stamps = new();
    private TimeSpan _logWindowStart;
    private int _loggedInWindow;
    private bool _logWindowOpen;
    private int _suppressed;

    public FailureBudget(int maxFailures, TimeSpan window)
    {
        _maxFailures = maxFailures;
        _window = window;
    }

    /// <returns>True when the failures within the trailing window reach the maximum (budget exhausted).</returns>
    public bool RecordFailure(TimeSpan now)
    {
        _stamps.Enqueue(now);
        while (_stamps.Count > 0 && now - _stamps.Peek() >= _window) _stamps.Dequeue();
        return _stamps.Count >= _maxFailures;
    }

    /// <summary>True for the first 20 calls per window; later calls are counted as suppressed.</summary>
    public bool ShouldLogInFull(TimeSpan now)
    {
        if (!_logWindowOpen || now - _logWindowStart >= _window)
        {
            _logWindowOpen = true;
            _logWindowStart = now;
            _loggedInWindow = 0;
        }
        if (_loggedInWindow < FullLogsPerWindow)
        {
            _loggedInWindow++;
            return true;
        }
        _suppressed++;
        return false;
    }

    /// <summary>Returns the suppressed count accumulated so far and resets it.</summary>
    public int TakeSuppressed()
    {
        var n = _suppressed;
        _suppressed = 0;
        return n;
    }

    public void Reset()
    {
        _stamps.Clear();
        _logWindowOpen = false;
        _loggedInWindow = 0;
        _suppressed = 0;
    }
}
