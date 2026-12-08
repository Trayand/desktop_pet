namespace DesktopPet.Core;

/// <summary>What to do about the pet's virtual desktop (D-01).</summary>
public enum DesktopFollowAction { Stay, Move, Skip }

/// <summary>
/// Pure virtual-desktop follow decision (D-01). Only the documented IVirtualDesktopManager results feed it.
/// A null isOnCurrent means COM was unavailable: Skip, never a retry loop (research Pitfall 12).
/// </summary>
public static class VirtualDesktopFollow
{
    public static DesktopFollowAction Decide(bool? isOnCurrent, bool hasForeground) => isOnCurrent switch
    {
        null => DesktopFollowAction.Skip,
        true => DesktopFollowAction.Stay,
        false => hasForeground ? DesktopFollowAction.Move : DesktopFollowAction.Skip,
    };
}
