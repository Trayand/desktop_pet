using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Plan 11-10 (D-02, D-03, D-24): the shared bowl portion and the single-occupant house are wired through PropClaims.</summary>
public sealed class SharedPropsGuardTests
{
    private static string Controller() => PetSources.Controller();

    private static string AppFile(string name) =>
        File.ReadAllText(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App", name));

    private static string Body(string text, string signature)
    {
        var at = text.IndexOf(signature, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0, "missing " + signature);
        var open = text.IndexOf('{', at);
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text.Substring(open + 1, i - open - 1);
        }
        throw new InvalidOperationException("unbalanced braces after " + signature);
    }

    private static int Count(string text, string token)
    {
        var n = 0;
        for (var at = text.IndexOf(token, StringComparison.Ordinal); at >= 0; at = text.IndexOf(token, at + token.Length, StringComparison.Ordinal)) n++;
        return n;
    }

    // ---- Task 1: shared bowl food ----

    [Fact]
    public void One_shared_BowlFood_is_created_and_attached_in_the_pet_creation_path()
    {
        var u = Controller();
        Count(u, "new BowlFood(").ShouldBe(1);
        Count(u, "AttachSharedFood(").ShouldBe(1);
        var attach = u.IndexOf("AttachSharedBowl(needs)", StringComparison.Ordinal);
        var create = u.IndexOf("PetInstance.Create(", StringComparison.Ordinal);
        attach.ShouldBeGreaterThanOrEqualTo(0);
        attach.ShouldBeLessThan(create, "the shared portion is attached before the pet is created");
    }

    [Fact]
    public void Food_target_is_given_through_the_claim_result_only()
    {
        var text = AppFile("PetInstance.cs");
        Count(text, "_agent.SetFood(").ShouldBe(1);
        var at = text.IndexOf("_agent.SetFood(", StringComparison.Ordinal);
        var line = text.Substring(at, text.IndexOf('\n', at) - at);
        line.ShouldNotContain("_needs.HasFood");
        var before = text.Substring(Math.Max(0, at - 400), Math.Min(400, at));
        before.ShouldContain("HostHoldsBowl(this)");
        Count(Controller(), "SetFood(").ShouldBe(1);
    }

    [Fact]
    public void BuildState_reads_the_flat_bowl_fields_from_the_shared_object()
    {
        var body = Body(AppFile("PetController.cs"), "private PetStateFile BuildState(PxPoint pos)");
        body.ShouldContain("BowlHasFood = _bowl.HasFood");
        body.ShouldContain("BowlFoodPlacedUtc = _bowl.PlacedUtc");
        body.ShouldNotContain("_needs.HasFood");
        body.ShouldNotContain("FoodPlacedUtc?");
    }

    [Fact]
    public void Food_is_placed_only_on_the_shared_object()
    {
        var u = Controller();
        Count(u, "PlaceFood(").ShouldBe(0, "no per-pet PlaceFood call remains");
        Body(u, "public bool FeedFromTray()").ShouldContain("_bowl.Place(");
        Body(u, "private void OnBowlClicked()").ShouldContain("_bowl.Place(");
        Body(u, "private void OnBowlClicked()").ShouldContain("_bowl.HasFood");
        u.ShouldContain("public bool BowlHasFood => _bowl.HasFood;");
    }

    // ---- Task 2: single-occupant house and release rules ----

    [Fact]
    public void Home_target_is_given_only_to_the_house_occupant()
    {
        var text = AppFile("PetInstance.cs");
        Count(text, "_agent.SetHome(").ShouldBe(1);
        Count(Controller(), "SetHome(").ShouldBe(1);
        var at = text.IndexOf("_agent.SetHome(", StringComparison.Ordinal);
        var line = text.Substring(at, text.IndexOf('\n', at) - at);
        line.ShouldContain("homeTarget");
        text.Substring(Math.Max(0, at - 400), Math.Min(400, at)).ShouldContain("HostHoldsHouse(this)");
    }

    [Fact]
    public void Claims_are_released_on_hide_wake_and_eat()
    {
        var u = Controller();
        Body(u, "private void HandleAgentEvents(PetInstance p, TimeSpan now)").ShouldContain("_claims.Release(p.Id)");
        Body(u, "private void WakePet(PetInstance p, bool surprised)").ShouldContain("_claims.Release(p.Id)");
        Body(u, "internal void ReleaseClaimsOnHide(PetInstance p)").ShouldContain("_claims.Release(p.Id)");
        Body(AppFile("PetInstance.Presentation.cs"), "internal void EnterHidden(string label)").ShouldContain("ReleaseClaimsOnHide(this)");
    }

    [Fact]
    public void ReleaseClaimsFor_exists_for_pet_removal_and_releases_both_props()
    {
        var u = Controller();
        var body = Body(u, "internal void ReleaseClaimsFor(int id)");
        body.ShouldContain("_claims.Release(id)");
        body.ShouldContain("SyncHouseLight()");
        Count(u, "_claims.Release(").ShouldBe(4, "eat, wake, hide, removal");
    }

    [Fact]
    public void House_light_is_driven_by_the_occupant_at_one_call_site()
    {
        var u = Controller();
        Count(u, "SetHouseOccupied(").ShouldBe(1);
        var body = Body(u, "private void SyncHouseLight()");
        body.ShouldContain("SetHouseOccupied(");
        body.ShouldContain("_claims.HouseOccupant");
        Body(u, "private void UpdateClaims()").ShouldContain("_claims.ClaimHouse(");
        Body(u, "private void UpdateClaims()").ShouldContain("SyncHouseLight()");
    }
}
