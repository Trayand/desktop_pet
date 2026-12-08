namespace DesktopPet.Core;

public enum SupportVerdict { Supported, Pending, Lost }

/// <summary>
/// Loss-of-support debounce (D-10): the surface must be absent on two consecutive observations
/// or for AbsentWindow before the verdict is Lost. Pure counters, time is injected.
/// </summary>
public sealed class SupportDebounce
{
    public static readonly TimeSpan AbsentWindow = TimeSpan.FromMilliseconds(150);

    private TimeSpan? _firstAbsence;
    private int _absentCount;
    private bool _lost;

    public bool IsPending => _firstAbsence is not null && !_lost;

    public SupportVerdict Observe(bool present, TimeSpan now)
    {
        if (present)
        {
            Reset();
            return SupportVerdict.Supported;
        }

        _firstAbsence ??= now;
        _absentCount++;
        if (_lost || _absentCount >= 2 || now - _firstAbsence.Value >= AbsentWindow)
        {
            _lost = true;
            return SupportVerdict.Lost;
        }
        return SupportVerdict.Pending;
    }

    public void Reset()
    {
        _firstAbsence = null;
        _absentCount = 0;
        _lost = false;
    }
}
