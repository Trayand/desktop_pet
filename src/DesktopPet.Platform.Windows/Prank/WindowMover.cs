using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows.Prank;

/// <summary>
/// Real other-window adapter (D-05, D-12, D-14, D-17). Enumeration reads class names, pids, rects and style
/// bits only, never titles. SetPosition refuses BOTH purposes before any native call unless the windows prank is
/// verified (W-12), and then moves only: no resize, restack or activation.
/// </summary>
public sealed unsafe class WindowMover : IWindowMover
{
    public const int MaxCandidates = 256;
    private const long WsExToolWindow = 0x80, WsCaption = 0xC00000;

    private readonly int _ownPid;
    private readonly Func<bool> _windowsVerified;
    private readonly Func<long, int, int, bool>? _nativeSetPos;
    private readonly Func<IReadOnlyList<WindowCandidate>>? _candidateSource;

    public WindowMover(
        int ownPid,
        Func<bool>? windowsVerified = null,
        Func<long, int, int, bool>? nativeSetPos = null,
        Func<IReadOnlyList<WindowCandidate>>? candidateSource = null)
    {
        _ownPid = ownPid;
        _windowsVerified = windowsVerified ?? (() => PrankVerification.WindowsVerified);
        _nativeSetPos = nativeSetPos;
        _candidateSource = candidateSource;
    }

    public IReadOnlyList<WindowCandidate> EnumerateCandidates()
    {
        IReadOnlyList<WindowCandidate> raw = _candidateSource is not null ? _candidateSource() : EnumerateReal();
        var result = new List<WindowCandidate>(Math.Min(raw.Count, MaxCandidates));
        foreach (var c in raw)
        {
            if (c.Pid == _ownPid) continue;
            result.Add(c);
            if (result.Count >= MaxCandidates) break;
        }
        return result;
    }

    public bool TryGetRect(long hwnd, out PxRect rect)
    {
        rect = default;
        if (hwnd == 0) return false;
        try
        {
            var h = new HWND((nint)hwnd);
            if (!PInvoke.IsWindow(h)) return false;
            if (!PInvoke.GetWindowRect(h, out var r)) return false;
            rect = new PxRect(r.left, r.top, r.right, r.bottom);
            return true;
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { return false; }
    }

    public bool TryGetPid(long hwnd, out int pid)
    {
        pid = 0;
        if (hwnd == 0) return false;
        try
        {
            uint p = 0;
            if (PInvoke.GetWindowThreadProcessId(new HWND((nint)hwnd), &p) == 0 || p == 0) return false;
            pid = (int)p;
            return true;
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { return false; }
    }

    public WindowMoveResult SetPosition(long hwnd, int x, int y, MovePurpose purpose)
    {
        // W-12: Apply and Restore share the same gate; refuse before any native call.
        if (!_windowsVerified()) return new WindowMoveResult(WindowMoveFailure.Refused, null);
        try
        {
            if (_nativeSetPos is null && !PInvoke.IsWindow(new HWND((nint)hwnd)))
                return new WindowMoveResult(WindowMoveFailure.Missing, null);

            bool ok = _nativeSetPos is not null
                ? _nativeSetPos(hwnd, x, y)
                : (bool)PInvoke.SetWindowPos(new HWND((nint)hwnd), HWND.Null, x, y, 0, 0,
                    SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
            if (!ok) return new WindowMoveResult(WindowMoveFailure.Denied, null);
            return TryGetRect(hwnd, out var rb)
                ? new WindowMoveResult(WindowMoveFailure.None, rb)
                : new WindowMoveResult(WindowMoveFailure.Missing, null);
        }
        catch (Exception ex) when (IsNativeFailure(ex))
        {
            return new WindowMoveResult(WindowMoveFailure.Denied, null);
        }
    }

    // ---- real enumeration (read-only) ----------------------------------------------------------------------------

    private sealed class Collector
    {
        public readonly List<WindowCandidate> Items = new();
        public readonly Dictionary<int, bool> Elevation = new();
        public int OwnPid;
    }

    private IReadOnlyList<WindowCandidate> EnumerateReal()
    {
        var collector = new Collector { OwnPid = _ownPid };
        var handle = GCHandle.Alloc(collector);
        try
        {
            PInvoke.EnumWindows(&EnumProc, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { }
        finally { handle.Free(); }
        return collector.Items;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static BOOL EnumProc(HWND hwnd, LPARAM lParam)
    {
        try
        {
            var c = (Collector?)GCHandle.FromIntPtr((nint)lParam.Value).Target;
            if (c is null) return false;
            if (c.Items.Count >= MaxCandidates) return false;
            if (TryBuild(hwnd, c, out var cand)) c.Items.Add(cand!);
            return c.Items.Count < MaxCandidates;
        }
        catch { return false; }
    }

    private static bool TryBuild(HWND hwnd, Collector c, out WindowCandidate? cand)
    {
        cand = null;
        try
        {
            if (hwnd.IsNull) return false;
            uint pid = 0;
            if (PInvoke.GetWindowThreadProcessId(hwnd, &pid) == 0 || pid == 0) return false;
            if ((int)pid == c.OwnPid) return false;
            if (!PInvoke.GetWindowRect(hwnd, out var wr)) return false;
            var rect = new PxRect(wr.left, wr.top, wr.right, wr.bottom);

            char* buf = stackalloc char[128];
            var n = PInvoke.GetClassName(hwnd, buf, 128);
            var cls = n > 0 ? new string(buf, 0, n) : string.Empty;

            var style = (long)PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
            var ex = (long)PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);

            var hmon = PInvoke.MonitorFromWindow(hwnd, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
            var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
            PxRect work = default, mon = default;
            bool haveMon = !hmon.IsNull && PInvoke.GetMonitorInfo(hmon, &mi);
            if (haveMon)
            {
                work = new PxRect(mi.rcWork.left, mi.rcWork.top, mi.rcWork.right, mi.rcWork.bottom);
                mon = new PxRect(mi.rcMonitor.left, mi.rcMonitor.top, mi.rcMonitor.right, mi.rcMonitor.bottom);
            }

            bool fullscreen = false;
            RECT fr;
            if (haveMon && PInvoke.DwmGetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, &fr, (uint)sizeof(RECT)).Succeeded)
            {
                fullscreen = Math.Abs(fr.left - mon.Left) <= 1 && Math.Abs(fr.top - mon.Top) <= 1
                          && Math.Abs(fr.right - mon.Right) <= 1 && Math.Abs(fr.bottom - mon.Bottom) <= 1;
            }

            uint cloaked = 0;
            bool isCloaked = PInvoke.DwmGetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;

            if (!c.Elevation.TryGetValue((int)pid, out var elevated))
            {
                elevated = ElevationProbe.IsElevated((int)pid) is not false; // unknown counts as elevated
                c.Elevation[(int)pid] = elevated;
            }

            var owner = PInvoke.GetWindow(hwnd, GET_WINDOW_CMD.GW_OWNER);
            cand = new WindowCandidate(
                (long)hwnd.Value, (int)pid, rect, cls, work,
                PInvoke.IsWindowVisible(hwnd), PInvoke.IsIconic(hwnd), PInvoke.IsZoomed(hwnd), isCloaked,
                (ex & WsExToolWindow) != 0, (style & WsCaption) == WsCaption, !owner.IsNull,
                elevated, fullscreen);
            return true;
        }
        catch (Exception e) when (IsNativeFailure(e)) { return false; }
    }

    private static bool IsNativeFailure(Exception ex)
        => ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException;
}
