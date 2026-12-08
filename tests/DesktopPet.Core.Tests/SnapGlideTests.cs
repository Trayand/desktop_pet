using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class SnapGlideTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

    [Fact]
    public void Starts_at_from() => SnapGlide.PositionAt(new PxPoint(0, 0), new PxPoint(100, 200), Ms(0)).ShouldBe(new PxPoint(0, 0));

    [Fact]
    public void Ends_at_to_and_clamps()
    {
        SnapGlide.PositionAt(new PxPoint(0, 0), new PxPoint(100, 200), Ms(180)).ShouldBe(new PxPoint(100, 200));
        SnapGlide.PositionAt(new PxPoint(0, 0), new PxPoint(100, 200), Ms(5000)).ShouldBe(new PxPoint(100, 200));
    }

    [Fact]
    public void Halfway_in_time_is_875_thousandths_of_the_distance()
    {
        SnapGlide.PositionAt(new PxPoint(0, 0), new PxPoint(800, 80), Ms(90)).ShouldBe(new PxPoint(700, 70));
    }

    [Fact]
    public void Works_with_negative_coordinates()
    {
        SnapGlide.PositionAt(new PxPoint(-1000, 50), new PxPoint(-200, -150), Ms(90)).ShouldBe(new PxPoint(-300, -125));
    }

    [Fact]
    public void Negative_elapsed_is_from() => SnapGlide.PositionAt(new PxPoint(5, 5), new PxPoint(9, 9), Ms(-10)).ShouldBe(new PxPoint(5, 5));
}
