using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PropCallGuardTests
{
    private static string App(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir!.FullName, "src", "DesktopPet.App", file)).ReplaceLineEndings("\n");
    }

    [Fact]
    public void The_pet_that_gets_the_bowl_is_the_one_brought_over_from_click_or_tray()
    {
        App("PetController.PropTravel.cs").ShouldContain("_claims.BowlClaimant");
        var c = App("PetController.cs");
        c.ShouldContain("TickPropCalls(now);");
        c.Split("_bowlCallUntil = _proc.Elapsed").Length.ShouldBe(3); // the bowl click and "Feed the pet" in the tray
    }

    [Fact]
    public void The_built_in_cat_name_is_for_added_pets_only()
    {
        SkinNames.IsValid(BuiltInSkins.Cat).ShouldBeFalse();
        SkinNames.IsPetSkin(BuiltInSkins.Cat).ShouldBeTrue();
    }
}
