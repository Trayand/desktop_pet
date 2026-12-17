using DesktopPet.Core.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class MouthAnchorTests
{
    private const int W = 20, H = 20;

    /// <summary>A side-on "pet" facing right: body rows 8..15 x 2..15, head rows 3..7 x 10..17, a front paw on row 19 out to x 19.</summary>
    private static byte[] Pet(byte alpha = 255)
    {
        var b = new byte[W * H * 4];
        void Px(int x, int y, byte a) => b[(y * W + x) * 4 + 3] = a;
        for (var y = 8; y < 16; y++) for (var x = 2; x < 16; x++) Px(x, y, alpha);
        for (var y = 3; y < 8; y++) for (var x = 10; x < 18; x++) Px(x, y, alpha);
        for (var y = 16; y < 20; y++) Px(14, y, alpha);
        Px(19, 19, alpha); // a paw further forward than the head, but below the head band
        Px(18, 4, 40);     // a soft whisker pixel: ignored
        return b;
    }

    private static PxRect Bounds => new(2, 3, 20, 20);

    private static byte[] Mirror(byte[] src)
    {
        var d = new byte[src.Length];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                for (var c = 0; c < 4; c++) d[(y * W + (W - 1 - x)) * 4 + c] = src[(y * W + x) * 4 + c];
        return d;
    }

    [Fact]
    public void Facing_right_the_mouth_is_the_front_of_the_head_not_the_paw_or_a_whisker()
    {
        var m = MouthAnchor.Locate(Pet(), W, H, Bounds, facesLeft: false);
        m.ShouldNotBeNull();
        m.Value.X.ShouldBe(17);
        m.Value.Y.ShouldBeInRange(3, 7);
    }

    [Fact]
    public void Facing_left_mirrors_exactly()
    {
        var right = MouthAnchor.Locate(Pet(), W, H, Bounds, facesLeft: false)!.Value;
        var left = MouthAnchor.Locate(Mirror(Pet()), W, H, new PxRect(0, 3, 18, 20), facesLeft: true)!.Value;
        left.X.ShouldBe(W - 1 - right.X);
        left.Y.ShouldBe(right.Y);
    }

    [Fact]
    public void Empty_or_broken_input_gives_no_mouth()
    {
        MouthAnchor.Locate(new byte[W * H * 4], W, H, new PxRect(0, 0, W, H), false).ShouldBeNull();
        MouthAnchor.Locate(new byte[W * H * 4], W, H, default, false).ShouldBeNull();
        MouthAnchor.Locate(new byte[10], W, H, Bounds, false).ShouldBeNull();
        MouthAnchor.Locate(Pet(alpha: 50), W, H, Bounds, false).ShouldBeNull(); // only soft pixels
    }

    [Fact]
    public void Bounds_outside_the_frame_are_clamped()
    {
        MouthAnchor.Locate(Pet(), W, H, new PxRect(-50, -50, 500, 500), false).ShouldNotBeNull();
    }

    // ---- ADR-0012 ----

    private static void Px(byte[] b, int x, int y, byte a = 255) => b[(y * W + x) * 4 + 3] = a;

    [Fact]
    public void A_loose_stroke_ahead_of_the_face_is_not_the_mouth()
    {
        var b = Pet();
        Px(b, 19, 5); // a whisker stroke (or a sparkle, a "!") not touching the head, further forward than the nose
        Px(b, 19, 0); Px(b, 18, 0); // and a mark above the head, which widens the opaque bounds
        var m = MouthAnchor.Locate(b, W, H, new PxRect(2, 0, 20, 20), facesLeft: false)!.Value;
        m.X.ShouldBe(17);
        m.Y.ShouldBeInRange(3, 7);
    }

    [Fact]
    public void A_species_band_skips_ears_that_lean_ahead_of_the_nose()
    {
        var b = Pet();
        // An ear: rows 0..2, leaning forward to x 19, joined to the head.
        Px(b, 16, 2); Px(b, 17, 1); Px(b, 18, 0); Px(b, 19, 0);
        var m = MouthAnchor.Locate(b, W, H, new PxRect(2, 0, 20, 20), false, new MouthBand(0.2, 0.5))!.Value;
        m.X.ShouldBe(17); // below the ear: the nose
        m.Y.ShouldBeInRange(3, 7);
    }

    [Fact]
    public void Head_crown_keeps_a_wing_spread_ahead_of_the_face_out()
    {
        var b = new byte[W * H * 4];
        for (var y = 2; y < 18; y++) for (var x = 6; x < 14; x++) Px(b, x, y); // a front-facing body, head on top
        for (var x = 14; x < 20; x++) Px(b, x, 6); // a wing held out at face height
        MouthAnchor.Locate(b, W, H, new PxRect(6, 2, 20, 18), false)!.Value.X.ShouldBe(19);
        MouthAnchor.Locate(b, W, H, new PxRect(6, 2, 20, 18), false, new MouthBand(0, 0.45, HeadCrown: 0.2))!.Value.X.ShouldBe(13);
    }

    [Fact]
    public void The_mouth_is_always_a_body_pixel_even_on_an_open_jaw()
    {
        var b = new byte[W * H * 4];
        for (var y = 4; y < 16; y++) for (var x = 2; x < 12; x++) Px(b, x, y);
        for (var x = 12; x < 16; x++) { Px(b, x, 4); Px(b, x, 9); } // upper and lower jaw, open: the mean row (6-7) is a gap
        Px(b, 15, 5); Px(b, 15, 8);
        var m = MouthAnchor.Locate(b, W, H, new PxRect(2, 4, 16, 16), false)!.Value;
        m.X.ShouldBe(15);
        b[(m.Y * W + m.X) * 4 + 3].ShouldBe((byte)255);
    }

    [Fact]
    public void Band_overrides_only_for_the_species_that_need_them()
    {
        foreach (var g in Enum.GetValues<HouseGuest>())
        {
            var band = MouthAnchor.BandFor(g);
            if (g is HouseGuest.Rabbit or HouseGuest.Elephant or HouseGuest.Penguin or HouseGuest.Owl) band.ShouldNotBe(MouthBand.Default, g.ToString());
            else band.ShouldBe(MouthBand.Default, g.ToString());
        }
    }

    [Fact]
    public void Steady_is_the_mean_of_the_frames_that_have_a_mouth()
    {
        MouthAnchor.Steady(new PxPoint?[] { new(10, 20), null, new(14, 24) }).ShouldBe(new PxPoint(12, 22));
        MouthAnchor.Steady(new PxPoint?[] { null }).ShouldBeNull();
        MouthAnchor.Steady(Array.Empty<PxPoint?>()).ShouldBeNull();
    }
}
