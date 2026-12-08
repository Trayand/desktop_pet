namespace DesktopPet.Core.Multi;

/// <summary>
/// Global conceal flags (D-13, D-25): the panic latch and the user-hide flag, plus a once-only panic trigger count so
/// the coordinator fires the prank panic exactly once however many pets exist. Fullscreen is per pet (decided by
/// FullscreenPolicy against the anchor monitor) and is deliberately rejected here.
/// </summary>
public sealed class ConcealLatch
{
    public bool IsPanicLatched { get; private set; }
    public bool IsUserHidden { get; private set; }
    public int PanicTriggerCount { get; private set; }

    /// <summary>True while a pet added now must start hidden.</summary>
    public bool ShouldStartHidden => IsPanicLatched || IsUserHidden;

    /// <summary>Latches Panic or UserHide. Returns true when this call newly set the flag (panic: the one trigger).</summary>
    public bool ConcealAll(HideReason reason)
    {
        switch (reason)
        {
            case HideReason.Panic:
                if (IsPanicLatched) return false;
                IsPanicLatched = true;
                PanicTriggerCount++;
                return true;
            case HideReason.UserHide:
                if (IsUserHidden) return false;
                IsUserHidden = true;
                return true;
            default:
                throw new ArgumentException("Only HideReason.Panic or HideReason.UserHide is global.", nameof(reason));
        }
    }

    /// <summary>Explicit clear (Show pet) of both flags and the trigger count.</summary>
    public void Clear()
    {
        IsPanicLatched = false;
        IsUserHidden = false;
        PanicTriggerCount = 0;
    }
}
