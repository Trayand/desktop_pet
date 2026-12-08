namespace DesktopPet.Core.Shell;

public enum WriteCheck { Ok, AmbiguousHash, MissingIcon, NotFileSystem, OffScreen, Covered, Occupied }

/// <summary>
/// Pure checks deciding whether an icon prank may run (PRANK-04) and whether a destination is safe (research 6.1).
/// Fail-closed (D-17): FWF_SNAPTOGRID cannot be relied on, so an unreadable value, a true value, or an
/// all-icons-on-one-grid heuristic all count as Align-to-grid on. The user's Auto-arrange / Align-to-grid
/// settings are never changed by the app; this type has no way to write to the shell.
/// </summary>
public static class ShellPreconditions
{
    /// <summary>Below this many icons the grid heuristic cannot decide and fails closed.</summary>
    public const int MinIconsForGridDecision = 3;

    public static IconShellState Evaluate(ShellHealthState health, DesktopSnapshot? snapshot)
    {
        if (health != ShellHealthState.Healthy || snapshot is null) return IconShellState.NotReady;
        if (snapshot.IconsHidden) return IconShellState.IconsHidden;
        if (snapshot.AutoArrange) return IconShellState.AutoArrangeOn;
        if (snapshot.SnapToGrid is null or true || LooksAlignedToGrid(snapshot)) return IconShellState.AlignToGridOn;
        return IconShellState.Ready;
    }

    public static bool LooksAlignedToGrid(DesktopSnapshot s)
    {
        var icons = s.Icons;
        if (icons.Count < MinIconsForGridDecision) return true;
        if (s.DefaultSpacingX <= 0 || s.DefaultSpacingY <= 0) return true;

        var rx = Mod(icons[0].X, s.DefaultSpacingX);
        var ry = Mod(icons[0].Y, s.DefaultSpacingY);
        for (var i = 1; i < icons.Count; i++)
        {
            if (Mod(icons[i].X, s.DefaultSpacingX) != rx) return false;
            if (Mod(icons[i].Y, s.DefaultSpacingY) != ry) return false;
        }

        return true;
    }

    public static WriteCheck CanPlace(
        DesktopSnapshot s, string nameHash, PxPoint dest,
        IReadOnlyList<PxRect> workAreas, IReadOnlyList<PxRect> occluders, int iconSizePx)
    {
        IconSnapshot? mover = null;
        var matches = 0;
        foreach (var icon in s.Icons)
        {
            if (!string.Equals(icon.NameHash, nameHash, StringComparison.Ordinal)) continue;
            matches++;
            mover = icon;
        }

        if (matches > 1) return WriteCheck.AmbiguousHash;
        if (mover is null) return WriteCheck.MissingIcon;
        if (!mover.IsFileSystem) return WriteCheck.NotFileSystem;

        long size = Math.Max(iconSizePx, 1);
        long dl = dest.X, dt = dest.Y, dr = dl + size, db = dt + size;

        var inside = false;
        foreach (var w in workAreas)
        {
            if (dl >= w.Left && dt >= w.Top && dr <= w.Right && db <= w.Bottom) { inside = true; break; }
        }

        if (!inside) return WriteCheck.OffScreen;

        var cx = dl + size / 2;
        var cy = dt + size / 2;
        foreach (var o in occluders)
        {
            if (cx >= o.Left && cx < o.Right && cy >= o.Top && cy < o.Bottom) return WriteCheck.Covered;
        }

        var half = Math.Max(size / 2, 1);
        foreach (var icon in s.Icons)
        {
            if (ReferenceEquals(icon, mover)) continue;
            if (Math.Abs((long)icon.X - dest.X) < half && Math.Abs((long)icon.Y - dest.Y) < half)
                return WriteCheck.Occupied;
        }

        return WriteCheck.Ok;
    }

    private static long Mod(int value, int m) => ((value % (long)m) + m) % m;
}
