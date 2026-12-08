namespace DesktopPet.Core;

public enum FreezeAction { None, Freeze, Unfreeze }

/// <summary>
/// Explorer-restart gravity freeze decision (PR-27, research Pitfall 3). Frozen while Shell_TrayWnd is absent,
/// re-checked every 500 ms, released when it returns or after 10 s. After a capped release it does not refreeze
/// until the tray has been seen present once. Time is injected.
/// </summary>
public sealed class TrayFreezeGate
{
    public const double MaxFreezeSeconds = 10, RecheckSeconds = 0.5;

    private TimeSpan _frozenSince;
    private bool _capped;

    public bool IsFrozen { get; private set; }

    public TimeSpan? RecheckAt { get; private set; }

    public FreezeAction Update(TimeSpan now, bool trayPresent)
    {
        if (trayPresent)
        {
            _capped = false;
            if (!IsFrozen) return FreezeAction.None;
            IsFrozen = false;
            RecheckAt = null;
            return FreezeAction.Unfreeze;
        }

        if (IsFrozen)
        {
            if ((now - _frozenSince).TotalSeconds >= MaxFreezeSeconds)
            {
                IsFrozen = false;
                RecheckAt = null;
                _capped = true;
                return FreezeAction.Unfreeze;
            }
            RecheckAt = now + TimeSpan.FromSeconds(RecheckSeconds);
            return FreezeAction.None;
        }

        if (_capped) return FreezeAction.None;
        IsFrozen = true;
        _frozenSince = now;
        RecheckAt = now + TimeSpan.FromSeconds(RecheckSeconds);
        return FreezeAction.Freeze;
    }
}
