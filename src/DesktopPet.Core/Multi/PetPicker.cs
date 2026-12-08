namespace DesktopPet.Core.Multi;

/// <summary>Chooses the speaking pet and the prank actor (D-12, D-13): the visible, non-held pet nearest a point, lowest id (pet 0) on ties.</summary>
public static class PetPicker
{
    public static int? Speaker(IReadOnlyList<PetSnapshot> pets, double targetX, double targetY) => Nearest(pets, targetX, targetY);

    public static int? PrankActor(IReadOnlyList<PetSnapshot> pets, double targetX, double targetY) => Nearest(pets, targetX, targetY);

    private static int? Nearest(IReadOnlyList<PetSnapshot> pets, double tx, double ty)
    {
        bool targetOk = double.IsFinite(tx) && double.IsFinite(ty);
        int? best = null;
        double bestD = double.MaxValue;
        foreach (var p in pets)
        {
            if (!p.Visible || p.Held || !double.IsFinite(p.X) || !double.IsFinite(p.Y)) continue;
            double d = targetOk ? (p.X - tx) * (p.X - tx) + (p.Y - ty) * (p.Y - ty) : 0;
            if (best is null || d < bestD || (d == bestD && p.Id < best)) { best = p.Id; bestD = d; }
        }
        return best;
    }
}
