namespace DesktopPet.Core;

/// <summary>Which monitors a fullscreen window hides the pet on (D-02).</summary>
public enum FullscreenScope { ThisMonitor, AllMonitors }

/// <summary>
/// Pure fullscreen decision (D-03): a monitor is fullscreen when its front major window's GetWindowRect
/// equals the monitor bounds within a pixel. API-agnostic; Desktop and Taskbar shell windows and click-through overlays (NVIDIA/Discord/Game Bar) are excluded.
/// </summary>
public static class FullscreenPolicy
{
    public const int TolerancePx = 1;
    public const double MajorWindowFraction = 0.5;

    public static bool IsFullscreen(PxRect windowRect, PxRect monitorBounds, int tolPx = TolerancePx) =>
        Math.Abs(windowRect.Left - monitorBounds.Left) <= tolPx
        && Math.Abs(windowRect.Top - monitorBounds.Top) <= tolPx
        && Math.Abs(windowRect.Right - monitorBounds.Right) <= tolPx
        && Math.Abs(windowRect.Bottom - monitorBounds.Bottom) <= tolPx;

    public static IReadOnlySet<int> FullscreenMonitors(IReadOnlyList<MonitorInfo> monitors, IReadOnlyList<WindowFacts> zTopDown)
    {
        var result = new HashSet<int>();
        if (monitors is null || zTopDown is null || monitors.Count == 0 || zTopDown.Count == 0) return result;

        foreach (var m in monitors)
        {
            var monitorArea = (long)m.Bounds.Width * m.Bounds.Height;
            if (monitorArea <= 0) continue;
            foreach (var w in zTopDown)
            {
                if (!w.Visible || w.Iconic || w.Cloaked || w.ClickThrough || w.Shell != WindowShellKind.None) continue;
                var r = w.WindowRect;
                if (r.Width <= 0 || r.Height <= 0) continue;
                if (!m.Bounds.Contains(r.Center)) continue;
                var area = (long)r.Width * r.Height;
                if (area < monitorArea * MajorWindowFraction) continue;
                if (IsFullscreen(r, m.Bounds)) result.Add(m.Index);
                break;
            }
        }
        return result;
    }

    public static bool ShouldHide(IReadOnlySet<int> fullscreenMonitors, int anchorMonitorIndex,
        FullscreenScope scope = FullscreenScope.ThisMonitor) =>
        scope == FullscreenScope.AllMonitors
            ? fullscreenMonitors.Count > 0
            : fullscreenMonitors.Contains(anchorMonitorIndex);
}
