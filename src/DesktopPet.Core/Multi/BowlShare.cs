namespace DesktopPet.Core.Multi;

/// <summary>
/// "Pets play together" bowl sharing: a second hungry pet eats beside the bowl claimant instead of waiting. Pure. The claimant
/// itself is still chosen by <see cref="PropClaims.ClaimBowl"/> (hungriest first, unchanged); this only names a partner.
/// The goose eats first: while a goose holds the bowl and has not started eating, nobody joins it; a hungry goose waiting
/// beside another claimant is the preferred partner. Skin packs (Other) are neutral.
/// </summary>
public static class BowlShare
{
    /// <summary>
    /// The partner for <paramref name="claimant"/>, or null. Candidates: eligible (visible, not held, not asleep), hungry
    /// (Hunger below <see cref="NeedsThresholds.Hungry"/>) and not the claimant. The current partner is kept while it stays a
    /// candidate; otherwise a goose first, then the hungriest, then the lowest id.
    /// </summary>
    public static int? PickPartner(
        IReadOnlyList<PetSnapshot> pets, int? claimant, Func<int, HouseGuest> speciesOf, bool claimantEating, int? current)
    {
        if (claimant is not { } c || pets is null || speciesOf is null) return null;
        if (speciesOf(c) == HouseGuest.Goose && !claimantEating) return null; // the goose eats first
        PetSnapshot? best = null;
        var bestGoose = false;
        foreach (var p in pets)
        {
            if (!Candidate(p, c)) continue;
            if (current == p.Id) return p.Id;
            var goose = speciesOf(p.Id) == HouseGuest.Goose;
            if (best is not { } b
                || (goose && !bestGoose)
                || (goose == bestGoose && (p.Hunger < b.Hunger || (p.Hunger == b.Hunger && p.Id < b.Id))))
            {
                best = p;
                bestGoose = goose;
            }
        }
        return best?.Id;
    }

    private static bool Candidate(PetSnapshot p, int claimant) =>
        p.Id != claimant && p.Eligible && p.Hunger < NeedsThresholds.Hungry;

    /// <summary>
    /// Where the partner aims so the two stand side by side: the bowl target moved about one body width toward the partner's
    /// side of the claimant (the agent then stops at its usual eating distance from that point).
    /// </summary>
    public static PropTarget PartnerTarget(PropTarget bowl, double partnerX, double claimantX, double bodyWidthPx)
    {
        var side = partnerX >= claimantX ? 1 : -1;
        var shift = double.IsFinite(bodyWidthPx) && bodyWidthPx > 0 ? bodyWidthPx * 0.9 : 0;
        return bowl with { Cx = bowl.Cx + side * shift };
    }
}
