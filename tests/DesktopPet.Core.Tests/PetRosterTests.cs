using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PetRosterTests
{
    private static bool All(string _) => true;

    [Fact]
    public void Limits_are_sane()
    {
        int max = PetLimits.MaxPets, ceiling = PetLimits.HardCeiling;
        max.ShouldBeGreaterThanOrEqualTo(1);
        max.ShouldBeLessThanOrEqualTo(ceiling);
        ceiling.ShouldBe(5);
        PetLimits.DefaultCount.ShouldBe(1);
    }

    [Fact]
    public void TryAdd_stops_at_MaxPets_with_default_names_and_smallest_ids()
    {
        var r = new PetRoster("Rex", "cat");
        r.TryAdd("cat", out var a).ShouldBeTrue();
        r.TryAdd("cat", out var b).ShouldBeTrue();
        a.Id.ShouldBe(1); a.Name.ShouldBe("Pet 2");
        b.Id.ShouldBe(2); b.Name.ShouldBe("Pet 3");
        r.Count.ShouldBe(PetLimits.MaxPets);
        r.CanAdd.ShouldBeFalse();
        r.TryAdd("cat", out _).ShouldBeFalse();
    }

    [Fact]
    public void Primary_cannot_be_removed_and_removed_ids_are_reused()
    {
        var r = new PetRoster("Rex", "cat");
        r.TryAdd("cat", out _); r.TryAdd("cat", out _);
        r.Remove(0).ShouldBeFalse();
        r.Count.ShouldBe(3);
        r.Remove(1).ShouldBeTrue();
        r.Remove(1).ShouldBeFalse();
        r.TryAdd("cat", out var again).ShouldBeTrue();
        again.Id.ShouldBe(1);
    }

    [Fact]
    public void Sanitize_rules()
    {
        PetNames.Sanitize("  a\r\nb\tc\u0000d  ", 2).ShouldBe("abcd");
        PetNames.Sanitize(new string('x', 40), 2).Length.ShouldBe(24);
        PetNames.Sanitize("", 3).ShouldBe("Pet 3");
        PetNames.Sanitize(null, 4).ShouldBe("Pet 4");
        PetNames.Sanitize(" \n ", 5).ShouldBe("Pet 5");
        var emoji = "\U0001F600";
        var s = PetNames.Sanitize(new string('x', 23) + emoji + "tail", 2);
        s.ShouldBe(new string('x', 23));
        var s2 = PetNames.Sanitize(new string('x', 22) + emoji, 2);
        s2.ShouldBe(new string('x', 22) + emoji);
        var r = new PetRoster("Same", "cat");
        r.TryAdd("cat", out var rec);
        r.Rename(rec.Id, "Same").ShouldBeTrue();
        r.Entries.Count(e => e.Name == "Same").ShouldBe(2);
    }

    [Fact]
    public void FromFile_clamps_dedupes_and_falls_back()
    {
        var pets = new List<PetRecord>();
        for (int i = 1; i <= 10; i++) pets.Add(new PetRecord(i, "P" + i, "dog", 100001, 5, 150, double.NaN, -4));
        pets.Insert(1, new PetRecord(1, "dup", "dog"));
        pets[3] = pets[3] with { Skin = "gone" };
        var r = PetRoster.FromFile(new PetsFile(1, pets), "Rex", "cat", n => n != "gone");
        r.Extras.Count.ShouldBe(PetLimits.MaxPets - 1);
        r.Extras[0].Name.ShouldBe("P1");
        r.Extras[0].X.ShouldBeNull();
        r.Extras[0].Y.ShouldBe(5);
        r.Extras[0].Hunger.ShouldBe(100);
        r.Extras[0].Energy.ShouldBe(70);
        r.Extras[0].Happiness.ShouldBe(0);
        r.Extras.Select(e => e.Id).ShouldBe(new[] { 1, 2 });
        var r2 = PetRoster.FromFile(new PetsFile(1, new() { new PetRecord(1, "A", "gone"), new PetRecord(-3, "B", "dog"), null! }), "Rex", "cat", n => n != "gone");
        r2.Extras.Count.ShouldBe(1);
        r2.Extras[0].Skin.ShouldBe("cat");
    }

    [Fact]
    public void FromFile_never_throws_on_hostile_input()
    {
        PetRoster.FromFile(null, "Rex", "cat", All).Count.ShouldBe(1);
        PetRoster.FromFile(new PetsFile(1, null!), "Rex", "cat", All).Count.ShouldBe(1);
        PetRoster.FromFile(new PetsFile(1, new() { new PetRecord(1, null, null) }), "Rex", "cat", _ => throw new InvalidOperationException())
            .Extras[0].Skin.ShouldBe("cat");
    }

    [Fact]
    public void ToFile_null_for_single_pet_and_extras_only_otherwise()
    {
        var r = new PetRoster("Rex", "cat");
        r.ToFile().ShouldBeNull();
        r.TryAdd("cat", out _);
        var f = r.ToFile()!;
        f.SchemaVersion.ShouldBe(1);
        f.Pets.Count.ShouldBe(1);
        f.Pets.ShouldNotContain(p => p.Id == 0);
    }

    [Fact]
    public void Primary_rename_only_with_extras_and_PrimaryName_follows()
    {
        var r = new PetRoster("Rex", "cat");
        r.CanRenamePrimary.ShouldBeFalse();
        r.Rename(0, "Max").ShouldBeFalse();
        r.PrimaryName.ShouldBe("Rex");
        r.TryAdd("cat", out var e);
        r.CanRenamePrimary.ShouldBeTrue();
        r.Rename(0, "Max").ShouldBeTrue();
        r.ToFile()!.PrimaryName.ShouldBe("Max");
        var back = PetRoster.FromFile(r.ToFile(), "Rex", "cat", All);
        back.PrimaryName.ShouldBe("Max");
        r.Remove(e.Id);
        r.ToFile().ShouldBeNull();
        PetRoster.FromFile(new PetsFile(1, new(), "Max"), "Rex", "cat", All).PrimaryName.ShouldBe("Rex");
    }

    [Fact]
    public void SetSkin_works_for_primary_and_extras_and_rejects_bad_names()
    {
        var r = new PetRoster("Rex", "cat");
        r.TryAdd("cat", out var e);
        r.SetSkin(0, "dog").ShouldBeTrue();
        r.SetSkin(e.Id, "bird").ShouldBeTrue();
        r.SetSkin(e.Id, "../x").ShouldBeFalse();
        r.Entries[0].Skin.ShouldBe("dog");
        r.Entries[1].Skin.ShouldBe("bird");
    }
}
