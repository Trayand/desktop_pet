namespace DesktopPet.Core;

/// <summary>Pure idle-time arithmetic over a GetLastInputInfo tick (D-07). No Win32, no clock.</summary>
public static class InputIdle
{
    public const uint ActiveWindowMs = 5000;
    public const int PollIntervalMs = 200;
    public const int CheckIntervalMs = 15000;

    /// <summary>Wrap-safe idle ms; a last-input tick in the future counts as active (0).</summary>
    public static uint IdleMs(uint nowTick, uint lastInputTick)
    {
        uint diff = unchecked(nowTick - lastInputTick);
        return diff > 0x7FFFFFFF ? 0u : diff;
    }

    public static TimeSpan NextCheck(uint idleMs) =>
        idleMs < ActiveWindowMs
            ? TimeSpan.FromMilliseconds(PollIntervalMs)
            : TimeSpan.FromMilliseconds(CheckIntervalMs);
}
