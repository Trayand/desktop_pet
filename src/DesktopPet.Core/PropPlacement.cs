namespace DesktopPet.Core;

public enum PropKind { House, Bowl }

/// <summary>Where a prop rests: feet centre plus the window-top id, or null for a work-area floor.</summary>
public readonly record struct PropSupport(double Cx, double FeetY, long? SurfaceId);

/// <summary>
/// D-11: pure prop placement. Props rest on a work-area floor or a window top (drop target only, never ridden).
/// The taskbar is rejected only because every result is validated against the work-area union.
/// </summary>
public static class PropPlacement
{
    public const int FirstRunHouseOffsetArt = -140;
    public const int FirstRunBowlOffsetArt = 110;
    public const int SnapTolerancePx = 6;

    public static PropSupport Snap(WorldGeometry world, double cx, double feetY, int bodyWidthPx, int sizePx)
    {
        PropSupport? best = null;

        var surf = world.SurfaceFloorBelow(cx, feetY, SnapTolerancePx);
        if (surf is { } sf && world.CoversBody(cx, sf.Y, bodyWidthPx, sizePx))
            best = new PropSupport(cx, sf.Y, sf.Id);

        var floor = world.FloorBelow(cx, feetY, SnapTolerancePx);
        if (floor is { } fy && world.CoversBody(cx, fy, bodyWidthPx, sizePx)
            && (best is null || fy < best.Value.FeetY))
            best = new PropSupport(cx, fy, null);

        if (best is { } b) return b;

        var (nx, ny) = world.NearestValidPlacement(cx, feetY, bodyWidthPx, sizePx);
        var again = world.FloorBelow(nx, ny, SnapTolerancePx);
        if (again is { } ay && world.CoversBody(nx, ay, bodyWidthPx, sizePx))
            return new PropSupport(nx, ay, null);
        return new PropSupport(nx, ny, null);
    }

    public static PropSupport FirstRun(PropKind kind, WorldGeometry world, double petCx, double petFeetY,
        double scale, int bodyWidthPx, int sizePx)
    {
        var off = kind == PropKind.House ? FirstRunHouseOffsetArt : FirstRunBowlOffsetArt;
        return Snap(world, petCx + off * scale, petFeetY, bodyWidthPx, sizePx);
    }

    public static bool IsOrphaned(WorldGeometry world, PropSupport s)
    {
        if (s.SurfaceId is not { } id) return false;
        var xi = (int)Math.Floor(s.Cx);
        foreach (var seg in world.Surfaces)
            if (seg.Id == id && xi >= seg.X0 && xi < seg.X1 && Math.Abs(seg.Y - s.FeetY) <= SnapTolerancePx)
                return false;
        return true;
    }

    public static PropSupport GlideTarget(WorldGeometry world, PropSupport s, int bodyWidthPx, int sizePx)
    {
        if (!IsOrphaned(world, s)) return s;
        var floor = world.FloorBelow(s.Cx, s.FeetY, SnapTolerancePx);
        if (floor is { } fy && world.CoversBody(s.Cx, fy, bodyWidthPx, sizePx))
            return new PropSupport(s.Cx, fy, null);
        var (nx, ny) = world.NearestValidPlacement(s.Cx, s.FeetY, bodyWidthPx, sizePx);
        return new PropSupport(nx, ny, null);
    }
}
