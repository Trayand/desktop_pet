namespace DesktopPet.Core;

/// <summary>Which screen edge the taskbar is docked to (ABE_* values).</summary>
public enum TaskbarEdge { None, Left, Top, Right, Bottom }

public static class TaskbarEdges
{
    /// <summary>0 Left, 1 Top, 2 Right, 3 Bottom, anything else None.</summary>
    public static TaskbarEdge FromAbe(int abe) => abe switch
    {
        0 => TaskbarEdge.Left,
        1 => TaskbarEdge.Top,
        2 => TaskbarEdge.Right,
        3 => TaskbarEdge.Bottom,
        _ => TaskbarEdge.None,
    };
}

public enum WallSide { Left, Right }

/// <summary>X = wall plane x; FloorY = work-area bottom; TopY = work-area top.</summary>
public readonly record struct ClimbableWall(WallSide Side, double X, double FloorY, double TopY);

/// <summary>
/// Pure geometry of the static world: the union of every monitor WorkArea (D-12). Physical px, no Win32.
/// </summary>
public sealed class WorldGeometry
{
    private readonly PxRect[] _areas;

    private readonly SurfaceSegment[] _surfaces;

    private WorldGeometry(PxRect[] areas) : this(areas, Array.Empty<SurfaceSegment>()) { }

    private WorldGeometry(PxRect[] areas, SurfaceSegment[] surfaces)
    {
        _areas = areas;
        _surfaces = surfaces;
    }

    /// <summary>D-08: walkable window tops. Surfaces never extend the work-area union.</summary>
    public IReadOnlyList<SurfaceSegment> Surfaces => _surfaces;

    public WorldGeometry WithSurfaces(IReadOnlyList<SurfaceSegment> surfaces) => new(_areas, surfaces.ToArray());

    /// <summary>Nearest window top at or below the feet (within tolPx above) under x; X1 exclusive.</summary>
    public (double Y, long Id)? SurfaceFloorBelow(double x, double feetY, double tolPx)
    {
        var xi = (int)Math.Floor(x);
        (double Y, long Id)? best = null;
        foreach (var s in _surfaces)
        {
            if (xi < s.X0 || xi >= s.X1) continue;
            if (s.Y < feetY - tolPx) continue;
            if (best is null || s.Y < best.Value.Y) best = (s.Y, s.Id);
        }
        return best;
    }

    public IReadOnlyList<PxRect> WorkAreas => _areas;

    public static WorldGeometry FromMonitors(IReadOnlyList<MonitorInfo> monitors, TaskbarEdge autoHideEdge = TaskbarEdge.None)
    {
        var list = new List<PxRect>(monitors.Count);
        foreach (var m in monitors)
        {
            var w = m.WorkArea;
            var b = m.Bounds;
            w = autoHideEdge switch
            {
                TaskbarEdge.Left => w with { Left = b.Left },
                TaskbarEdge.Top => w with { Top = b.Top },
                TaskbarEdge.Right => w with { Right = b.Right },
                TaskbarEdge.Bottom => w with { Bottom = b.Bottom },
                _ => w,
            };
            list.Add(w);
        }
        return new WorldGeometry(list.ToArray());
    }

    public static WorldGeometry FromWorkAreas(IReadOnlyList<PxRect> areas) => new(areas.ToArray());

    /// <summary>Work areas of different monitors do not overlap, so summed intersection area == rect area means covered.</summary>
    public static bool CoveredByUnion(IReadOnlyList<PxRect> areas, PxRect r)
    {
        if (areas.Count == 0 || r.Width <= 0 || r.Height <= 0) return false;
        long covered = 0;
        foreach (var a in areas)
            covered += IntersectionArea(a, r);
        return covered >= (long)r.Width * r.Height;
    }

    private static long IntersectionArea(PxRect a, PxRect r)
    {
        var w = Math.Min(r.Right, a.Right) - Math.Max(r.Left, a.Left);
        var h = Math.Min(r.Bottom, a.Bottom) - Math.Max(r.Top, a.Top);
        return w > 0 && h > 0 ? (long)w * h : 0;
    }

    public bool Covers(PxRect r) => CoveredByUnion(_areas, r);

    public static PxRect BodyRect(double cx, double feetY, int bodyW, int size)
    {
        var left = (int)Math.Round(cx - bodyW / 2.0, MidpointRounding.AwayFromZero);
        var top = (int)Math.Round(feetY - size, MidpointRounding.AwayFromZero);
        return new PxRect(left, top, left + bodyW, top + size);
    }

    public bool CoversBody(double cx, double feetY, int bodyW, int size) => Covers(BodyRect(cx, feetY, bodyW, size));

    private bool InAnyArea(int x, int y)
    {
        var p = new PxPoint(x, y);
        foreach (var a in _areas)
            if (a.Contains(p)) return true;
        return false;
    }

    /// <summary>PR-25: nearest exposed bottom at or below the feet at x (nothing directly beneath it).</summary>
    public double? FloorBelow(double x, double feetY, double tolPx)
    {
        var xi = (int)Math.Floor(x);
        int? best = null;
        foreach (var a in _areas)
        {
            if (xi < a.Left || xi >= a.Right) continue;
            if (a.Bottom < feetY - tolPx) continue;
            if (InAnyArea(xi, a.Bottom)) continue;
            if (best is null || a.Bottom < best) best = a.Bottom;
        }
        return best;
    }

