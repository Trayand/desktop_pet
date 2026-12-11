namespace DesktopPet.Core.Multi;

/// <summary>
/// Picks at most one (chaser, target) pet pair for the pet-to-pet chase (D-10). Play is the chase plus a rest at
/// the target: no collision, push, stack, speech or food trading exists. Pairs never include a pet that is chasing
/// the real cursor (D-34) and reuse the cursor-chase cooldown.
/// </summary>
public static class ChasePairPlanner
{
    public const int PlayRestSeconds = 6;

    public static (int Chaser, int Target)? Pick(
        IReadOnlyList<PetSnapshot> pets, bool chaseEnabled, TimeSpan now, TimeSpan? lastPairStart)
    {
        if (!chaseEnabled) return null;
        if (lastPairStart is { } last && now - last < TimeSpan.FromSeconds(CursorFollow.ChaseCooldownSeconds)) return null;
        PetSnapshot? chaser = null;
        int eligible = 0;
        foreach (var p in pets)
        {
            if (!Ok(p)) continue;
            eligible++;
            if (chaser is null || p.Id < chaser.Value.Id) chaser = p;
        }
        if (eligible < 2 || chaser is null) return null;
        var c = chaser.Value;
        PetSnapshot? target = null;
        double bestD = double.MaxValue;
        foreach (var p in pets)
        {
            if (!Ok(p) || p.Id == c.Id) continue;
            double d = (p.X - c.X) * (p.X - c.X) + (p.Y - c.Y) * (p.Y - c.Y);
            if (d < bestD || (d == bestD && target is { } t && p.Id < t.Id)) { bestD = d; target = p; }
        }
        return target is { } tg ? (c.Id, tg.Id) : null;
    }

    private static bool Ok(PetSnapshot p) => p.Eligible && !p.Chasing;

    /// <summary>Ground-only chase target for the pair partner (no climbing). The partner's body-centre Y is passed only in
    /// the whole-desktop mode, where the chase is 2D; the platformer ignores Y on a level target.</summary>
    public static CursorTarget TargetFor(double targetX, double? targetY = null) => new(targetX, true, targetY);

    /// <summary>True within the same stop-short distance PetAgent uses for the cursor chase.</summary>
    public static bool Arrived(double chaserX, double targetX, double scale)
    {
        if (!double.IsFinite(chaserX) || !double.IsFinite(targetX)) return false;
        double s = double.IsFinite(scale) && scale > 0 ? scale : 1.0;
        return Math.Abs(targetX - chaserX) <= CursorFollow.StopShortArt * s;
    }

    /// <summary>Whole-desktop mode: the same stop-short distance, measured in 2D between the two body centres.</summary>
    public static bool ArrivedFree(double chaserX, double chaserY, double targetX, double targetY, double scale)
    {
        if (!double.IsFinite(chaserX) || !double.IsFinite(chaserY) || !double.IsFinite(targetX) || !double.IsFinite(targetY)) return false;
        double s = double.IsFinite(scale) && scale > 0 ? scale : 1.0;
        double dx = targetX - chaserX, dy = targetY - chaserY;
        return Math.Sqrt(dx * dx + dy * dy) <= CursorFollow.StopShortArt * s;
    }
}
