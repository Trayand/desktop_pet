using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class BalloonHouseTests
{
    [Fact]
    public void Is_twice_as_tall_as_the_house_with_balloons_above_it()
    {
        var ground = PropSprites.House(128, true);
        var flying = PropSprites.BalloonHouse(128, true);

        (flying.Width, flying.Height).ShouldBe((128, 256));
        flying.Bgra.Length.ShouldBe(128 * 256 * 4);
        flying.OpaqueBounds.Top.ShouldBeLessThan(32);
        flying.OpaqueBounds.Bottom.ShouldBe(128 + ground.OpaqueBounds.Bottom);
    }
}
