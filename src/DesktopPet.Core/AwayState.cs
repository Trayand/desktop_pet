namespace DesktopPet.Core;

public enum AwayTransition { None, Entered, Exited }

/// <summary>Away enter/exit with hysteresis (D-05): enter at 3 min idle, exit only below 2 s.</summary>
public sealed class AwayState
{
    public const uint EnterAfterMs = 180000;
    public const uint ExitBelowMs = 2000;

    public bool IsAway { get; private set; }

    public AwayTransition Update(uint idleMs) => Update(idleMs, EnterAfterMs);

    /// <summary>D-05: same hysteresis with a caller-supplied enter threshold (nap threshold scales with activity).</summary>
    public AwayTransition Update(uint idleMs, uint enterAfterMs)
    {
        if (!IsAway)
        {
            if (idleMs >= enterAfterMs) { IsAway = true; return AwayTransition.Entered; }
            return AwayTransition.None;
        }
        if (idleMs < ExitBelowMs) { IsAway = false; return AwayTransition.Exited; }
        return AwayTransition.None;
    }

    public void Reset() => IsAway = false;
}
