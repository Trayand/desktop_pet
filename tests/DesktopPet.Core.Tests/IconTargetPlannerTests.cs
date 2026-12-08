using DesktopPet.Core.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class IconTargetPlannerTests
{
    private static readonly PetFloor Floor = new(FeetY: 1000, MinX: 0, MaxX: 1920);
    private static readonly IReadOnlyList<PxRect> None = Array.Empty<PxRect>();

    private static DesktopSnapshot Snap(params IconSnapshot[] icons) =>
        DesktopSnapshot.Create(icons, spacingX: 80, spacingY: 90, iconSizePx: 48);

    private static IconSnapshot Icon(string h, int x, int y, bool fs = true) => new(h, x, y, fs);

    private static IconTarget? Pick(DesktopSnapshot s, IReadOnlyList<PxRect>? occ = null, int seed = 1, double scale = 1.0) =>
        IconTargetPlanner.Pick(s, Floor, occ ?? None, 64, scale, new Random(seed));

    [Fact]
    public void Geometry_UsesCellCentreAndInset()
    {
        var t = Pick(Snap(Icon("a", 100, 800)), scale: 2.0)!;
        t.CentreX.ShouldBe(140);
        t.TopY.ShouldBe(808);
        t.RisePx.ShouldBe(192);
        t.NameHash.ShouldBe("a");
        t.SizePx.ShouldBe(48);
    }

    [Fact]
    public void Empty_ReturnsNull() => Pick(Snap()).ShouldBeNull();

    [Fact]
    public void HiddenIcons_ReturnsNull()
    {
        var s = DesktopSnapshot.Create(new[] { Icon("a", 100, 800) }, spacingX: 80, iconsHidden: true);
        Pick(s).ShouldBeNull();
    }

    [Fact]
    public void SystemItems_Excluded() => Pick(Snap(Icon("a", 100, 800, fs: false))).ShouldBeNull();

    [Fact]
    public void DuplicateHashes_Excluded() =>
        Pick(Snap(Icon("a", 100, 800), Icon("a", 300, 800))).ShouldBeNull();

    [Fact]
    public void BelowFloor_Excluded() => Pick(Snap(Icon("a", 100, 1100))).ShouldBeNull();

    [Fact]
    public void AtFloorTopOrBelow_Excluded() => Pick(Snap(Icon("a", 100, 996))).ShouldBeNull();

    [Fact]
    public void TooHigh_Excluded() => Pick(Snap(Icon("a", 100, 100))).ShouldBeNull();

    [Fact]
    public void OutsideFloorSpan_Excluded() => Pick(Snap(Icon("a", 1900, 800))).ShouldBeNull();

    [Fact]
    public void Covered_Excluded()
    {
        var occ = new[] { new PxRect(100, 780, 200, 900) };
        Pick(Snap(Icon("a", 100, 800)), occ).ShouldBeNull();
    }

    [Fact]
    public void UncoveredWhenOccluderElsewhere()
    {
        var occ = new[] { new PxRect(1000, 0, 1100, 100) };
        Pick(Snap(Icon("a", 100, 800)), occ).ShouldNotBeNull();
    }

    [Fact]
    public void Deterministic_ForSeed()
    {
        var s = Snap(Icon("a", 100, 800), Icon("b", 300, 800), Icon("c", 500, 800));
        Pick(s, seed: 7)!.NameHash.ShouldBe(Pick(s, seed: 7)!.NameHash);
    }

    [Fact]
    public void Picks_AllCandidatesOverSeeds()
    {
        var s = Snap(Icon("a", 100, 800), Icon("b", 300, 800), Icon("c", 500, 800));
        var seen = Enumerable.Range(0, 100).Select(i => Pick(s, seed: i)!.NameHash).ToHashSet();
        seen.Count.ShouldBe(3);
    }

    [Fact]
    public void ExtremeValues_DoNotThrow()
    {
        var s = Snap(Icon("a", int.MaxValue, int.MaxValue), Icon("b", int.MinValue, int.MinValue));
        Pick(s).ShouldBeNull();
    }
}
