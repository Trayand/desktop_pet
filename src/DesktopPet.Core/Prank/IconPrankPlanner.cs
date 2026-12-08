using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Prank;

/// <summary>One planned icon teleport: identified by name hash only (D-17).</summary>
public sealed record PlannedMove(string NameHash, PxPoint From, PxPoint To);

/// <summary>
/// Chooses which icons to nudge and where (D-01, D-03). Pure: reads only the snapshot handed in,
/// never touches a shell port. At most <see cref="MaxIconsAtOnce"/> moves, each 1 to 3 grid cells away.
/// </summary>
public static class IconPrankPlanner
{
    public const int MaxIconsAtOnce = 2;
    private const int MaxCells = 3;
    private const int AttemptsPerIcon = 24;
    private const int MaxCandidatesTried = 40;

    public static IReadOnlyList<PlannedMove> Plan(
        DesktopSnapshot snap, IReadOnlyList<PxRect> workAreas, IReadOnlyList<PxRect> occluders, Random rng)
    {
        var result = new List<PlannedMove>();
        if (snap.IconsHidden || snap.Icons.Count == 0) return result;
        if (snap.DefaultSpacingX <= 0 || snap.DefaultSpacingY <= 0) return result;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var i in snap.Icons) counts[i.NameHash] = counts.TryGetValue(i.NameHash, out var c) ? c + 1 : 1;

        var candidates = snap.Icons.Where(i => i.IsFileSystem && counts[i.NameHash] == 1).ToList();
        // Fisher-Yates with the injected Random keeps the choice deterministic per seed.
        for (var k = candidates.Count - 1; k > 0; k--)
        {
            var j = rng.Next(k + 1);
            (candidates[k], candidates[j]) = (candidates[j], candidates[k]);
        }

        var half = Math.Max(snap.IconSizePx / 2, 1);
        var tried = 0;
        foreach (var icon in candidates)
        {
            if (result.Count >= MaxIconsAtOnce || tried++ >= MaxCandidatesTried) break;
            var source = new PxPoint(icon.X, icon.Y);
            for (var a = 0; a < AttemptsPerIcon; a++)
            {
                var dx = rng.Next(-MaxCells, MaxCells + 1);
                var dy = rng.Next(-MaxCells, MaxCells + 1);
                if (dx == 0 && dy == 0) continue;
                var dest = new PxPoint(icon.X + dx * snap.DefaultSpacingX, icon.Y + dy * snap.DefaultSpacingY);
                if (ShellPreconditions.CanPlace(snap, icon.NameHash, dest, workAreas, occluders, snap.IconSizePx) != WriteCheck.Ok)
                    continue;
                if (Conflicts(result, dest, source, half)) continue;
                result.Add(new PlannedMove(icon.NameHash, source, dest));
                break;
            }
        }

        return result;
    }

    private static bool Conflicts(List<PlannedMove> existing, PxPoint dest, PxPoint source, int half)
    {
        foreach (var m in existing)
        {
            if (Close(m.To, dest, half)) return true;      // same destination
            if (Close(m.From, dest, half)) return true;    // would swap into the other's source
            if (Close(m.To, source, half)) return true;    // other lands where this one starts
        }

        return false;
    }

    private static bool Close(PxPoint a, PxPoint b, int half) =>
        Math.Abs((long)a.X - b.X) < half && Math.Abs((long)a.Y - b.Y) < half;
}
