namespace DesktopPet.Core;

public enum HoldState { None, Holding, Expired }

/// <summary>
/// Win+D burst detector (D-06): 3+ minimizes within 300 ms, or the desktop shell becoming foreground,
/// start a hold of at most 2 s. The hold ends early when windows return; on expiry Evaluate reports
/// Expired exactly once. Knows nothing about windows or the pet. Time is injected; no per-call allocation.
/// </summary>
public sealed class ShowDesktopDetector
{
    public const int BurstCount = 3;
    public static readonly TimeSpan BurstWindow = TimeSpan.FromMilliseconds(300);
    public static readonly TimeSpan MaxHold = TimeSpan.FromSeconds(2);

    private readonly TimeSpan[] _ring = new TimeSpan[BurstCount];
    private int _count;
    private int _next;
    private TimeSpan? _holdStart;

    public void OnMinimizeStart(TimeSpan now)
    {
        _ring[_next] = now;
        _next = (_next + 1) % BurstCount;
        if (_count < BurstCount) _count++;

        if (_holdStart is null && _count == BurstCount)
        {
            // Oldest entry is at _next once the ring is full.
            var oldest = _ring[_next];
            if (now - oldest <= BurstWindow) _holdStart = now;
        }
    }

    public void OnDesktopForeground(TimeSpan now) => _holdStart ??= now;

    public void OnWindowsReturned()
    {
        _holdStart = null;
        _count = 0;
        _next = 0;
    }

    public HoldState Evaluate(TimeSpan now)
    {
        if (_holdStart is not { } start) return HoldState.None;
        if (now - start >= MaxHold)
        {
            _holdStart = null;
            _count = 0;
            _next = 0;
            return HoldState.Expired;
        }
        return HoldState.Holding;
    }

    public TimeSpan? UntilHoldEnd(TimeSpan now)
    {
        if (_holdStart is not { } start) return null;
        var left = start + MaxHold - now;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    public void Reset()
    {
        _holdStart = null;
        _count = 0;
        _next = 0;
    }
}
