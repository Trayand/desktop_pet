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

    // ADR 0015: a regrowing bunch keeps the frame size; the bunch grows with each balloon.
    [Fact]
    public void Every_balloon_count_has_the_same_size_and_more_balloons_cover_more()
    {
        var ground = PropSprites.House(128, false);
        var last = -1;
        for (var n = 0; n <= PropSprites.FullBunch; n++)
        {
            var f = PropSprites.BalloonHouse(128, false, HouseGuest.Cat, n);
            (f.Width, f.Height).ShouldBe((128, 256));
            f.OpaqueBounds.Bottom.ShouldBe(128 + ground.OpaqueBounds.Bottom);
            var area = Opaque(f, 0, 128);
            area.ShouldBeGreaterThan(last);
            last = area;
        }
        Opaque(PropSprites.BalloonHouse(128, false, HouseGuest.Cat, 0), 0, 120).ShouldBe(0); // nothing above the house
        PropSprites.BalloonHouse(128, false).ShouldBeSameAs(PropSprites.BalloonHouse(128, false, HouseGuest.Cat, 5));
        PropSprites.BalloonHouse(128, false, HouseGuest.Cat, 9).ShouldBeSameAs(PropSprites.BalloonHouse(128, false, HouseGuest.Cat, 5));
    }

    [Fact]
    public void The_pop_frame_matches_the_balloon_house_and_shows_a_burst_not_a_bunch()
    {
        var pop = PropSprites.BalloonPop(128);
        var full = PropSprites.BalloonHouse(128, false);
        (pop.Width, pop.Height).ShouldBe((128, 256));
        pop.OpaqueBounds.Bottom.ShouldBe(full.OpaqueBounds.Bottom);
        var burst = Opaque(pop, 0, 120);
        burst.ShouldBeGreaterThan(0);
        burst.ShouldBeLessThan(Opaque(full, 0, 120) / 2);
        PropSprites.BalloonPop(128).ShouldBeSameAs(pop);
    }

    private static int Opaque(FrameBuffer f, int y0, int y1)
    {
        var n = 0;
        for (var y = y0; y < y1; y++)
            for (var x = 0; x < f.Width; x++)
                if (f.Bgra[(y * f.Width + x) * 4 + 3] != 0) n++;
        return n;
    }
}
