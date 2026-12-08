namespace DesktopPet.Core.Playful;

/// <summary>A raw battery reading as plain bytes (SYSTEM_POWER_STATUS fields). Never text.</summary>
public readonly record struct BatteryReading(byte AcLineStatus, byte BatteryFlag, byte Percent);

/// <summary>
/// Low-battery trigger with hysteresis (D-07): fires once per discharge when AC is offline and the charge is
/// 20 percent or below; re-arms at 35 percent or above, or on AC. Unknown or no-battery readings are ignored
/// without touching the armed state. The 2 hour cooldown lives in ReactionLimiter. Pure: no clock.
/// </summary>
public sealed class BatteryPolicy
{
    public const int TriggerPercent = 20;
    public const int RearmPercent = 35;

    private const byte AcOffline = 0;
    private const byte AcOnline = 1;
    private const byte FlagNoBattery = 128;
    private const byte FlagUnknown = 255;
    private const byte PercentMax = 100;

    private bool _armed = true;

    public bool Poll(BatteryReading reading)
    {
        if (reading.BatteryFlag == FlagUnknown || (reading.BatteryFlag & FlagNoBattery) != 0) return false;
        if (reading.Percent > PercentMax) return false;
        if (reading.AcLineStatus != AcOffline && reading.AcLineStatus != AcOnline) return false;

        if (reading.AcLineStatus == AcOnline)
        {
            _armed = true;
            return false;
        }

        if (reading.Percent >= RearmPercent)
        {
            _armed = true;
            return false;
        }

        if (reading.Percent <= TriggerPercent && _armed)
        {
            _armed = false;
            return true;
        }
        return false;
    }
}
