using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class PropSpritesTests
{
    [Theory]
    [InlineData(64)]
    [InlineData(128)]
    public void Bowl_empty_and_full_differ_and_are_bottom_anchored(int size)
    {
        var e = PropSprites.Bowl(size, full: false);
        var f = PropSprites.Bowl(size, full: true);
        e.Width.ShouldBe(size);
        e.Height.ShouldBe(size);
        e.Bgra.AsSpan().SequenceEqual(f.Bgra).ShouldBeFalse();
        foreach (var fr in new[] { e, f })
        {
            fr.OpaqueBounds.Left.ShouldBeGreaterThanOrEqualTo(0);
            fr.OpaqueBounds.Right.ShouldBeLessThanOrEqualTo(size);
            fr.OpaqueBounds.Bottom.ShouldBeGreaterThanOrEqualTo(size - 2);
            fr.OpaqueBounds.Bottom.ShouldBeLessThanOrEqualTo(size);
        }
    }

    [Fact]
    public void House_covers_most_of_width()
    {
        var h = PropSprites.House(64, occupied: false);
        (h.OpaqueBounds.Right - h.OpaqueBounds.Left).ShouldBeGreaterThanOrEqualTo(48);
        h.OpaqueBounds.Bottom.ShouldBeGreaterThanOrEqualTo(62);
    }

    [Fact]
    public void House_occupied_differs_only_in_the_Zz_and_doorway_regions()
    {
        // Owner feedback: the sleeping head now shows in the doorway (x 22..42, y 42..64) besides the Zz (top right).
        var p = PropSprites.House(64, occupied: false);
        var o = PropSprites.House(64, occupied: true);
        int zz = 0, door = 0;
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                var i = (y * 64 + x) * 4;
                if (p.Bgra.AsSpan(i, 4).SequenceEqual(o.Bgra.AsSpan(i, 4))) continue;
                if (x >= 36 && y <= 16) zz++;
                else if (x >= 22 && x <= 42 && y >= 42) door++;
                else throw new Xunit.Sdk.XunitException($"unexpected change at ({x},{y})");
            }
        zz.ShouldBeGreaterThan(0);
        door.ShouldBeGreaterThan(40);
    }

    [Fact]
    public void Same_key_is_cached_and_sizes_differ()
    {
        ReferenceEquals(PropSprites.Bowl(64, true), PropSprites.Bowl(64, true)).ShouldBeTrue();
        ReferenceEquals(PropSprites.House(64, false), PropSprites.House(64, false)).ShouldBeTrue();
        ReferenceEquals(PropSprites.Bowl(64, true), PropSprites.Bowl(128, true)).ShouldBeFalse();
    }

    [Fact]
    public void Pixels_are_premultiplied()
    {
        foreach (var f in new[] { PropSprites.House(64, true), PropSprites.Bowl(64, true), PropSprites.Bowl(128, false) })
            for (var i = 0; i < f.Width * f.Height * 4; i += 4)
            {
                var a = f.Bgra[i + 3];
                f.Bgra[i].ShouldBeLessThanOrEqualTo(a);
                f.Bgra[i + 1].ShouldBeLessThanOrEqualTo(a);
                f.Bgra[i + 2].ShouldBeLessThanOrEqualTo(a);
            }
    }

    [Fact]
    public void Tiny_size_is_clamped_to_16()
    {
        var f = PropSprites.House(4, false);
        f.Width.ShouldBe(16);
        f.Height.ShouldBe(16);
    }
}
