using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace DesktopPet.Platform.Windows;

/// <summary>Enumerates displays in physical virtual-screen pixels (negative coordinates are normal).</summary>
public static unsafe class MonitorProvider
{
    [ThreadStatic] private static List<nint>? t_handles;

    /// <summary>Cursor position in physical virtual-screen pixels.</summary>
    public static PxPoint GetCursorPosition()
    {
        PInvoke.GetCursorPos(out var p);
        return new PxPoint(p.X, p.Y);
    }

    public static IReadOnlyList<MonitorInfo> GetMonitors()
    {
        t_handles = new List<nint>();
        try
        {
            // Static unmanaged-callers-only callback: no delegate to keep alive.
            PInvoke.EnumDisplayMonitors(HDC.Null, (RECT*)null, &EnumProc, default);
            var result = new List<MonitorInfo>(t_handles.Count);
            foreach (var h in t_handles)
            {
                var hmon = new HMONITOR(h);
                var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
                if (!PInvoke.GetMonitorInfo(hmon, &info)) continue;

                uint dpiX = 96, dpiY = 96;
                if (PInvoke.GetDpiForMonitor(hmon, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, &dpiX, &dpiY).Failed || dpiX == 0)
                    dpiX = 96;

                result.Add(new MonitorInfo(
                    result.Count,
                    new PxRect(info.rcMonitor.left, info.rcMonitor.top, info.rcMonitor.right, info.rcMonitor.bottom),
                    new PxRect(info.rcWork.left, info.rcWork.top, info.rcWork.right, info.rcWork.bottom),
                    (int)dpiX,
                    (info.dwFlags & PInvoke.MONITORINFOF_PRIMARY) != 0));
            }
            return result;
        }
        finally
        {
            t_handles = null;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static BOOL EnumProc(HMONITOR hMonitor, HDC hdc, RECT* rect, LPARAM lParam)
    {
        t_handles?.Add((nint)hMonitor.Value);
        return true;
    }
}
