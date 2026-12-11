namespace DesktopPet.Core.Multi;

/// <summary>
/// Shared bowl and house claims (D-02, D-03, D-24), keyed by integer pet id so removing a pet is one Release call.
/// The bowl goes to the hungriest eligible pet; Hunger is a need LEVEL where LOW means hungry (Needs.cs,
/// NeedsThresholds.Hungry = 40), so the lowest Hunger wins and ties go to the lowest id. The house has a single
/// occupant; other tired pets get no claim and the caller naps them in place, so nothing ever waits.
/// </summary>
public sealed class PropClaims
{
    public int? BowlClaimant { get; private set; }
    public int? HouseOccupant { get; private set; }

    public bool HoldsBowl(int id) => BowlClaimant == id;
    public bool HoldsHouse(int id) => HouseOccupant == id;

    /// <summary>"Pets play together": a second hungry pet eating beside the claimant (see <see cref="BowlShare"/>); null when none.</summary>
    public int? BowlPartner { get; private set; }

    /// <summary>True when <paramref name="id"/> eats beside the claimant (it is given the food target too).</summary>
    public bool SharesBowl(int id) => BowlPartner == id && BowlClaimant is not null;

    /// <summary>Sets (or clears) the bowl partner; the claimant itself is never its own partner.</summary>
    public void SetBowlPartner(int? id) => BowlPartner = id is { } p && p != BowlClaimant ? p : null;

    /// <summary>Keeps the current eligible claimant, else picks the hungriest eligible pet (lowest id on ties).</summary>
    public int? ClaimBowl(IReadOnlyList<PetSnapshot> pets)
    {
        if (BowlClaimant is { } cur && Find(pets, cur) is { Eligible: true }) return cur;
        BowlClaimant = null;
        PetSnapshot? best = null;
        foreach (var p in pets)
        {
            if (!p.Eligible) continue;
            if (best is null || p.Hunger < best.Value.Hunger
                || (p.Hunger == best.Value.Hunger && p.Id < best.Value.Id)) best = p;
        }
        BowlClaimant = best?.Id;
        if (BowlPartner == BowlClaimant) BowlPartner = null; // a partner that became the claimant is no longer a partner
        return BowlClaimant;
    }

    /// <summary>Keeps the current occupant while it stays visible and not held (it may be asleep inside), else the lowest-id tired eligible pet.</summary>
    public int? ClaimHouse(IReadOnlyList<PetSnapshot> pets)
    {
        if (HouseOccupant is { } cur && Find(pets, cur) is { Visible: true, Held: false } o && o.Finite) return cur;
        HouseOccupant = null;
        int? best = null;
        foreach (var p in pets)
            if (p.Tired && p.Eligible && (best is null || p.Id < best)) best = p.Id;
        HouseOccupant = best;
        return HouseOccupant;
    }

    /// <summary>True when <paramref name="id"/> holds the house after this call; false means the caller uses NapInPlace.</summary>
    public bool TryClaimHouse(IReadOnlyList<PetSnapshot> pets, int id) => ClaimHouse(pets) == id;

    /// <summary>Frees every claim held by the pet (hide, removal, eaten).</summary>
    public void Release(int id)
    {
        if (BowlClaimant == id) BowlClaimant = null;
        if (BowlPartner == id) BowlPartner = null;
        if (HouseOccupant == id) HouseOccupant = null;
    }

    /// <summary>Releases claims whose holder is gone, hidden, held or (bowl only) asleep.</summary>
    public void ReleaseHidden(IReadOnlyList<PetSnapshot> pets)
    {
        if (BowlClaimant is { } b && Find(pets, b) is not { Eligible: true }) BowlClaimant = null;
        if (BowlPartner is { } s && Find(pets, s) is not { Eligible: true }) BowlPartner = null;
        if (HouseOccupant is { } h && !(Find(pets, h) is { Visible: true, Held: false } o && o.Finite)) HouseOccupant = null;
    }

    private static PetSnapshot? Find(IReadOnlyList<PetSnapshot> pets, int id)
    {
        foreach (var p in pets) if (p.Id == id) return p;
        return null;
    }
}

/// <summary>
/// Read-only per-pet facts the coordinator hands to the pure multi-pet rules. Hunger is a need LEVEL (Needs.cs):
/// a LOW value means hungry (NeedsThresholds.Hungry is 40). Non-finite coordinates or hunger make a pet ineligible.
/// </summary>
public readonly record struct PetSnapshot(
    int Id, double X, double Y, double Hunger,
    bool Visible, bool Held, bool Asleep, bool Tired, bool Chasing = false)
{
    internal bool Finite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Hunger);

    /// <summary>Visible, not held, not asleep, finite values.</summary>
    internal bool Eligible => Visible && !Held && !Asleep && Finite;
}
