namespace DesktopPet.Core.Shell;

/// <summary>The pet's floor line and the horizontal span it may stand on.</summary>
public sealed record PetFloor(int FeetY, int MinX, int MaxX);

/// <summary>A chosen sit target on top of an icon. Only the name hash is carried (D-17).</summary>
public sealed record IconTarget(string NameHash, int CentreX, int TopY, int SizePx, int RisePx);

/// <summary>
/// Pure sit-target selection for icon play (D-11, D-17). Positions come from item-position style data
/// plus a fixed top inset; targets are sit targets only, never world surfaces. Never reads an icon name.
/// </summary>
public static class IconTargetPlanner
{
    /// <summary>
    /// Pixels from an icon cell's top to the visible icon top, before scaling. UNVERIFIED default
    /// (research T-14): not measured on a real desktop.
    /// </summary>
    public const int IconTopInsetPx = 4;

    /// <summary>Claude's discretion: the pet reaches the icon by a scripted hop, not a jump, so six pet heights.</summary>
    public const int MaxRiseInPetHeights = 6;

    private const long Bound = 1_000_000; // clamp for untrusted positions (T-07-26)

    public static IconTarget? Pick(
        DesktopSnapshot snap,
        PetFloor floor,
        IReadOnlyList<PxRect> occluders,
        int petSizePx,
        double scale,
        Random rng)
    {
        if (snap.IconsHidden || snap.Icons.Count == 0 || petSizePx <= 0) return null;

        var dupes = snap.Icons.GroupBy(i => i.NameHash).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        long maxRise = (long)MaxRiseInPetHeights * petSizePx;
        long minX = (long)floor.MinX + petSizePx / 2;
        long maxX = (long)floor.MaxX - petSizePx / 2;
        int inset = (int)Math.Round(IconTopInsetPx * scale);

        var candidates = new List<IconTarget>();
        foreach (var icon in snap.Icons)
        {
            if (!icon.IsFileSystem || dupes.Contains(icon.NameHash)) continue;
            long x = Math.Clamp((long)icon.X, -Bound, Bound);
            long y = Math.Clamp((long)icon.Y, -Bound, Bound);
            long cx = x + snap.SpacingX / 2;
            long top = y + inset;
            long rise = (long)floor.FeetY - top;
            if (rise <= 0 || rise > maxRise) continue;
            if (cx < minX || cx > maxX) continue;
            var p = new PxPoint((int)cx, (int)top);
            bool covered = false;
            foreach (var o in occluders)
            {
                if (o.Contains(p)) { covered = true; break; }
            }
            if (covered) continue;
            candidates.Add(new IconTarget(icon.NameHash, (int)cx, (int)top, snap.IconSizePx, (int)rise));
        }

        return candidates.Count == 0 ? null : candidates[rng.Next(candidates.Count)];
    }
}
