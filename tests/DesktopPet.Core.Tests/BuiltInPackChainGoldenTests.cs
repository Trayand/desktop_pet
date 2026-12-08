using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 09-16 (B1, D-03): committed LITERAL table of AnimationChains.For on the Phase 8 shipped pack (idle, walk, held only).
/// The values were derived by hand from AnimationChains.cs before any generator change and are asserted, never
/// regenerated from the observed result. The shipped pack is not modified by Phase 9, so this must stay green.
/// </summary>
public class BuiltInPackChainGoldenTests
{
    internal static readonly (string Logical, string Animation, double Fps, HoldKind Hold)[] Table =
    [
        ("idle", "idle", 1.0, HoldKind.None),
        ("walk", "walk", 1.0, HoldKind.None),
        ("held", "held", 1.0, HoldKind.None),
        ("run", "walk", 1.6, HoldKind.None),
        ("sit", "idle", 1.0, HoldKind.None),
        ("sleep", "idle", 1.0, HoldKind.FirstFrame),
        ("jump", "idle", 1.0, HoldKind.FirstFrame),
        ("climb", "idle", 1.0, HoldKind.FirstFrame),
        ("fall", "held", 1.0, HoldKind.FirstFrame),
        ("struggle", "held", 1.0, HoldKind.FirstFrame),
        ("annoyed", "held", 1.0, HoldKind.FirstFrame),
        ("nap", "idle", 1.0, HoldKind.FirstFrame),
        ("happy", "idle", 1.0, HoldKind.None),
        ("eat", "idle", 1.0, HoldKind.None),
        ("jump_ant", "idle", 1.0, HoldKind.None),
        ("land", "idle", 1.0, HoldKind.None),
        ("land_hard", "idle", 1.0, HoldKind.None),
        ("thrown", "idle", 1.0, HoldKind.None),
        ("grabbed", "idle", 1.0, HoldKind.None),
        ("dangling", "idle", 1.0, HoldKind.None),
        ("turn", "idle", 1.0, HoldKind.None),
        ("fidget_look", "idle", 1.0, HoldKind.None),
        ("fidget_yawn", "idle", 1.0, HoldKind.None),
        ("fidget_stretch", "idle", 1.0, HoldKind.None),
        ("fidget_tail", "idle", 1.0, HoldKind.None),
        ("no_such_action", "idle", 1.0, HoldKind.None),
    ];

    public static TheoryData<string, string, double, HoldKind> Rows()
    {
        var d = new TheoryData<string, string, double, HoldKind>();
        foreach (var r in Table) d.Add(r.Logical, r.Animation, r.Fps, r.Hold);
        return d;
    }

    private static LoadedPack Shipped()
    {
        var r = PackLoader.Load(ShippedPackTests.BuiltIn, null);
        r.Pack.ShouldNotBeNull();
        return r.Pack!;
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void For_on_the_shipped_phase8_pack_matches_the_literal_table(string logical, string animation, double fps, HoldKind hold)
    {
        var c = AnimationChains.For(Shipped(), logical);
        c.Animation.ShouldBe(animation, logical);
        c.FpsMultiplier.ShouldBe(fps, logical);
        c.Hold.ShouldBe(hold, logical);
    }

    [Fact]
    public void Table_covers_the_25_action_names_plus_the_unknown_name()
    {
        Table.Select(t => t.Logical).Where(n => n != "no_such_action").OrderBy(n => n, StringComparer.Ordinal)
            .ShouldBe(ActionNames.All.OrderBy(n => n, StringComparer.Ordinal));
        Table.Length.ShouldBe(26);
    }

    [Fact]
    public void Shipped_pack_still_declares_only_idle_walk_held_as_schema_1()
    {
        var p = Shipped();
        p.Manifest.SchemaVersion.ShouldBe(1);
        p.Manifest.Animations.Keys.OrderBy(k => k, StringComparer.Ordinal).ShouldBe(["held", "idle", "walk"]);
        p.FrameCounts["idle"].ShouldBe(17);
        p.FrameCounts["walk"].ShouldBe(6);
        p.FrameCounts["held"].ShouldBe(1);
    }
}
