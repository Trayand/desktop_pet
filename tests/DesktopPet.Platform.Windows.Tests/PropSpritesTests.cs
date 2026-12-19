using DesktopPet.Core;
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

    [Theory]
    [InlineData(HouseGuest.Hamster)]
    [InlineData(HouseGuest.Dog)]
    [InlineData(HouseGuest.Gecko)]
    [InlineData(HouseGuest.Goose)]
    [InlineData(HouseGuest.Fox)]
    [InlineData(HouseGuest.RedPanda)]
    [InlineData(HouseGuest.Panda)]
    [InlineData(HouseGuest.Monkey)]
    [InlineData(HouseGuest.Capybara)]
    [InlineData(HouseGuest.Hedgehog)]
    [InlineData(HouseGuest.Sheep)]
    [InlineData(HouseGuest.Otter)]
    [InlineData(HouseGuest.Axolotl)]
    [InlineData(HouseGuest.Dragon)]
    [InlineData(HouseGuest.Snake)]
    public void Each_species_head_stays_in_the_doorway_and_differs_from_the_cat(HouseGuest guest)
    {
        var empty = PropSprites.House(64, occupied: false);
        var cat = PropSprites.House(64, occupied: true, HouseGuest.Cat);
        var g = PropSprites.House(64, occupied: true, guest);
        int door = 0, fromCat = 0;
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                var i = (y * 64 + x) * 4;
                if (!cat.Bgra.AsSpan(i, 4).SequenceEqual(g.Bgra.AsSpan(i, 4))) fromCat++;
                if (empty.Bgra.AsSpan(i, 4).SequenceEqual(g.Bgra.AsSpan(i, 4))) continue;
                if (x >= 36 && y <= 16) continue; // Zz
                if (x >= 22 && x <= 42 && y >= 42) door++;
                else throw new Xunit.Sdk.XunitException($"unexpected change at ({x},{y})");
            }
        door.ShouldBeGreaterThan(40);
        fromCat.ShouldBeGreaterThan(20);
    }

    [Fact]
    public void A_skin_pack_guest_shows_only_the_Zz_and_no_head()
    {
        var empty = PropSprites.House(64, occupied: false);
        var other = PropSprites.House(64, occupied: true, HouseGuest.Other);
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                var i = (y * 64 + x) * 4;
                if (!empty.Bgra.AsSpan(i, 4).SequenceEqual(other.Bgra.AsSpan(i, 4)))
                    (x >= 36 && y <= 16).ShouldBeTrue($"change outside the Zz at ({x},{y})");
            }
    }

    [Fact]
    public void The_empty_house_ignores_the_guest()
    {
        ReferenceEquals(PropSprites.House(64, false, HouseGuest.Dog), PropSprites.House(64, false)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null, HouseGuest.Cat)]
    [InlineData("", HouseGuest.Cat)]
    [InlineData("builtin:hamster", HouseGuest.Hamster)]
    [InlineData("builtin:dog", HouseGuest.Dog)]
    [InlineData("builtin:gecko", HouseGuest.Gecko)]
    [InlineData("builtin:goose", HouseGuest.Goose)]
    [InlineData("builtin:fox", HouseGuest.Fox)]
    [InlineData("builtin:redpanda", HouseGuest.RedPanda)]
    [InlineData("builtin:panda", HouseGuest.Panda)]
    [InlineData("builtin:monkey", HouseGuest.Monkey)]
    [InlineData("builtin:capybara", HouseGuest.Capybara)]
    [InlineData("builtin:hedgehog", HouseGuest.Hedgehog)]
    [InlineData("builtin:sheep", HouseGuest.Sheep)]
    [InlineData("builtin:otter", HouseGuest.Otter)]
    [InlineData("builtin:axolotl", HouseGuest.Axolotl)]
    [InlineData("builtin:dragon", HouseGuest.Dragon)]
    [InlineData("builtin:snake", HouseGuest.Snake)]
    [InlineData("my-pack", HouseGuest.Other)]
    [InlineData("builtin:unknown", HouseGuest.Other)]
    public void Skin_names_map_to_the_doorway_head(string? skin, HouseGuest expected) =>
        HouseGuests.ForSkin(skin).ShouldBe(expected);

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
