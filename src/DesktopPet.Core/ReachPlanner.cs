namespace DesktopPet.Core;

/// <summary>Planned hop: walk ApproachPx (physical px) in Direction, then jump onto SurfaceId.</summary>
public readonly record struct ReachTarget(int Direction, double ApproachPx, long SurfaceId);

/// <summary>
/// D-15: pure choice of a visible window top the pet can hop onto. Everything is in physical px.
/// No clocks, no randomness, no allocation beyond the result.
/// </summary>
public static class ReachPlanner
{
    public const double MinRisePx = 8, HeightMargin = 0.85, MaxApproachArt = 300, InsetExtraPx = 4;
    private const int MaxScan = 512;

    public static ReachTarget? Pick(IReadOnlyList<SurfaceSegment>? surfaces, double cx, double feetY, long? currentSurfaceId,
        double bodyWidthPx, double scale, PetSimulation sim)
    {
        if (surfaces is null || surfaces.Count == 0) return null;
        if (!double.IsFinite(cx) || !double.IsFinite(feetY) || !double.IsFinite(bodyWidthPx)
            || !double.IsFinite(scale) || scale <= 0) return null;

        var maxRise = HeightMargin * sim.JumpHeightPx;
        var minRise = MinRisePx * scale;
        var inset = bodyWidthPx / 2.0 + InsetExtraPx * scale;
        var maxApproach = MaxApproachArt * scale;

        ReachTarget? best = null;
        var bestY = 0;
        var n = Math.Min(surfaces.Count, MaxScan);
        for (var i = 0; i < n; i++)
        {
            var s = surfaces[i];
            if (currentSurfaceId is long cur && s.Id == cur) continue;
            var rise = feetY - s.Y;
            if (!(rise >= minRise && rise <= maxRise)) continue;

            double lo = s.X0 + inset, hi = s.X1 - 1 - inset;
            if (lo > hi) continue;
            if (cx >= lo && cx <= hi) continue;

            var dir = cx < lo ? 1 : -1;
            var landX = dir > 0 ? lo : hi;
            if (sim.JumpTravelPx(rise) is not double travel) continue;
            var takeoffX = landX - dir * travel;
            var approach = Math.Max(0, dir * (takeoffX - cx));
            if (approach > maxApproach) continue;
            if (approach == 0)
            {
                var landing = cx + dir * travel;
                if (dir > 0 ? landing > hi : landing < lo) continue;
            }

            if (best is null || approach < best.Value.ApproachPx
                || (approach == best.Value.ApproachPx && s.Y > bestY))
            {
                best = new ReachTarget(dir, approach, s.Id);
                bestY = s.Y;
            }
        }
        return best;
    }
}
