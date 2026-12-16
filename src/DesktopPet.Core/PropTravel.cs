namespace DesktopPet.Core;

/// <summary>
/// 0.3.1: a pet called to the house or bowl on another monitor. In Whole desktop mode a pet never walks out of its work area,
/// and on the taskbar it cannot walk to a floor at another height, so it enters the prop's monitor at the edge facing where it
/// was and runs from there. Pure geometry, physical px.
/// </summary>
public static class PropTravel
{
    public const double SameFloorTolPx = 4;

    /// <summary>Where to put the pet's feet centre, or null when it can get to the prop by itself.</summary>
    public static (double Cx, double FeetY)? EntryPoint(WorldGeometry world, MovementMode mode, double petCx, double petFeetY,
        PropTarget prop, double bodyWidthPx, int sizePx)
    {
        if (AreaAt(world, petCx, petFeetY - sizePx / 2.0) is not { } from
            || AreaAt(world, prop.Cx, prop.FeetY - sizePx / 2.0) is not { } to || from == to) return null;
        // Side by side with floors in line: the taskbar pet just walks over.
        if (mode != MovementMode.FreeRoam && Math.Abs(from.Bottom - to.Bottom) <= SameFloorTolPx
            && (from.Right == to.Left || to.Right == from.Left)) return null;

        var half = bodyWidthPx / 2.0;
        var lo = to.Left + half;
        var hi = Math.Max(lo, to.Right - half);
        var x = Math.Clamp(petCx, lo, hi); // left or right neighbour: the near edge; above or below: straight across
        var feet = mode == MovementMode.FreeRoam ? Math.Clamp(prop.FeetY, to.Top + sizePx, to.Bottom) : to.Bottom;
        return (x, feet);
    }

    private static PxRect? AreaAt(WorldGeometry world, double x, double y)
    {
        var p = new PxPoint((int)Math.Floor(x), (int)Math.Floor(y));
        foreach (var a in world.WorkAreas)
            if (a.Contains(p)) return a;
        return null;
    }
}
