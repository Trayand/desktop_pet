using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>The shipped default pet is assets/builtin-pack-v3, copied by the app under the folder name builtin-pack.</summary>
public class DefaultPackTests
{
    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "DesktopPet.sln"))) return d.FullName;
        throw new DirectoryNotFoundException("repo root");
    }

    [Fact]
    public void App_ships_the_v3_pack_as_builtin_pack()
    {
        var csproj = File.ReadAllText(Path.Combine(RepoRoot(), "src", "DesktopPet.App", "DesktopPet.App.csproj"));
        csproj.ShouldContain(@"Include=""..\..\assets\builtin-pack-v3\**\*"" Link=""assets\builtin-pack\");
        csproj.ShouldNotContain(@"Include=""..\..\assets\builtin-pack\");
    }

    [Fact]
    public void Default_pack_loads_as_builtin_with_the_required_animations()
    {
        var dir = Path.Combine(RepoRoot(), "assets", "builtin-pack-v3");
        PackValidator.Validate(dir).Problems.ShouldBeEmpty();
        var pack = PackLoader.Load(dir, null).Pack;
        pack.ShouldNotBeNull();
        pack!.IsBuiltIn.ShouldBeTrue();
        foreach (var name in PackLimits.RequiredAnimations) pack.FrameCounts[name].ShouldBeGreaterThan(0);
        pack.FrameCounts["eat"].ShouldBeGreaterThan(1);
        pack.Manifest.Variants!["happy"].ShouldContain(v => v.Animation == "idle_happy");
    }

    [Fact]
    public void Default_pack_climbs_with_its_own_strip_and_keeps_one_jump_within_the_limit()
    {
        var pack = PackLoader.Load(Path.Combine(RepoRoot(), "assets", "builtin-pack-v3"), null).Pack!;
        pack.Manifest.Animations.Count.ShouldBeLessThanOrEqualTo(PackLimits.MaxAnimations);
        pack.FrameCounts["climb"].ShouldBeGreaterThan(1);
        AnimationChains.For(pack, "climb").ShouldBe(new AnimationChoice("climb", 1.0, HoldKind.None));
        // climb took the slot of jump_b; the jump action now always shows jump_a.
        pack.Manifest.Animations.ShouldNotContainKey("jump_b");
        pack.Manifest.Variants!["jump"].Select(v => v.Animation).ShouldBe(["jump_a"]);
    }
}
