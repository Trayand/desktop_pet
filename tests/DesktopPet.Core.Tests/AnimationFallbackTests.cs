using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class AnimationFallbackTests
{
    private static LoadedPack Pack(params string[] names)
    {
        var anims = names.ToDictionary(n => n, n => new AnimationDef(n + ".png", 8));
        return new LoadedPack("dir", "p", new PackManifest(1, 64, 64, anims), false, new Dictionary<string, int>());
    }

    private static readonly string[] All = { "idle", "walk", "run", "sit", "sleep", "jump", "climb", "fall", "struggle", "held" };

    [Fact]
    public void Builtin_shape_falls_back()
    {
        var p = Pack("idle", "walk", "held");
        AnimationChains.For(p, "run").ShouldBe(new AnimationChoice("walk", 1.6, HoldKind.None));
        AnimationChains.For(p, "sit").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.None));
        AnimationChains.For(p, "sleep").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.FirstFrame));
        AnimationChains.For(p, "jump").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.FirstFrame));
        AnimationChains.For(p, "climb").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.FirstFrame));
        AnimationChains.For(p, "fall").ShouldBe(new AnimationChoice("held", 1.0, HoldKind.FirstFrame));
        AnimationChains.For(p, "struggle").ShouldBe(new AnimationChoice("held", 1.0, HoldKind.FirstFrame));
        foreach (var n in new[] { "idle", "walk", "held" })
            AnimationChains.For(p, n).ShouldBe(new AnimationChoice(n, 1.0, HoldKind.None));
    }

    [Fact]
    public void Cling_holds_the_first_climb_frame_or_idle_frame_zero()
    {
        AnimationChains.For(Pack("idle", "climb"), "cling").ShouldBe(new AnimationChoice("climb", 1.0, HoldKind.FirstFrame));
        AnimationChains.For(Pack("idle", "walk", "held"), "cling").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.FirstFrame));
    }

    [Fact]
    public void Fly_and_glide_use_their_strips_and_fall_back_without_them()
    {
        var full = Pack("idle", "walk", "held", "jump", "fall", "fly", "glide");
        AnimationChains.For(full, "fly").ShouldBe(new AnimationChoice("fly", 1.0, HoldKind.None));
        AnimationChains.For(full, "glide").ShouldBe(new AnimationChoice("glide", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held", "fly"), "glide").ShouldBe(new AnimationChoice("fly", 1.0, HoldKind.FirstFrame));
        var none = Pack("idle", "walk", "held", "jump", "fall");
        AnimationChains.For(none, "fly").ShouldBe(AnimationChains.For(none, "jump"));
        AnimationChains.For(none, "glide").ShouldBe(AnimationChains.For(none, "fall"));
        var bare = Pack("idle", "walk", "held");
        AnimationChains.For(bare, "fly").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.FirstFrame));
        AnimationChains.For(bare, "glide").ShouldBe(new AnimationChoice("held", 1.0, HoldKind.FirstFrame));
    }

    [Fact]
    public void Declared_animations_win()
    {
        var p = Pack(All);
        foreach (var n in All) AnimationChains.For(p, n).ShouldBe(new AnimationChoice(n, 1.0, HoldKind.None));
    }

    [Fact]
    public void Mixed_pack()
    {
        var p = Pack("idle", "walk", "held", "sleep");
        AnimationChains.For(p, "sleep").ShouldBe(new AnimationChoice("sleep", 1.0, HoldKind.None));
        AnimationChains.For(p, "run").ShouldBe(new AnimationChoice("walk", 1.6, HoldKind.None));
    }

    [Fact]
    public void Unknown_logical_name_is_idle()
        => AnimationChains.For(Pack("idle", "walk", "held"), "dance").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.None));

    [Fact]
    public void Happy_fallback()
    {
        AnimationChains.For(Pack("idle", "walk", "held", "happy"), "happy").ShouldBe(new AnimationChoice("happy", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held"), "happy").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.None));
    }

    [Fact]
    public void Annoyed_fallback()
    {
        AnimationChains.For(Pack("idle", "walk", "held", "annoyed", "struggle"), "annoyed").ShouldBe(new AnimationChoice("annoyed", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held", "struggle"), "annoyed").ShouldBe(new AnimationChoice("struggle", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held"), "annoyed").ShouldBe(new AnimationChoice("held", 1.0, HoldKind.FirstFrame));
        AnimationChains.For(Pack("idle"), "annoyed").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.FirstFrame));
    }

    [Fact]
    public void Nap_fallback()
    {
        AnimationChains.For(Pack("idle", "walk", "held", "nap", "sleep"), "nap").ShouldBe(new AnimationChoice("nap", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held", "sleep"), "nap").ShouldBe(new AnimationChoice("sleep", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held"), "nap").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.FirstFrame));
    }

    [Fact]
    public void Eat_fallback()
    {
        AnimationChains.For(Pack("idle", "walk", "held", "eat", "sit"), "eat").ShouldBe(new AnimationChoice("eat", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held", "sit"), "eat").ShouldBe(new AnimationChoice("sit", 1.0, HoldKind.None));
        AnimationChains.For(Pack("idle", "walk", "held"), "eat").ShouldBe(new AnimationChoice("idle", 1.0, HoldKind.None));
    }

    [Fact]
    public void Never_returns_undeclared_name()
    {
        foreach (var p in new[] { Pack("idle", "walk", "held"), Pack(All), Pack("idle", "walk", "held", "sit") })
            foreach (var n in All.Append("bogus"))
                p.Manifest.Animations.ContainsKey(AnimationChains.For(p, n).Animation).ShouldBeTrue();
    }
}
