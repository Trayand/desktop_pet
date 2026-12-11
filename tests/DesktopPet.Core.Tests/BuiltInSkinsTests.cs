using System.Text.Json;
using DesktopPet.Core.Packs.Shimeji;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Built-in pet types as skin names: reserved, never a folder, resolved to the install, persisted like any skin.</summary>
public class BuiltInSkinsTests
{
    private static string RepoAssets()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "DesktopPet.sln"))) return Path.Combine(d.FullName, "assets");
        throw new DirectoryNotFoundException("repo root");
    }

    [Theory]
    [InlineData("builtin:hamster")]
    [InlineData("builtin:dog")]
    [InlineData("builtin:gecko")]
    [InlineData("builtin:goose")]
    public void Built_in_names_are_valid_settings_values_but_never_folder_names(string name)
    {
        SkinNames.IsValid(name).ShouldBeTrue();
        SkinNames.IsFolderName(name).ShouldBeFalse();
        ShimejiText.IsAllowedSlug(name).ShouldBeFalse();
        BuiltInSkins.IsBuiltIn(name).ShouldBeTrue();
    }

    [Theory]
    [InlineData("builtin:cat")]
    [InlineData("builtin:")]
    [InlineData("Builtin:hamster")]
    [InlineData("builtin:hamster ")]
    [InlineData("builtin-hamster")] // a valid user folder name, but not a built-in
    public void Only_the_exact_reserved_names_are_built_in(string name) => BuiltInSkins.IsBuiltIn(name).ShouldBeFalse();

    [Fact]
    public void Built_in_resolves_to_the_install_and_ignores_the_skins_root()
    {
        var assets = Path.Combine(Path.GetTempPath(), "dp-assets");
        SkinNames.TryResolve(@"C:\skins", "builtin:hamster", assets, out var p).ShouldBeTrue();
        p.ShouldBe(Path.GetFullPath(Path.Combine(assets, "builtin-pack-hamster")));
        SkinNames.TryResolve("", "builtin:dog", assets, out var d).ShouldBeTrue();
        d.ShouldBe(Path.GetFullPath(Path.Combine(assets, "builtin-pack-dog")));
        SkinNames.TryResolve("", "builtin:gecko", assets, out var g).ShouldBeTrue();
        g.ShouldBe(Path.GetFullPath(Path.Combine(assets, "builtin-pack-gecko")));
        SkinNames.TryResolve("", "builtin:goose", assets, out var goose).ShouldBeTrue();
        goose.ShouldBe(Path.GetFullPath(Path.Combine(assets, "builtin-pack-goose")));
        // the default overload reads the app's own assets folder
        SkinNames.TryResolve(@"C:\skins", "builtin:dog", out var live).ShouldBeTrue();
        live.ShouldBe(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack-dog")));
        // a user folder with a similar name stays a user folder
        SkinNames.TryResolve(@"C:\skins", "builtin-pack-hamster", assets, out var user).ShouldBeTrue();
        user.ShouldBe(Path.GetFullPath(@"C:\skins\builtin-pack-hamster"));
    }

    [Fact]
    public void A_user_folder_can_never_appear_as_a_built_in_in_the_skin_list()
    {
        var root = Path.Combine(Path.GetTempPath(), "dp-skins-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "builtin-pack-hamster"));
        try
        {
            SkinCatalog.Enumerate(root).ShouldAllBe(e => !BuiltInSkins.IsBuiltIn(e.FolderName));
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("builtin:hamster")]
    [InlineData("builtin:dog")]
    [InlineData("builtin:gecko")]
    [InlineData("builtin:goose")]
    public void Settings_round_trip_a_built_in_skin(string name)
    {
        var root = Path.Combine(Path.GetTempPath(), "dp-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new StateStore(root);
            store.SaveSettings(AppSettingsFile.Defaults with { Skin = name });
            new StateStore(root).LoadSettings().Skin.ShouldBe(name);
            SettingsMigration.Normalize(AppSettingsFile.Defaults with { Skin = name }).Skin.ShouldBe(name);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void Pets_json_round_trips_built_in_skins_and_a_missing_one_falls_back_to_pet_0s_skin()
    {
        var root = Path.Combine(Path.GetTempPath(), "dp-roster-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new RosterStore(root);
            store.Save([new PetRecord(1, "Nibbles", "builtin:hamster"), new PetRecord(2, "Rex", "builtin:dog")], "Tama");
            var load = new RosterStore(root).Load();
            load.Status.ShouldBe(RosterLoadStatus.Ok);
            var file = new PetsFile(PetsFile.CurrentSchema, new List<PetRecord>(load.Extras), load.PrimaryName);

            var all = PetRoster.FromFile(file, "Tama", "", _ => true);
            all.Extras.Select(e => e.Skin).ShouldBe(["builtin:hamster", "builtin:dog"]);

            // the dog pack is missing from this install: that pet takes pet 0's skin (here the default cat, "")
            var partial = PetRoster.FromFile(file, "Tama", "", n => n != "builtin:dog");
            partial.Extras.Select(e => e.Skin).ShouldBe(["builtin:hamster", ""]);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void A_missing_built_in_at_startup_falls_back_to_the_cat_with_a_notice()
    {
        // The test output folder has no assets/builtin-pack-hamster, like a damaged install.
        Directory.Exists(Path.Combine(BuiltInSkins.AssetsRoot, "builtin-pack-hamster")).ShouldBeFalse();
        var r = SkinStartup.Resolve("builtin:hamster", Path.GetTempPath(), null);
        r.UserPackDir.ShouldBeNull();
        r.Notice.ShouldBe("The Hamster pet is missing from this install. Using the built-in pet.");
    }

    [Fact]
    public void A_present_built_in_at_startup_loads_from_its_folder()
    {
        // Same check against the repo's assets folder (what the app has next to the exe).
        SkinNames.TryResolve("", "builtin:dog", RepoAssets(), out var dir).ShouldBeTrue();
        Directory.Exists(dir).ShouldBeTrue();
        SkinCatalog.BuiltIns(RepoAssets()).ShouldContain(e => e.FolderName == "builtin:dog" && e.IsValid);
        SkinNames.TryResolve("", "builtin:gecko", RepoAssets(), out var gecko).ShouldBeTrue();
        Directory.Exists(gecko).ShouldBeTrue();
        SkinCatalog.BuiltIns(RepoAssets()).ShouldContain(e => e.FolderName == "builtin:gecko" && e.IsValid);
        SkinNames.TryResolve("", "builtin:goose", RepoAssets(), out var gooseDir).ShouldBeTrue();
        Directory.Exists(gooseDir).ShouldBeTrue();
        SkinCatalog.BuiltIns(RepoAssets()).ShouldContain(e => e.FolderName == "builtin:goose" && e.IsValid);
    }

    [Fact]
    public void Skin_names_serialize_as_plain_strings()
    {
        var json = JsonSerializer.Serialize(AppSettingsFile.Defaults with { Skin = "builtin:hamster" }, DesktopPetJsonContext.Default.AppSettingsFile);
        json.ShouldContain("\"builtin:hamster\"");
    }
}
