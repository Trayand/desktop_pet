using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PropClaimTests
{
    internal static PetSnapshot S(int id, double hunger = 70, bool visible = true, bool held = false,
        bool asleep = false, bool tired = false, bool chasing = false, double x = 0, double y = 0) =>
        new(id, x, y, hunger, visible, held, asleep, tired, chasing);

    [Fact]
    public void Bowl_goes_to_hungriest_low_level_and_lowest_id_on_ties_and_is_sticky()
    {
        var c = new PropClaims();
        var pets = new[] { S(0, 40), S(1, 20), S(2, 20) };
        c.ClaimBowl(pets).ShouldBe(1);
        // claimant stays even if another pet gets hungrier
        c.ClaimBowl(new[] { S(0, 5), S(1, 20), S(2, 20) }).ShouldBe(1);
        c.BowlClaimant.ShouldBe(1);
    }

    [Fact]
    public void Release_frees_bowl_and_ineligible_pets_never_hold_it()
    {
        var c = new PropClaims();
        var pets = new[] { S(0, 40), S(1, 20), S(2, 20) };
        c.ClaimBowl(pets);
        c.Release(1);
        c.BowlClaimant.ShouldBeNull();
        c.ClaimBowl(pets).ShouldBe(1);
        c.Release(1);
        c.ClaimBowl(new[] { S(0, 40), S(1, 1, visible: false), S(2, 2, held: true), S(3, 3, asleep: true), S(4, double.NaN) }).ShouldBe(0);
    }

    [Fact]
    public void ReleaseHidden_drops_a_claimant_that_became_hidden_held_asleep_or_gone()
    {
        var c = new PropClaims();
        c.ClaimBowl(new[] { S(0, 40), S(1, 20) }).ShouldBe(1);
        c.ReleaseHidden(new[] { S(0, 40), S(1, 20, visible: false) });
        c.BowlClaimant.ShouldBeNull();
        c.ClaimBowl(new[] { S(0, 40), S(1, 20) });
        c.ReleaseHidden(new[] { S(0, 40) });
        c.BowlClaimant.ShouldBeNull();
        c.ClaimBowl(new[] { S(0, 40), S(1, 20) });
        c.ReleaseHidden(new[] { S(0, 40), S(1, 20, asleep: true) });
        c.BowlClaimant.ShouldBeNull();
    }

    [Fact]
    public void House_goes_to_lowest_id_tired_pet_and_second_tired_pet_gets_no_claim()
    {
        var c = new PropClaims();
        var pets = new[] { S(0), S(1, tired: true), S(2, tired: true) };
        c.ClaimHouse(pets).ShouldBe(1);
        c.TryClaimHouse(pets, 1).ShouldBeTrue();
        c.TryClaimHouse(pets, 2).ShouldBeFalse();
        // occupant asleep inside keeps the house
        c.ClaimHouse(new[] { S(0), S(1, tired: true, asleep: true), S(2, tired: true) }).ShouldBe(1);
        c.Release(1);
        c.HouseOccupant.ShouldBeNull();
        c.TryClaimHouse(pets, 2).ShouldBeFalse(); // 1 is lowest id and tired again
        c.Release(1);
        c.ClaimHouse(new[] { S(0), S(2, tired: true) }).ShouldBe(2);
    }

    [Fact]
    public void House_ignores_untired_hidden_and_held_pets_and_ReleaseHidden_frees_it()
    {
        var c = new PropClaims();
        c.ClaimHouse(new[] { S(0), S(1, tired: true, visible: false), S(2, tired: true, held: true) }).ShouldBeNull();
        c.ClaimHouse(new[] { S(3, tired: true) }).ShouldBe(3);
        c.ReleaseHidden(new[] { S(3, tired: true, visible: false) });
        c.HouseOccupant.ShouldBeNull();
    }
}
