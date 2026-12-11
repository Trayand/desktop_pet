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
}
