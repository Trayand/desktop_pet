namespace DesktopPet.Core;

/// <summary>Pure window-top segment computation (z-order occlusion by interval subtraction).</summary>
public static class SurfaceGeometry
{
    public const int MaxWindows = 512;

    /// <summary>
    /// Visible walkable top edges. zTopDown is ordered top-most first. Pass the BASE world (without surfaces).
    /// </summary>
    public static IReadOnlyList<SurfaceSegment> TopSegments(
        IReadOnlyList<WindowFacts> zTopDown, IReadOnlyList<MonitorInfo> monitors, WorldGeometry world,
        int bodyWidthPx, int sizePx, int minWidthPx)
    {
        var result = new List<SurfaceSegment>();
        var n = Math.Min(zTopDown.Count, MaxWindows);
        var pieces = new List<(int A, int B)>();
        var next = new List<(int A, int B)>();
        for (var i = 0; i < n; i++)
        {
            var w = zTopDown[i];
            if (!WindowSurfaceFilter.IsFloorCandidate(w)) continue;
            var y = w.Frame.Top;
            pieces.Clear();
            pieces.Add((w.Frame.Left, w.Frame.Right));
            for (var j = 0; j < i && pieces.Count > 0; j++)
            {
                var h = zTopDown[j];
                if (!WindowSurfaceFilter.IsOccluder(h)) continue;
                if (!(h.Frame.Top <= y && y < h.Frame.Bottom)) continue;
                next.Clear();
                foreach (var (a, b) in pieces)
                {
                    if (h.Frame.Right <= a || h.Frame.Left >= b) { next.Add((a, b)); continue; }
                    if (h.Frame.Left > a) next.Add((a, h.Frame.Left));
                    if (h.Frame.Right < b) next.Add((h.Frame.Right, b));
                }
                (pieces, next) = (next, pieces);
            }

            foreach (var (a, b) in pieces)
            {
                if (b - a < minWidthPx) continue;
                var cx = (int)(((long)a + b) / 2);
                if (!InAnyBounds(monitors, cx, y)) continue;
                if (!world.Covers(new PxRect(cx, y, cx + 1, y + 1))) continue;
                if (!world.Covers(WorldGeometry.BodyRect(cx, y, bodyWidthPx, sizePx))) continue;
                result.Add(new SurfaceSegment(w.Id, a, b, y));
            }
        }
        return result;
    }

    private static bool InAnyBounds(IReadOnlyList<MonitorInfo> monitors, int x, int y)
    {
        var p = new PxPoint(x, y);
        foreach (var m in monitors) if (m.Bounds.Contains(p)) return true;
        return false;
    }

    public static bool SupportsAt(IReadOnlyList<SurfaceSegment> segments, long id, double cx, double feetY, double tolPx)
    {
        var x = (int)Math.Floor(cx);
        foreach (var s in segments)
            if (s.Id == id && s.X0 <= x && x < s.X1 && Math.Abs(s.Y - feetY) <= tolPx) return true;
        return false;
    }

    public static IReadOnlyList<SurfaceSegment> TranslateWindow(IReadOnlyList<SurfaceSegment> segments, long id, int dx, int dy)
    {
        var r = new List<SurfaceSegment>(segments.Count);
        foreach (var s in segments)
            r.Add(s.Id == id ? s with { X0 = s.X0 + dx, X1 = s.X1 + dx, Y = s.Y + dy } : s);
        return r;
    }

    public static bool TouchesBand(PxRect? oldRect, PxRect newRect, PxRect band) =>
        Overlaps(newRect, band) || (oldRect is { } o && Overlaps(o, band));

    private static bool Overlaps(PxRect a, PxRect b) =>
        a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;
}
