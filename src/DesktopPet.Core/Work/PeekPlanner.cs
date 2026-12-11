namespace DesktopPet.Core.Work;

/// <summary>TopEdge: sits on the window's top edge, glancing down. Below: sits on a surface under the window's centre, looking
/// up. Corner (whole desktop): settles just outside the window's top-left corner.</summary>
public enum PeekKind { TopEdge, Below, Corner }

/// <summary>A feet-centre spot to peek from. SurfaceId is the window top it stands on (null for a work-area floor or the
/// whole desktop). Face: -1 left, +1 right, 0 keep.</summary>
public readonly record struct PeekSpot(double Cx, double FeetY, long? SurfaceId, PeekKind Kind, int Face)
{
    public PropTarget Target => new(Cx, FeetY, SurfaceId);
}

/// <summary>
/// Where a pet goes to peek at a window, best first. The caller walks to the first spot the pet can reach (the agent's own
/// reach test). Taskbar and windows: the window's visible top edge (absent for a maximized window, or one whose top the pet
/// could not stand on), then the surfaces under the window's centre from the nearest down, then the work-area floor (the
/// taskbar). Whole desktop: one spot just outside the top-left corner, clamped into the work area. Pure geometry.
/// </summary>
public static class PeekPlanner
{
    public static IReadOnlyList<PeekSpot> Candidates(PxRect window, long windowId, MovementMode mode,
        IReadOnlyList<SurfaceSegment> surfaces, IReadOnlyList<PxRect> workAreas, int sizePx, int bodyWidthPx)
    {
        var list = new List<PeekSpot>();
        if (window.Width <= 0 || window.Height <= 0 || workAreas.Count == 0) return list;
        double centre = window.Left + window.Width / 2.0;
        var area = AreaFor(workAreas, window);

        if (mode == MovementMode.FreeRoam)
        {
            if (area is not { } a) return list;
            var half = sizePx / 2.0;
            var cx = Clamp(window.Left - half, a.Left + half, a.Right - half);
            var feet = Clamp(window.Top, a.Top + sizePx, a.Bottom);
            list.Add(new PeekSpot(cx, feet, null, PeekKind.Corner, +1));
            return list;
        }

        var halfBody = bodyWidthPx / 2.0;
        SurfaceSegment? top = null;
        foreach (var s in surfaces)
        {
            if (s.Id != windowId || s.Y != window.Top) continue;
            if (top is not { } t || Distance(s, centre) < Distance(t, centre)) top = s;
        }
        if (top is { } edge)
        {
            var cx = Within(edge, centre, halfBody);
            list.Add(new PeekSpot(cx, edge.Y, edge.Id, PeekKind.TopEdge, FaceToward(cx, centre)));
        }

        foreach (var s in surfaces.Where(s => s.Id != windowId && s.Y >= window.Bottom && centre >= s.X0 && centre < s.X1).OrderBy(s => s.Y))
        {
            var cx = Within(s, centre, halfBody);
            list.Add(new PeekSpot(cx, s.Y, s.Id, PeekKind.Below, FaceToward(cx, centre)));
        }

        if (area is { } floor && floor.Bottom >= window.Bottom - 1)
        {
            var cx = Clamp(centre, floor.Left + halfBody, floor.Right - halfBody);
            list.Add(new PeekSpot(cx, floor.Bottom, null, PeekKind.Below, FaceToward(cx, centre)));
        }
        return list;
    }

    /// <summary>The work area holding the window's centre, else the one it overlaps most; null when it overlaps none.</summary>
    internal static PxRect? AreaFor(IReadOnlyList<PxRect> areas, PxRect window)
    {
        var c = window.Center;
        foreach (var a in areas) if (a.Contains(c)) return a;
        PxRect? best = null;
        long bestOverlap = 0;
        foreach (var a in areas)
        {
            long w = Math.Min(a.Right, window.Right) - Math.Max(a.Left, window.Left);
            long h = Math.Min(a.Bottom, window.Bottom) - Math.Max(a.Top, window.Top);
            if (w <= 0 || h <= 0 || w * h <= bestOverlap) continue;
            bestOverlap = w * h;
            best = a;
        }
        return best;
    }

    private static double Distance(SurfaceSegment s, double x) => x < s.X0 ? s.X0 - x : x >= s.X1 ? x - s.X1 : 0;

    /// <summary>x moved inside the segment so the whole body stands on it (the middle when the segment is narrower).</summary>
    private static double Within(SurfaceSegment s, double x, double halfBody) =>
        s.X1 - s.X0 <= 2 * halfBody ? (s.X0 + s.X1) / 2.0 : Clamp(x, s.X0 + halfBody, s.X1 - halfBody);

    private static int FaceToward(double from, double to) => Math.Abs(to - from) < 1 ? 0 : to < from ? -1 : 1;

    private static double Clamp(double v, double lo, double hi) => hi < lo ? (lo + hi) / 2 : Math.Clamp(v, lo, hi);
}

/// <summary>Which pet does a one-pet reaction (peek, reading nap): the one that has been resting the longest.</summary>
public static class WorkPetPicker
{
    /// <summary>Id of the candidate with the earliest resting start; null when none is resting. Ties go to the first listed.</summary>
    public static int? LongestResting(IEnumerable<(int Id, TimeSpan? RestingSince)> pets)
    {
        int? best = null;
        TimeSpan bestSince = TimeSpan.MaxValue;
        foreach (var (id, since) in pets)
        {
            if (since is not { } s || s >= bestSince) continue;
            best = id;
            bestSince = s;
        }
        return best;
    }
}
