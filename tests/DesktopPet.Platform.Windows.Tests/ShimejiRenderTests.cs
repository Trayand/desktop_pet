using DesktopPet.PackTool;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public sealed class ShimejiRenderTests : IDisposable
{
    private readonly string _dir = PackFixtures.NewTempDir();

    public void Dispose() => PackFixtures.Delete(_dir);

    private static SourceImage Image(int width, int height, params (int X, int Y, byte Alpha)[] pixels)
    {
        var bgra = new byte[width * height * 4];
        foreach (var (x, y, alpha) in pixels)
            new byte[] { 10, 20, 30, alpha }.CopyTo(bgra, (y * width + x) * 4);
        return new SourceImage(width, height, bgra);
    }

    private static (int X, int Y, byte Alpha)[] Row(int y, int fromX, int toX) =>
        Enumerable.Range(fromX, toX - fromX).Select(x => (x, y, (byte)255)).ToArray();

    private static byte[] Pixel(RenderedFrame frame, int x, int y) => frame.Bgra.AsSpan((y * 64 + x) * 4, 4).ToArray();

    private static List<(int X, int Y)> Opaque(RenderedFrame frame) =>
        Enumerable.Range(0, 64 * 64).Where(i => frame.Bgra[i * 4 + 3] != 0).Select(i => (i % 64, i / 64)).ToList();

    private byte[] Png(int width, int height, Func<int, int, SKColor>? pixel = null)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".png");
        PackFixtures.WritePng(path, width, height, pixel);
        return File.ReadAllBytes(path);
    }

    [Fact]
    public void Large_source_is_halved_and_its_bottom_row_lands_on_the_floor_row()
    {
        var frame = ShimejiRenderer.Render(Image(128, 128, Row(127, 40, 60)), 64, 128, 2);

        frame.Bgra.Length.ShouldBe(64 * 64 * 4);
        // sx = 64 + (ox - 32) * 2, so source columns 40..59 are output columns 20..29.
        Opaque(frame).ShouldBe(Enumerable.Range(20, 10).Select(x => (x, 63)).ToList());
        Pixel(frame, 20, 63).ShouldBe(new byte[] { 10, 20, 30, 255 });
        frame.Clipped.ShouldBeFalse();
    }

    [Fact]
    public void Small_source_is_copied_one_to_one_with_feet_on_the_floor_row()
    {
        var frame = ShimejiRenderer.Render(Image(40, 40, (0, 0, 255), (21, 39, 255)), 20, 40, 1);

        Opaque(frame).ShouldBe(new[] { (12, 24), (33, 63) });
        frame.Clipped.ShouldBeFalse();
    }

    [Theory]
    [InlineData(new[] { 40, 64 }, 1)]
    [InlineData(new[] { 64, 65 }, 2)]
    [InlineData(new[] { 128, 8 }, 2)]
    public void Scale_factor_is_two_only_when_a_used_image_has_a_side_above_64(int[] sides, int factor)
    {
        ShimejiRenderer.ScaleFactor(sides.Select(s => Image(s, 8))).ShouldBe(factor);
        ShimejiRenderer.ScaleFactor(sides.Select(s => Image(8, s))).ShouldBe(factor);
    }

    [Fact]
    public void Alpha_is_thresholded_at_128()
    {
        var frame = ShimejiRenderer.Render(Image(2, 1, (0, 0, 127), (1, 0, 128)), 1, 1, 1);

        Pixel(frame, 31, 63).ShouldBe(new byte[] { 0, 0, 0, 0 });
        Pixel(frame, 32, 63).ShouldBe(new byte[] { 10, 20, 30, 255 });
        Enumerable.Range(0, 64 * 64).Select(i => frame.Bgra[i * 4 + 3]).Distinct().Order().ShouldBe(new byte[] { 0, 255 });
    }

    [Fact]
    public void Missing_anchor_is_bottom_centre()
    {
        var frame = ShimejiRenderer.Render(Image(10, 20, (5, 19, 255)), null, null, 1);

        Opaque(frame).ShouldBe(new[] { (32, 63) });
    }

    // Anchor (50,100) at 1x: the window is x 18..81 and y 36..99.
    [Theory]
    [InlineData(17, 50, true)]
    [InlineData(18, 50, false)]
    [InlineData(81, 50, false)]
    [InlineData(82, 50, true)]
    [InlineData(50, 35, true)]
    [InlineData(50, 36, false)]
    [InlineData(50, 99, false)]
    [InlineData(50, 100, true)]
    public void Opaque_pixels_outside_the_window_are_reported(int x, int y, bool clipped)
    {
        ShimejiRenderer.Render(Image(128, 128, (x, y, 255)), 50, 100, 1).Clipped.ShouldBe(clipped);
    }

    [Fact]
    public void Transparent_pixels_outside_the_window_are_not_clipping()
    {
        ShimejiRenderer.Render(Image(128, 128, (0, 0, 127)), 100, 100, 1).Clipped.ShouldBeFalse();
    }

    [Theory]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(int.MinValue, int.MinValue)]
    public void Wild_anchors_are_clamped_and_leave_an_empty_clipped_frame(int x, int y)
    {
        var frame = ShimejiRenderer.Render(Image(8, 8, (4, 4, 255)), x, y, 2);

        Opaque(frame).ShouldBeEmpty();
        frame.Clipped.ShouldBeTrue();
    }

    [Fact]
    public void Decode_returns_unpremultiplied_bgra()
    {
        var bytes = Png(3, 2, (x, y) => x == 1 && y == 1 ? new SKColor(200, 100, 50, 255) : new SKColor(0, 0, 0, 0));

        var decoded = ShimejiRenderer.Decode(bytes);

        decoded.Problem.ShouldBeNull();
        var image = decoded.Image.ShouldNotBeNull();
        (image.Width, image.Height).ShouldBe((3, 2));
        image.Bgra.AsSpan((1 * 3 + 1) * 4, 4).ToArray().ShouldBe(new byte[] { 50, 100, 200, 255 });
        image.Bgra[3].ShouldBe((byte)0);
    }

    [Theory]
    [InlineData(129, 10)]
    [InlineData(10, 129)]
    public void Oversized_images_are_refused_by_their_header(int width, int height)
    {
        var decoded = ShimejiRenderer.Decode(Png(width, height));

        decoded.Image.ShouldBeNull();
        decoded.Problem.ShouldNotBeNull().ShouldContain($"{width} x {height}");
    }

    [Fact]
    public void Largest_allowed_image_decodes() => ShimejiRenderer.Decode(Png(128, 128)).Image.ShouldNotBeNull();

    [Fact]
    public void Truncated_png_is_refused()
    {
        var bytes = Png(64, 64);

        var decoded = ShimejiRenderer.Decode(bytes[..(bytes.Length / 2)]);

        decoded.Image.ShouldBeNull();
        decoded.Problem.ShouldNotBeNull().ShouldContain("decoded");
    }

    [Fact]
    public void Non_png_bytes_are_refused()
    {
        // A 1 x 1 GIF written by hand: a real image, but not a PNG.
        var gif = Convert.FromBase64String("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");
        foreach (var bytes in new[] { gif, "not an image"u8.ToArray(), Array.Empty<byte>() })
        {
            var decoded = ShimejiRenderer.Decode(bytes);
            decoded.Image.ShouldBeNull();
            decoded.Problem.ShouldNotBeNull().ShouldContain("PNG");
        }
    }

    [Fact]
    public void Strip_is_one_horizontal_png_with_the_frames_in_order()
    {
        var first = ShimejiRenderer.Render(Image(1, 1, (0, 0, 255)), 1, 1, 1);
        var second = ShimejiRenderer.Render(Image(1, 1, (0, 0, 255)), 0, 1, 1);
        var path = Path.Combine(_dir, "strip.png");

        File.WriteAllBytes(path, ShimejiRenderer.EncodeStrip(new[] { first, second }));

        var frames = FrameLoader.LoadStrip(path, 64, 64, 2, scale: 1.0, mirror: false);
        frames[0].Bgra.ShouldBe(first.Bgra);
        frames[1].Bgra.ShouldBe(second.Bgra);
    }
}
