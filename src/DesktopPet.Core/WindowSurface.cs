namespace DesktopPet.Core;

/// <summary>Shell role of a window class: ordinary, desktop host, or taskbar family.</summary>
public enum WindowShellKind { None, Desktop, Taskbar }

/// <summary>
/// Plain-data description of a top-level window. Frame is the DWM extended frame (used for tops);
/// WindowRect is GetWindowRect (fullscreen test only). Id is the HWND value.
/// </summary>
public readonly record struct WindowFacts(
    long Id, PxRect Frame, PxRect WindowRect, bool Visible, bool Iconic, bool Cloaked,
    bool ToolWindow, bool Topmost, WindowShellKind Shell, bool ClickThrough = false);

/// <summary>Extended-style rules shared by Platform fact extraction and tests.</summary>
public static class WindowStyles
{
    public const long WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;

    /// <summary>
    /// True for an input-passive overlay (NVIDIA Overlay, Discord, Game Bar...): layered AND either WS_EX_TRANSPARENT or
    /// (WS_EX_NOACTIVATE + WS_EX_TOOLWINDOW; NVIDIA CEF-OSC-WIDGET is exactly 0x8080080 and click-through via hit-testing).
    /// A real fullscreen app window (opaque, activatable) matches neither form, so it still counts.
    /// </summary>
    public static bool IsClickThroughOverlay(long exStyle) =>
        (exStyle & WS_EX_LAYERED) != 0
        && ((exStyle & WS_EX_TRANSPARENT) != 0
            || ((exStyle & WS_EX_NOACTIVATE) != 0 && (exStyle & WS_EX_TOOLWINDOW) != 0));
}

/// <summary>Walkable top edge of a window: half-open on x, Y is the feet line.</summary>
public readonly record struct SurfaceSegment(long Id, int X0, int X1, int Y);

/// <summary>Shell window class table.</summary>
public static class ShellClasses
{
    /// <summary>Classify a window class name (case-insensitive).</summary>
    public static WindowShellKind Classify(string? className)
    {
        if (string.IsNullOrEmpty(className)) return WindowShellKind.None;
        if (Eq(className, "Progman") || Eq(className, "WorkerW")) return WindowShellKind.Desktop;
        if (Eq(className, "Shell_TrayWnd") || Eq(className, "Shell_SecondaryTrayWnd")
            || Eq(className, "NotifyIconOverflowWindow")) return WindowShellKind.Taskbar;
        return WindowShellKind.None;
    }

    private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Floor / occluder rules for windows (D-09).</summary>
public static class WindowSurfaceFilter
{
    public const int MaxAbsCoordinate = 100000;

    public static bool IsValidRect(PxRect r) =>
        r.Width > 0 && r.Height > 0
        && Math.Abs((long)r.Left) <= MaxAbsCoordinate && Math.Abs((long)r.Right) <= MaxAbsCoordinate
        && Math.Abs((long)r.Top) <= MaxAbsCoordinate && Math.Abs((long)r.Bottom) <= MaxAbsCoordinate;

    public static bool IsOccluder(WindowFacts w) =>
        w.Visible && !w.Iconic && !w.Cloaked && w.Shell != WindowShellKind.Desktop && IsValidRect(w.Frame);

    public static bool IsFloorCandidate(WindowFacts w) =>
        IsOccluder(w) && !w.ToolWindow && w.Shell == WindowShellKind.None;
}