    /// <summary>PR-31: a higher exposed floor within maxRisePx above the feet (and more than tolPx above).</summary>
    public double? StepUpFloor(double x, double feetY, double maxRisePx, double tolPx)
    {
        var xi = (int)Math.Floor(x);
        int? best = null;
        foreach (var a in _areas)
        {
            if (xi < a.Left || xi >= a.Right) continue;
            var b = a.Bottom;
            if (b < feetY - maxRisePx || b >= feetY - tolPx) continue;
            if (InAnyArea(xi, b)) continue;
            if (best is null || b > best) best = b;
        }
        return best;
    }

    public double ClampBodyX(double cx0, double cx1, double feetY, int bodyW, int size)
    {
        if (CoversBody(cx1, feetY, bodyW, size)) return cx1;
        double lo = cx0, hi = cx1;
        for (var i = 0; i < 10; i++)
        {
            var mid = (lo + hi) / 2;
            if (CoversBody(mid, feetY, bodyW, size)) lo = mid; else hi = mid;
        }
        return lo;
    }

    public double ClampBodyFeetY(double cx, double feetY0, double feetY1, int bodyW, int size)
    {
        if (CoversBody(cx, feetY1, bodyW, size)) return feetY1;
        double lo = feetY0, hi = feetY1;
        for (var i = 0; i < 10; i++)
        {
            var mid = (lo + hi) / 2;
            if (CoversBody(cx, mid, bodyW, size)) lo = mid; else hi = mid;
        }
        return lo;
    }

    public double ClampHorizontalOffset(double cx, double feetY, int bodyW, int size, double desiredOffsetPx)
    {
        if (!CoversBody(cx, feetY, bodyW, size)) return desiredOffsetPx;
        if (CoversBody(cx + desiredOffsetPx, feetY, bodyW, size)) return desiredOffsetPx;
        double lo = 0, hi = desiredOffsetPx;
        for (var i = 0; i < 10; i++)
        {
            var mid = (lo + hi) / 2;
            if (CoversBody(cx + mid, feetY, bodyW, size)) lo = mid; else hi = mid;
        }
        return lo;
    }

    /// <summary>D-20: nearest valid placement inside the union (SnapToVisible clamp adapted to WorkArea).</summary>
    public (double Cx, double FeetY) NearestValidPlacement(double cx, double feetY, int bodyW, int size)
    {
        if (_areas.Length == 0 || CoversBody(cx, feetY, bodyW, size)) return (cx, feetY);

        var bcx = cx;
        var bcy = feetY - size / 2.0;
        PxRect best = _areas[0];
        var bestDist = double.MaxValue;
        foreach (var a in _areas)
        {
            var px = Math.Clamp(bcx, a.Left, a.Right);
            var py = Math.Clamp(bcy, a.Top, a.Bottom);
            var d = (bcx - px) * (bcx - px) + (bcy - py) * (bcy - py);
            if (d < bestDist) { bestDist = d; best = a; }
        }

        double nx;
        var minX = best.Left + bodyW / 2.0;
        var maxX = best.Right - bodyW / 2.0;
        nx = maxX < minX ? (best.Left + best.Right) / 2.0 : Math.Clamp(cx, minX, maxX);

        double ny;
        var minY = best.Top + size;
        ny = best.Bottom < minY ? best.Bottom : Math.Clamp(feetY, minY, best.Bottom);
        return (nx, ny);
    }

    /// <summary>D-18: nearest outer wall within reach on the work area the pet stands in.</summary>
    public ClimbableWall? FindClimbableWall(double cx, double feetY, int bodyW, int size, double maxReachPx)
    {
        var px = (int)Math.Floor(cx);
        var py = (int)Math.Floor(feetY) - 1;
        PxRect? found = null;
        foreach (var a in _areas)
            if (a.Contains(new PxPoint(px, py))) { found = a; break; }
        if (found is not { } area) return null;
        if (area.Height < 2 * size) return null;

        ClimbableWall? best = null;
        var bestReach = double.MaxValue;

        var leftReach = (cx - bodyW / 2.0) - area.Left;
        if (leftReach >= -1 && leftReach <= maxReachPx && StripUncovered(new PxRect(area.Left - 1, area.Top, area.Left, area.Bottom)))
        {
            best = new ClimbableWall(WallSide.Left, area.Left, area.Bottom, area.Top);
            bestReach = leftReach;
        }

        var rightReach = area.Right - (cx + bodyW / 2.0);
        if (rightReach >= -1 && rightReach <= maxReachPx && rightReach < bestReach
            && StripUncovered(new PxRect(area.Right, area.Top, area.Right + 1, area.Bottom)))
        {
            best = new ClimbableWall(WallSide.Right, area.Right, area.Bottom, area.Top);
        }
        return best;
    }

    private bool StripUncovered(PxRect strip)
    {
        foreach (var a in _areas)
            if (IntersectionArea(a, strip) > 0) return false;
        return true;
    }

    /// <summary>D-05 room: distance walked in direction dir (2 px steps) while the body stays covered, capped at limitPx.</summary>
    public double FreeRun(double cx, double feetY, int bodyW, int size, int dir, double limitPx)
    {
        if (dir != 1 && dir != -1) return 0;
        double walked = 0;
        while (walked < limitPx)
        {
            var step = Math.Min(2.0, limitPx - walked);
            if (!CoversBody(cx + dir * (walked + step), feetY, bodyW, size)) break;
            walked += step;
        }
        return walked;
    }
}
