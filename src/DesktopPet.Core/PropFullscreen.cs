namespace DesktopPet.Core;

/// <summary>D-15: per-prop fullscreen decision keyed by the prop's own monitor, re-resolved on every call.</summary>
public static class PropFullscreen
{
    public static bool ShouldHide(IReadOnlySet<int> fullscreenMonitors, IReadOnlyList<MonitorInfo> monitors,
        double cx, double feetY, int sizePx)
    {
        var anchor = new PxPoint(
            (int)Math.Round(cx, MidpointRounding.AwayFromZero),
            (int)Math.Round(feetY - sizePx / 2.0, MidpointRounding.AwayFromZero));
        var mon = MonitorLayoutMath.FindMonitorForAnchor(monitors, anchor);
        if (mon is null) return false;
        return FullscreenPolicy.ShouldHide(fullscreenMonitors, mon.Index, FullscreenScope.ThisMonitor);
    }
}
