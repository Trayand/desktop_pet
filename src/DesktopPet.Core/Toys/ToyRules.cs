namespace DesktopPet.Core.Toys;

/// <summary>A pet as the toy pickers see it.</summary>
public readonly record struct ToyPetInfo(int Id, double Cx, double FeetY, int BodyWidthPx, bool FacingLeft, double Hunger, bool Usable,
    bool HasTreatComing = false);

/// <summary>Toys (0.3.0): small pure choices: where a new ball appears and which pet a treat drops above.</summary>
public static class ToyRules
{
    /// <summary>
    /// The pet the ball appears next to: the first usable pet (lowest id), else the first pet at all. Null with no pets.
    /// </summary>
    public static ToyPetInfo? BallPet(IReadOnlyList<ToyPetInfo> pets)
    {
        ToyPetInfo? any = null;
        foreach (var p in pets.OrderBy(p => p.Id))
        {
            if (p.Usable) return p;
            any ??= p;
        }
        return any;
    }

    /// <summary>
    /// Feet point of a new ball: just in front of the pet (the way it faces), or behind it when there is no room in front,
    /// at the pet's feet line, kept inside the pet's work area.
    /// </summary>
    public static (double Cx, double FeetY) BallSpawn(ToyPetInfo pet, PxRect area, int ballPx)
    {
        var gap = pet.BodyWidthPx / 2.0 + ballPx;
        var dir = pet.FacingLeft ? -1 : 1;
        var x = pet.Cx + dir * gap;
        var lo = area.Left + ballPx / 2.0;
        var hi = area.Right - ballPx / 2.0;
        if (x < lo || x > hi) x = pet.Cx - dir * gap;
        x = hi < lo ? (area.Left + area.Right) / 2.0 : Math.Clamp(x, lo, hi);
        var feet = Math.Clamp(pet.FeetY, area.Top + ballPx, Math.Max(area.Top + ballPx, area.Bottom));
        return (x, feet);
    }

    /// <summary>
    /// The pet a treat drops above: a usable pet without a treat already coming, the hungriest first (lowest hunger level),
    /// lowest id on ties. Null when none can catch one now (the treat is not given and not counted).
    /// </summary>
    public static int? TreatPet(IReadOnlyList<ToyPetInfo> pets)
    {
        ToyPetInfo? best = null;
        foreach (var p in pets)
        {
            if (!p.Usable || p.HasTreatComing) continue;
            if (best is not { } b || p.Hunger < b.Hunger || (p.Hunger == b.Hunger && p.Id < b.Id)) best = p;
        }
        return best?.Id;
    }
}
