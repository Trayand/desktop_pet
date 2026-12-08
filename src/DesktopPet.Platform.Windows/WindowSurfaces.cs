using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Read-only view of other processes' top-level windows (D-07, D-09). Reports geometry, cloaked/tool state and
/// shell kind only: no title, process name or path is ever read (D-11), and nothing is sent to or moved on a
/// foreign window. Filtering decisions live in Core.
/// </summary>
public static unsafe class WindowSurfaces
{
    private const long WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8;

    private sealed class Collector
    {
        public readonly List<WindowFacts> Items = new();
    }

    public static IReadOnlyList<WindowFacts> Enumerate()
    {
        var collector = new Collector();
        var handle = GCHandle.Alloc(collector);
        try
        {
            PInvoke.EnumWindows(&EnumProc, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            // return whatever was collected
        }
        finally
        {
            handle.Free();
        }
        return collector.Items;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static BOOL EnumProc(HWND hwnd, LPARAM lParam)
    {
        try
        {
            var collector = (Collector?)GCHandle.FromIntPtr((nint)lParam.Value).Target;
            if (collector is null) return false;
            if (collector.Items.Count >= SurfaceGeometry.MaxWindows) return false;
            if (TryBuildFacts(hwnd, out var facts)) collector.Items.Add(facts);
            return collector.Items.Count < SurfaceGeometry.MaxWindows;
        }
        catch
        {
            // never let an exception cross the native boundary
            return false;
        }
    }

    private static bool TryBuildFacts(HWND hwnd, out WindowFacts facts)
    {
        facts = default;
        try
        {
            if (hwnd.IsNull) return false;
            if (!PInvoke.IsWindowVisible(hwnd)) return false;
            if (PInvoke.IsIconic(hwnd)) return false;

            uint pid = 0;
            if (PInvoke.GetWindowThreadProcessId(hwnd, &pid) == 0) return false;
            if (pid == (uint)Environment.ProcessId) return false;

            if (!PInvoke.GetWindowRect(hwnd, out var wr)) return false;
            var windowRect = new PxRect(wr.left, wr.top, wr.right, wr.bottom);
            var frame = ReadFrame(hwnd) ?? windowRect;
            if (frame.Width <= 0 || frame.Height <= 0) return false;

            var ex = (long)PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            var shell = ClassifyShell(hwnd);

            facts = BuildFacts((long)hwnd.Value, frame, windowRect, ReadCloaked(hwnd), ex, shell);
            return true;
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            return false;
        }
    }

    /// <summary>Pure assembly of facts from already-read values (testable without a real desktop).</summary>
    internal static WindowFacts BuildFacts(long id, PxRect frame, PxRect windowRect, bool cloaked, long exStyle, WindowShellKind shell)
        => new(id, frame, windowRect, true, false, cloaked,
            (exStyle & WS_EX_TOOLWINDOW) != 0, (exStyle & WS_EX_TOPMOST) != 0, shell,
            WindowStyles.IsClickThroughOverlay(exStyle));

    private static PxRect? ReadFrame(HWND hwnd)
    {
        RECT r;
        var hr = PInvoke.DwmGetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, &r, (uint)sizeof(RECT));
        if (hr.Failed) return null;
        return new PxRect(r.left, r.top, r.right, r.bottom);
    }

    private static bool ReadCloaked(HWND hwnd)
    {
        uint cloaked = 0;
        var hr = PInvoke.DwmGetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint));
        return hr.Succeeded && cloaked != 0;
    }

    public static bool TryReadFrame(long hwnd, out PxRect frame)
    {
        frame = default;
        if (hwnd == 0) return false;
        try
        {
            var h = new HWND((nint)hwnd);
            if (!PInvoke.IsWindow(h)) return false;
            var f = ReadFrame(h);
            if (f is { } dwm) { frame = dwm; return true; }
            if (!PInvoke.GetWindowRect(h, out var wr)) return false;
            frame = new PxRect(wr.left, wr.top, wr.right, wr.bottom);
            return true;
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            return false;
        }
    }

    public static bool TryGetFacts(long hwnd, out WindowFacts facts)
    {
        facts = default;
        if (hwnd == 0) return false;
        return TryBuildFacts(new HWND((nint)hwnd), out facts);
    }

    public static long GetForegroundId()
    {
        try { return (long)PInvoke.GetForegroundWindow().Value; }
        catch (Exception ex) when (IsNativeFailure(ex)) { return 0; }
    }

    public static WindowShellKind ClassifyShell(long hwnd)
        => hwnd == 0 ? WindowShellKind.None : ClassifyShell(new HWND((nint)hwnd));

    private static WindowShellKind ClassifyShell(HWND hwnd)
    {
        try
        {
            char* buf = stackalloc char[64];
            var n = PInvoke.GetClassName(hwnd, buf, 64);
            if (n <= 0) return WindowShellKind.None;
            return ShellClasses.Classify(new string(buf, 0, n));
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            return WindowShellKind.None;
        }
    }

    public static bool IsCloaked(long hwnd)
    {
        if (hwnd == 0) return false;
        try { return ReadCloaked(new HWND((nint)hwnd)); }
        catch (Exception ex) when (IsNativeFailure(ex)) { return false; }
    }

    private static bool IsNativeFailure(Exception ex)
        => ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException;
}
