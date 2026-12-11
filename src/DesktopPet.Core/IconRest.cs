using DesktopPet.Core.Shell;

namespace DesktopPet.Core;

/// <summary>A desktop icon a whole-desktop pet can rest on: the icon's name hash and where the pet's feet go (centre x, feet y).</summary>
public readonly record struct IconRestSpot(string Key, double Cx, double FeetY);

/// <summary>
/// "Rest on an icon" for the whole-desktop mode (<see cref="MovementMode.FreeRoam"/>): now and then a wander ends on a visible
/// desktop icon instead of a random spot, and the pet rests there. Read-only and pure: positions come from the icon snapshot the
/// read-only shell reader already takes; nothing here can move, select or open an icon. Not a prank.
/// </summary>
public static class IconRest
{
    /// <summary>Share of wanders (walks, not runs) that head for an icon when one is in reach.</summary>
    public const double DefaultChance = 0.3;

    /// <summary>Icons farther than this (art px) from the pet are not picked: the pet visits nearby icons.</summary>
    public const double MaxDistanceArt = 700;

    /// <summary>How often the controller may re-read the icon layout for resting (it reads only when a pet asks).</summary>
    public static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Rest spots from an icon snapshot: the pet's feet at the middle of the icon picture, centred on the icon cell, so it sits on
    /// the icon. None when icons are hidden. Icons sharing a name hash are skipped (two pets could not tell them apart).
    /// </summary>
    public static IReadOnlyList<IconRestSpot> FromSnapshot(DesktopSnapshot? snap, double scale)
    {
        if (snap is null || snap.IconsHidden || snap.Icons.Count == 0 || !double.IsFinite(scale) || scale <= 0)
            return Array.Empty<IconRestSpot>();
        var inset = IconTargetPlanner.IconTopInsetPx * scale;
        var picture = snap.IconSizePx > 0 ? snap.IconSizePx : 32 * scale;
        var seen = new HashSet<string>();
        var dupes = new HashSet<string>();
        foreach (var i in snap.Icons)
            if (!seen.Add(i.NameHash)) dupes.Add(i.NameHash);
        var list = new List<IconRestSpot>(snap.Icons.Count);
        foreach (var i in snap.Icons)
        {
            if (dupes.Contains(i.NameHash)) continue;
            var cx = i.X + (snap.SpacingX > 0 ? snap.SpacingX / 2.0 : picture / 2.0);
            list.Add(new IconRestSpot(i.NameHash, cx, i.Y + inset + picture / 2.0));
        }
        return list;
    }

    /// <summary>The spots no other pet is heading for or resting on.</summary>
    public static IReadOnlyList<IconRestSpot> Unclaimed(IReadOnlyList<IconRestSpot> spots, IEnumerable<string?> claimedByOthers)
    {
        var taken = new HashSet<string>();
        foreach (var k in claimedByOthers)
            if (k is not null) taken.Add(k);
        if (taken.Count == 0) return spots;
        return spots.Where(s => !taken.Contains(s.Key)).ToList();
    }

    /// <summary>
    /// A random reachable icon for the pet: on the same work area, with the whole sprite inside it when resting there (an icon
    /// near the taskbar or a screen edge that the pet would overhang is skipped), at least <see cref="FreeRoam.MinWanderArt"/>
    /// away (not the one it sits on) and at most <see cref="MaxDistanceArt"/>. Null when none qualifies.
    /// </summary>
    public static IconRestSpot? Pick(IReadOnlyList<IconRestSpot> spots, WorldGeometry world, double cx, double feetY, int sizePx,
        double scale, Random rng)
    {
        if (spots.Count == 0 || !double.IsFinite(cx) || !double.IsFinite(feetY) || !double.IsFinite(scale) || scale <= 0) return null;
        if (FreeRoam.AreaFor(world, cx, feetY, sizePx) is not { } area) return null;
        var bounds = FreeRoam.BoundsIn(area, sizePx);
        var min = FreeRoam.MinWanderArt * scale;
        var max = MaxDistanceArt * scale;
        var candidates = new List<IconRestSpot>();
        foreach (var s in spots)
        {
            if (!double.IsFinite(s.Cx) || !double.IsFinite(s.FeetY) || !bounds.Contains(s.Cx, s.FeetY)) continue;
            if (FreeRoam.AreaFor(world, s.Cx, s.FeetY, sizePx) != area) continue;
            var dx = s.Cx - cx;
            var dy = s.FeetY - feetY;
            var d = Math.Sqrt(dx * dx + dy * dy);
            if (d < min || d > max) continue;
            candidates.Add(s);
        }
        return candidates.Count == 0 ? null : candidates[rng.Next(candidates.Count)];
    }
}
