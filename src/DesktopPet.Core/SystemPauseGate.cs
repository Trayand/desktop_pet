namespace DesktopPet.Core;

[Flags]
public enum PauseReason
{
    None = 0,
    Suspend = 1,
    Lock = 2,
    DisplayOff = 4,
}

/// <summary>
/// Suspend / lock / display-off pause mask (D-31, PR-28). Pure: the controller applies the returned signals.
/// Exit of a reason that is not set never reports a resume, so forged or duplicated events cannot unpause.
/// </summary>
public sealed class SystemPauseGate
{
    private TimeSpan? _displayOffSince;

    public PauseReason Mask { get; private set; }

    public bool IsPaused => Mask != PauseReason.None;

    /// <returns>True when this is the first reason set (transition from clear to paused).</returns>
    public bool Enter(PauseReason reason)
    {
        var wasClear = Mask == PauseReason.None;
        Mask |= reason;
        SyncStamp();
        return wasClear && Mask != PauseReason.None;
    }

    /// <summary>
    /// Enter with a timestamp: DisplayOff remembers when it was first set (re-entering while set keeps the original),
    /// so ExpireStale can bound a lost DisplayOn event. The stamp is recorded even when another reason already holds.
    /// </summary>
    public bool Enter(PauseReason reason, TimeSpan now)
    {
        var hadDisplayOff = Mask.HasFlag(PauseReason.DisplayOff);
        var result = Enter(reason);
        if (!hadDisplayOff && Mask.HasFlag(PauseReason.DisplayOff)) _displayOffSince = now;
        return result;
    }

    /// <returns>True when the mask became clear because of this call.</returns>
    public bool Exit(PauseReason reason)
    {
        if (Mask == PauseReason.None) return false;
        Mask &= ~reason;
        SyncStamp();
        return Mask == PauseReason.None;
    }

    /// <summary>Resume clears Suspend and DisplayOff (the display is on again after a resume); Lock stays.</summary>
    public bool ExitResume() => Exit(PauseReason.Suspend | PauseReason.DisplayOff);

    public void ClearAll()
    {
        Mask = PauseReason.None;
        SyncStamp();
    }

    /// <summary>
    /// Safety ceiling for a lost DisplayOn event: clears DisplayOff only when it was entered with a timestamp and
    /// now - enteredAt >= maxAge. Suspend and Lock are never cleared here.
    /// </summary>
    /// <returns>The reason actually cleared (None when nothing expired).</returns>
    public PauseReason ExpireStale(TimeSpan now, TimeSpan maxAge)
    {
        if (!Mask.HasFlag(PauseReason.DisplayOff) || _displayOffSince is not { } since) return PauseReason.None;
        if (now - since < maxAge) return PauseReason.None;
        Mask &= ~PauseReason.DisplayOff;
        SyncStamp();
        return PauseReason.DisplayOff;
    }

    /// <summary>Stable log text: "None", "Suspend", "Lock|DisplayOff".</summary>
    public static string Describe(PauseReason mask)
    {
        if (mask == PauseReason.None) return "None";
        var parts = new List<string>(3);
        if (mask.HasFlag(PauseReason.Suspend)) parts.Add(nameof(PauseReason.Suspend));
        if (mask.HasFlag(PauseReason.Lock)) parts.Add(nameof(PauseReason.Lock));
        if (mask.HasFlag(PauseReason.DisplayOff)) parts.Add(nameof(PauseReason.DisplayOff));
        return string.Join('|', parts);
    }

    private void SyncStamp()
    {
        if (!Mask.HasFlag(PauseReason.DisplayOff)) _displayOffSince = null;
    }
}
