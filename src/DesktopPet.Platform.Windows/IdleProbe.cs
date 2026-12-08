using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Hook-free idle query (D-05, D-07). Only a last-input timestamp is read via GetLastInputInfo and the
/// cursor position via GetCursorPos; nothing is installed and nothing is logged.
/// </summary>
public static class IdleProbe
{
    /// <summary>Test seam; null (inert) in production.</summary>
    internal static Func<(bool Ok, uint IdleMs)>? ReaderOverride { get; set; }

    /// <summary>Wrap-safe idle ms from two ticks; same arithmetic as <see cref="InputIdle.IdleMs"/>.</summary>
    public static uint IdleFrom(uint nowTick, uint lastInputTick) => InputIdle.IdleMs(nowTick, lastInputTick);

    /// <summary>False when the query fails; callers must then treat the user as active.</summary>
    public static unsafe bool TryGetIdleMs(out uint idleMs)
    {
        idleMs = 0;
        var ov = ReaderOverride;
        if (ov is not null)
        {
            var r = ov();
            idleMs = r.IdleMs;
            return r.Ok;
        }
        var info = new LASTINPUTINFO { cbSize = (uint)sizeof(LASTINPUTINFO) };
        if (!PInvoke.GetLastInputInfo(ref info)) return false;
        idleMs = InputIdle.IdleMs(unchecked((uint)Environment.TickCount), info.dwTime);
        return true;
    }

    public static PxPoint CursorPos()
    {
        PInvoke.GetCursorPos(out var p);
        return new PxPoint(p.X, p.Y);
    }
}
