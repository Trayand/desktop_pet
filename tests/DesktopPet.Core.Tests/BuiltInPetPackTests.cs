using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>The extra built-in pet types (assets/builtin-pack-hamster, -dog, -gecko and -goose), shipped next to the cat.</summary>
public class BuiltInPetPackTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "DesktopPet.sln"))) return d.FullName;
        throw new DirectoryNotFoundException("repo root");
    }

    private static string Dir(string folder) => Path.Combine(RepoRoot(), "assets", folder);

    private static LoadedPack Load(string folder)
    {
        var r = PackLoader.Load(Dir("builtin-pack-v3"), Dir(folder));
        r.RejectedPackName.ShouldBeNull(string.Join("; ", r.Problems));
        return r.Pack!;
    }

    public static TheoryData<string> Folders() => new(BuiltInSkins.All.Select(b => b.Folder));

    [Fact]
    public void App_ships_each_built_in_pet_type_under_its_own_folder_name()
    {
        var csproj = File.ReadAllText(Path.Combine(RepoRoot(), "src", "DesktopPet.App", "DesktopPet.App.csproj"));
        foreach (var b in BuiltInSkins.All)
            csproj.ShouldContain($@"Include=""..\..\assets\{b.Folder}\**\*"" Link=""assets\{b.Folder}\");
        BuiltInSkins.All.Select(b => b.Name).ShouldBe(["builtin:hamster", "builtin:dog", "builtin:gecko", "builtin:goose", "builtin:pig", "builtin:elephant", "builtin:turtle", "builtin:duck", "builtin:rabbit", "builtin:frog", "builtin:penguin", "builtin:owl", "builtin:fox", "builtin:redpanda", "builtin:panda", "builtin:monkey", "builtin:capybara", "builtin:hedgehog", "builtin:sheep", "builtin:otter", "builtin:axolotl", "builtin:dragon", "builtin:snake"]);
    }

    [Theory]
    [MemberData(nameof(Folders))]
    public void Pack_is_valid_with_the_cats_32_animations_and_required_strips(string folder)
    {
        PackValidator.Validate(Dir(folder)).Problems.ShouldBeEmpty();
        var pack = Load(folder);
        pack.IsBuiltIn.ShouldBeFalse(); // loaded like a skin over the cat, so a broken one falls back to the cat
        var cat = Load("builtin-pack-v3");
        // ADR 0023: the four winged pets add fly and glide after the cat's 32.
        string[] flight = folder is "builtin-pack-owl" or "builtin-pack-dragon" or "builtin-pack-duck" or "builtin-pack-goose"
            ? ["fly", "glide"] : [];
        pack.Manifest.Animations.Count.ShouldBe(32 + flight.Length);
        pack.Manifest.Animations.Count.ShouldBeLessThanOrEqualTo(PackLimits.MaxAnimations);
        pack.Manifest.Animations.Keys.OrderBy(k => k, StringComparer.Ordinal)
            .ShouldBe(cat.Manifest.Animations.Keys.Concat(flight).OrderBy(k => k, StringComparer.Ordinal));
        if (flight.Length > 0)
        {
            pack.FrameCounts["fly"].ShouldBe(4);
            pack.FrameCounts["glide"].ShouldBe(2);
        }
        pack.Manifest.FrameWidth.ShouldBe(64);
        pack.Manifest.FacesLeft.ShouldBeFalse();
        foreach (var name in PackLimits.RequiredAnimations) pack.FrameCounts[name].ShouldBeGreaterThan(0);
        foreach (var (name, count) in pack.FrameCounts) count.ShouldBeInRange(1, PackLimits.MaxFramesPerAnimation, name);
        pack.FrameCounts["eat"].ShouldBeGreaterThan(1);
    }

    [Theory]
    [MemberData(nameof(Folders))]
    public void Climb_has_its_own_strip_and_every_action_resolves(string folder)
    {
        var pack = Load(folder);
        pack.FrameCounts["climb"].ShouldBeGreaterThan(1);
        AnimationChains.For(pack, "climb").ShouldBe(new AnimationChoice("climb", 1.0, HoldKind.None));
        var picker = new VariantPicker(new Random(1));
        foreach (var action in ActionNames.All)
            foreach (var emotion in Enum.GetValues<Emotion>())
            {
                var choice = AnimationChains.ForAction(pack, action, emotion, picker);
                if (choice is { } c) pack.Manifest.Animations.ShouldContainKey(c.Animation, $"{action}/{emotion}");
            }
        foreach (var action in new[] { "idle", "walk", "run", "jump", "sit", "sleep", "struggle", "held", "eat", "climb", "happy" })
            AnimationChains.ForAction(pack, action, Emotion.Neutral, picker).ShouldNotBeNull(action);
    }

    [Fact]
    public void Signature_moves_play_through_variants()
    {
        var picker = new VariantPicker(new Random(1));
        AnimationChains.ForAction(Load("builtin-pack-hamster"), "happy", Emotion.Neutral, picker)!.Value.Animation.ShouldBe("idle_excited");
        AnimationChains.ForAction(Load("builtin-pack-hamster"), "idle", Emotion.Excited, picker)!.Value.Animation.ShouldBe("idle_excited");
        AnimationChains.ForAction(Load("builtin-pack-dog"), "happy", Emotion.Neutral, picker)!.Value.Animation.ShouldBe("idle_happy");
        AnimationChains.ForAction(Load("builtin-pack-dog"), "idle", Emotion.Happy, picker)!.Value.Animation.ShouldBe("idle_happy");
        AnimationChains.ForAction(Load("builtin-pack-gecko"), "happy", Emotion.Neutral, picker)!.Value.Animation.ShouldBe("idle_happy");
        AnimationChains.ForAction(Load("builtin-pack-gecko"), "idle", Emotion.Happy, picker)!.Value.Animation.ShouldBe("idle_happy");
        AnimationChains.ForAction(Load("builtin-pack-goose"), "happy", Emotion.Neutral, picker)!.Value.Animation.ShouldBe("idle_happy");
        AnimationChains.ForAction(Load("builtin-pack-goose"), "idle", Emotion.Happy, picker)!.Value.Animation.ShouldBe("idle_happy");
    }

    [Fact]
    public void Skin_list_offers_the_built_ins_from_the_assets_folder_and_hides_missing_ones()
    {
        var list = SkinCatalog.BuiltIns(Path.Combine(RepoRoot(), "assets"));
        list.Select(e => (e.FolderName, e.DisplayName, e.IsValid)).ShouldBe([("builtin:hamster", "Hamster (built-in)", true), ("builtin:dog", "Dog (built-in)", true), ("builtin:gecko", "Gecko (built-in)", true), ("builtin:goose", "Goose (built-in)", true), ("builtin:pig", "Pig (built-in)", true), ("builtin:elephant", "Elephant (built-in)", true), ("builtin:turtle", "Turtle (built-in)", true), ("builtin:duck", "Duck (built-in)", true), ("builtin:rabbit", "Rabbit (built-in)", true), ("builtin:frog", "Frog (built-in)", true), ("builtin:penguin", "Penguin (built-in)", true), ("builtin:owl", "Owl (built-in)", true), ("builtin:fox", "Fox (built-in)", true), ("builtin:redpanda", "Red panda (built-in)", true), ("builtin:panda", "Panda (built-in)", true), ("builtin:monkey", "Monkey (built-in)", true), ("builtin:capybara", "Capybara (built-in)", true), ("builtin:hedgehog", "Hedgehog (built-in)", true), ("builtin:sheep", "Sheep (built-in)", true), ("builtin:otter", "Otter (built-in)", true), ("builtin:axolotl", "Axolotl (built-in)", true), ("builtin:dragon", "Baby dragon (built-in)", true), ("builtin:snake", "Snake (built-in)", true)]);
        SkinCatalog.BuiltIns(Path.Combine(Path.GetTempPath(), "no-such-install-" + Guid.NewGuid().ToString("N"))).ShouldBeEmpty();
    }
}
