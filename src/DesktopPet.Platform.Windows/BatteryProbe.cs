using Windows.Win32;
using Windows.Win32.System.Power;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Stateless battery read (D-22). One GetSystemPowerStatus call returns three raw bytes; no caching,
/// no timer, no logging. Interpretation and the lazy cache live in Core.
/// </summary>
public static class BatteryProbe
{
    /// <summary>Test seam; null (inert) in production.</summary>
    internal static Func<(bool Ok, byte Ac, byte Flag, byte Percent)>? ReaderOverride { get; set; }

    /// <summary>False (outputs zeroed) when the call fails; never throws.</summary>
    public static bool TryRead(out byte acLineStatus, out byte batteryFlag, out byte percent)
    {
        acLineStatus = 0;
        batteryFlag = 0;
        percent = 0;
        try
        {
            var ov = ReaderOverride;
            if (ov is not null)
            {
                var r = ov();
                if (!r.Ok) return false;
                acLineStatus = r.Ac;
                batteryFlag = r.Flag;
                percent = r.Percent;
                return true;
            }
            if (!PInvoke.GetSystemPowerStatus(out SYSTEM_POWER_STATUS s)) return false;
            acLineStatus = s.ACLineStatus;
            batteryFlag = s.BatteryFlag;
            percent = s.BatteryLifePercent;
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
        {
            acLineStatus = 0;
            batteryFlag = 0;
            percent = 0;
            return false;
        }
    }
}
