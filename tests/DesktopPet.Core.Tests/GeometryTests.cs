using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class GeometryTests
{
    [Fact]
    public void ContainsPoint_IsHalfOpen()
    {
        var r = new PxRect(10, 20, 30, 40);
        r.Contains(new PxPoint(10, 20)).ShouldBeTrue();
        r.Contains(new PxPoint(29, 39)).ShouldBeTrue();
        r.Contains(new PxPoint(30, 39)).ShouldBeFalse();
        r.Contains(new PxPoint(29, 40)).ShouldBeFalse();
        r.Contains(new PxPoint(9, 20)).ShouldBeFalse();
        r.Contains(new PxPoint(10, 19)).ShouldBeFalse();
    }

    [Fact]
    public void ContainsRect_RequiresFullyInside()
    {
        var outer = new PxRect(0, 0, 100, 100);
        outer.Contains(new PxRect(0, 0, 100, 100)).ShouldBeTrue();
        outer.Contains(new PxRect(10, 10, 50, 50)).ShouldBeTrue();
        outer.Contains(new PxRect(-1, 10, 50, 50)).ShouldBeFalse();
        outer.Contains(new PxRect(10, 10, 101, 50)).ShouldBeFalse();
    }

    [Fact]
    public void FromTopLeft_HandlesNegativeCoordinates()
    {
        var r = PxRect.FromTopLeft(new PxPoint(-1920, -100), 128, 128);
        r.Left.ShouldBe(-1920);
        r.Right.ShouldBe(-1792);
        r.Top.ShouldBe(-100);
        r.Bottom.ShouldBe(28);
        r.Width.ShouldBe(128);
        r.Height.ShouldBe(128);
        r.Center.ShouldBe(new PxPoint(-1856, -36));
    }

    [Fact]
    public void Offset_MovesAllEdges()
    {
        var r = new PxRect(0, 0, 10, 10).Offset(-5, 7);
        r.ShouldBe(new PxRect(-5, 7, 5, 17));
    }
}
