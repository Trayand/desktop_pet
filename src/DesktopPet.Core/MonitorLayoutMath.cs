namespace DesktopPet.Core;

/// <summary>Pure placement math in physical virtual-screen pixels. No Windows API use.</summary>
public static class MonitorLayoutMath
{
    public static MonitorInfo? FindMonitorForAnchor(IReadOnlyList<MonitorInfo> m, PxPoint anchor)
    {
        foreach (var mon in m)
            if (mon.Bounds.Contains(anchor)) return mon;
        return null;
    }

    /// <summary>D-15: bottom-right of the primary work area, 16 DIP from the right edge, feet on the taskbar line.</summary>
    public static PxPoint FirstLaunchPosition(IReadOnlyList<MonitorInfo> m)
    {
        if (m.Count == 0) return new PxPoint(0, 0);
        var mon = m.FirstOrDefault(x => x.IsPrimary) ?? m[0];
        var size = ScalePolicy.WindowSize(mon.Dpi);
        var margin = (int)Math.Round(16 * ScalePolicy.EffectiveScale(mon.Dpi));
        return new PxPoint(mon.WorkArea.Right - margin - size, mon.WorkArea.Bottom - size);
    }

    /// <summary>D-07: keep the whole pet rect inside real screen area (monitor Bounds, not work area).</summary>
    public static PxPoint SnapToVisible(IReadOnlyList<MonitorInfo> m, PxPoint topLeft, int size)
    {
        if (m.Count == 0) return topLeft;
        var rect = PxRect.FromTopLeft(topLeft, size, size);

        if (m.Any(x => x.Bounds.Contains(rect))) return topLeft;
        if (CoveredByUnion(m, rect)) return topLeft;

        var center = rect.Center;
        MonitorInfo? best = null;
        long bestDist = long.MaxValue;
        foreach (var mon in m)
        {
            var cx = Math.Clamp(center.X, mon.Bounds.Left, Math.Max(mon.Bounds.Left, mon.Bounds.Right - 1));
            var cy = Math.Clamp(center.Y, mon.Bounds.Top, Math.Max(mon.Bounds.Top, mon.Bounds.Bottom - 1));
            long dx = center.X - cx, dy = center.Y - cy;
            var d = dx * dx + dy * dy;
            if (d < bestDist) { bestDist = d; best = mon; }
        }

        var b = best!.Bounds;
        var x = Math.Clamp(topLeft.X, b.Left, Math.Max(b.Left, b.Right - size));
        var y = Math.Clamp(topLeft.Y, b.Top, Math.Max(b.Top, b.Bottom - size));
        return new PxPoint(x, y);
    }

    /// <summary>D-14: restore the saved spot, or fall back to the first-launch spot when it is on no monitor.</summary>
    public static PxPoint RestorePosition(IReadOnlyList<MonitorInfo> m, PxPoint? saved, int size)
    {
        if (saved is not { } s) return FirstLaunchPosition(m);
        var center = new PxPoint(s.X + size / 2, s.Y + size / 2);
        return FindMonitorForAnchor(m, center) is null
            ? FirstLaunchPosition(m)
            : SnapToVisible(m, s, size);
    }

    /// <summary>
    /// Seam hysteresis: a scale switch is accepted only when the center of the rect at the NEW scale
    /// (rescaled grab offset, new size) is inside the target monitor. Rescaling moves the center by
    /// offset * (k2 - k1), so "center was in the target" alone would ping-pong at the seam.
    /// </summary>
    public static bool AcceptsScaleSwitch(MonitorInfo target, PxRect newRect) => target.Bounds.Contains(newRect.Center);

    /// <summary>
    /// Startup restore sized for the saved spot's own monitor: restore at the 96 dpi size, find the anchor
    /// monitor at the center of that result, then snap again at that monitor's size.
    /// Returns the final top-left and the anchor monitor (null only when there are no monitors).
    /// </summary>
    public static (PxPoint TopLeft, MonitorInfo? Monitor) RestoreAtAnchorScale(IReadOnlyList<MonitorInfo> m, PxPoint? saved)
    {
        var size0 = ScalePolicy.WindowSize(96);
        var restored = RestorePosition(m, saved, size0);
        var mon = FindMonitorForAnchor(m, PxRect.FromTopLeft(restored, size0, size0).Center);
        if (mon is null) return (restored, null);
        var size = ScalePolicy.WindowSize(mon.Dpi);
        return (SnapToVisible(m, restored, size), mon);
    }

    /// <summary>Feet-centre form of the startup restore (D-33). Callers validate it with WorldGeometry.NearestValidPlacement.</summary>
    public static (double Cx, double FeetY, MonitorInfo? Monitor) RestoreFeetCentre(IReadOnlyList<MonitorInfo> m, PxPoint? saved)
    {
        var (tl, mon) = RestoreAtAnchorScale(m, saved);
        if (mon is null) return (0, 0, null);
        var size = ScalePolicy.WindowSize(mon.Dpi);
        return (tl.X + size / 2.0, tl.Y + size, mon);
    }

    // Monitors do not overlap in Windows virtual-screen space, so summed intersection area == rect area means fully covered.
    private static bool CoveredByUnion(IReadOnlyList<MonitorInfo> m, PxRect r)
    {
        long covered = 0;
        foreach (var mon in m)
        {
            var w = Math.Min(r.Right, mon.Bounds.Right) - Math.Max(r.Left, mon.Bounds.Left);
            var h = Math.Min(r.Bottom, mon.Bounds.Bottom) - Math.Max(r.Top, mon.Bounds.Top);
            if (w > 0 && h > 0) covered += (long)w * h;
        }
        return covered >= (long)r.Width * r.Height;
    }
}
