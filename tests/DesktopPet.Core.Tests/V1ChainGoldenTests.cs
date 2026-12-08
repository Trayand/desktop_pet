using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// D-25 golden table of AnimationChains.For. Captured from the Phase 8 chain BEFORE any Phase 9 change and
/// must not be edited to make a later change pass. Shapes: a = idle walk held; b = a + run;
/// c = a + sit sleep nap eat happy annoyed jump climb fall struggle; d = idle held only (manifest built directly).
/// </summary>
public sealed class V1ChainGoldenTests
{
    private static LoadedPack Shape(string shape)
    {
        string[] names = shape switch
        {
            "a" => new[] { "idle", "walk", "held" },
            "b" => new[] { "idle", "walk", "held", "run" },
            "c" => new[] { "idle", "walk", "held", "sit", "sleep", "nap", "eat", "happy", "annoyed", "jump", "climb", "fall", "struggle" },
            "d" => new[] { "idle", "held" },
            _ => throw new ArgumentException(shape),
        };
        var anims = new Dictionary<string, AnimationDef>();
        foreach (var n in names) anims[n] = new AnimationDef(n + ".png", 8);
        return new LoadedPack("dir", "p", new PackManifest(1, 64, 64, anims), false, new Dictionary<string, int>());
    }

    [Theory]
    // shape a
    [InlineData("a", "idle", "idle", 1.0, HoldKind.None)]
    [InlineData("a", "walk", "walk", 1.0, HoldKind.None)]
    [InlineData("a", "held", "held", 1.0, HoldKind.None)]
    [InlineData("a", "run", "walk", 1.6, HoldKind.None)]
    [InlineData("a", "sit", "idle", 1.0, HoldKind.None)]
    [InlineData("a", "sleep", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("a", "jump", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("a", "climb", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("a", "fall", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("a", "struggle", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("a", "happy", "idle", 1.0, HoldKind.None)]
    [InlineData("a", "annoyed", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("a", "nap", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("a", "eat", "idle", 1.0, HoldKind.None)]
    [InlineData("a", "dance", "idle", 1.0, HoldKind.None)]
    [InlineData("a", "", "idle", 1.0, HoldKind.None)]
    // shape b
    [InlineData("b", "idle", "idle", 1.0, HoldKind.None)]
    [InlineData("b", "walk", "walk", 1.0, HoldKind.None)]
    [InlineData("b", "held", "held", 1.0, HoldKind.None)]
    [InlineData("b", "run", "run", 1.0, HoldKind.None)]
    [InlineData("b", "sit", "idle", 1.0, HoldKind.None)]
    [InlineData("b", "sleep", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("b", "jump", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("b", "climb", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("b", "fall", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("b", "struggle", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("b", "happy", "idle", 1.0, HoldKind.None)]
    [InlineData("b", "annoyed", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("b", "nap", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("b", "eat", "idle", 1.0, HoldKind.None)]
    [InlineData("b", "dance", "idle", 1.0, HoldKind.None)]
    [InlineData("b", "", "idle", 1.0, HoldKind.None)]
    // shape c
    [InlineData("c", "idle", "idle", 1.0, HoldKind.None)]
    [InlineData("c", "walk", "walk", 1.0, HoldKind.None)]
    [InlineData("c", "held", "held", 1.0, HoldKind.None)]
    [InlineData("c", "run", "walk", 1.6, HoldKind.None)]
    [InlineData("c", "sit", "sit", 1.0, HoldKind.None)]
    [InlineData("c", "sleep", "sleep", 1.0, HoldKind.None)]
    [InlineData("c", "jump", "jump", 1.0, HoldKind.None)]
    [InlineData("c", "climb", "climb", 1.0, HoldKind.None)]
    [InlineData("c", "fall", "fall", 1.0, HoldKind.None)]
    [InlineData("c", "struggle", "struggle", 1.0, HoldKind.None)]
    [InlineData("c", "happy", "happy", 1.0, HoldKind.None)]
    [InlineData("c", "annoyed", "annoyed", 1.0, HoldKind.None)]
    [InlineData("c", "nap", "nap", 1.0, HoldKind.None)]
    [InlineData("c", "eat", "eat", 1.0, HoldKind.None)]
    [InlineData("c", "dance", "idle", 1.0, HoldKind.None)]
    [InlineData("c", "", "idle", 1.0, HoldKind.None)]
    // shape d
    [InlineData("d", "idle", "idle", 1.0, HoldKind.None)]
    [InlineData("d", "walk", "idle", 1.0, HoldKind.None)]
    [InlineData("d", "held", "held", 1.0, HoldKind.None)]
    [InlineData("d", "run", "idle", 1.0, HoldKind.None)]
    [InlineData("d", "sit", "idle", 1.0, HoldKind.None)]
    [InlineData("d", "sleep", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("d", "jump", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("d", "climb", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("d", "fall", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("d", "struggle", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("d", "happy", "idle", 1.0, HoldKind.None)]
    [InlineData("d", "annoyed", "held", 1.0, HoldKind.FirstFrame)]
    [InlineData("d", "nap", "idle", 1.0, HoldKind.FirstFrame)]
    [InlineData("d", "eat", "idle", 1.0, HoldKind.None)]
    [InlineData("d", "dance", "idle", 1.0, HoldKind.None)]
    [InlineData("d", "", "idle", 1.0, HoldKind.None)]
    public void V1_chain_output_is_frozen(string shape, string logical, string anim, double fps, HoldKind hold)
        => AnimationChains.For(Shape(shape), logical).ShouldBe(new AnimationChoice(anim, fps, hold));
}
