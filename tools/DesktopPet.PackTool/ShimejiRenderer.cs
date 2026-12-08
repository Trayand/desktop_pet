using System.Runtime.InteropServices;
using DesktopPet.Core.Packs.Shimeji;
using SkiaSharp;

namespace DesktopPet.PackTool;

/// <summary>A decoded source image: unpremultiplied BGRA, rows without padding.</summary>
public sealed record SourceImage(int Width, int Height, byte[] Bgra);

/// <summary>Either an image or the reason the bytes were refused.</summary>
public sealed record SourceDecode(SourceImage? Image, string? Problem);

/// <summary>One 64 x 64 output frame, unpremultiplied BGRA with alpha 0 or 255. Clipped: opaque art did not fit.</summary>
public sealed record RenderedFrame(byte[] Bgra, bool Clipped);

/// <summary>
/// Pixel work of the import (D-09, D-11, D-12): bounded strict decode, bottom-centre anchoring, nearest-neighbour
/// halving of large art and an alpha threshold.
/// </summary>
public static class ShimejiRenderer
{
    private const int Size = ShimejiConstants.OutputFrameSize;
    private const int MaxAnchor = 1024;

    /// <summary>Accepts a complete PNG of at most 128 x 128. The header is checked before any pixel memory is allocated.</summary>
    public static SourceDecode Decode(byte[] bytes)
    {
        const string NotPng = "not a readable PNG image";
        if (bytes.Length == 0) return new(null, NotPng);

        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat != SKEncodedImageFormat.Png) return new(null, NotPng);

        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width < 1 || height < 1 || width > ShimejiConstants.MaxPngSide || height > ShimejiConstants.MaxPngSide)
            return new(null, $"image is {width} x {height}; each side must be 1 to {ShimejiConstants.MaxPngSide}");

        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
        if (result != SKCodecResult.Success) return new(null, $"PNG could not be fully decoded ({result})");

        var bgra = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
            Marshal.Copy(bitmap.GetPixels() + y * bitmap.RowBytes, bgra, y * width * 4, width * 4);
        return new(new SourceImage(width, height, bgra), null);
    }

    /// <summary>One factor for a whole import, so every frame keeps the same proportions.</summary>
    public static int ScaleFactor(IEnumerable<SourceImage> used) =>
        used.Any(i => i.Width > Size || i.Height > Size) ? 2 : 1;

    /// <summary>
    /// Places the anchor at the bottom-centre of the output frame, taking every <paramref name="factor"/>th source pixel.
    /// The lowest row sampled is the one just above the anchor, so feet stay on the floor row.
    /// </summary>
    public static RenderedFrame Render(SourceImage image, int? anchorX, int? anchorY, int factor)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfLessThan(factor, 1);
        var ax = Math.Clamp(anchorX ?? image.Width / 2, -MaxAnchor, MaxAnchor);
        var ay = Math.Clamp(anchorY ?? image.Height, -MaxAnchor, MaxAnchor);

        var output = new byte[Size * Size * 4];
        for (var oy = 0; oy < Size; oy++)
        {
            var sy = ay + (oy - Size) * factor + (factor - 1);
            if (sy < 0 || sy >= image.Height) continue;
            for (var ox = 0; ox < Size; ox++)
            {
                var sx = ax + (ox - Size / 2) * factor;
                if (sx < 0 || sx >= image.Width) continue;
                var source = (sy * image.Width + sx) * 4;
                if (image.Bgra[source + 3] < ShimejiConstants.AlphaThreshold) continue;
                var target = (oy * Size + ox) * 4;
                image.Bgra.AsSpan(source, 3).CopyTo(output.AsSpan(target, 3));
                output[target + 3] = 255;
            }
        }
        return new RenderedFrame(output, IsClipped(image, ax, ay, factor));
    }

    /// <summary>One horizontal strip of frames, 64 high.</summary>
    public static byte[] EncodeStrip(IReadOnlyList<RenderedFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentOutOfRangeException.ThrowIfZero(frames.Count);
        using var bitmap = new SKBitmap(new SKImageInfo(Size * frames.Count, Size, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        for (var i = 0; i < frames.Count; i++)
            for (var y = 0; y < Size; y++)
                Marshal.Copy(frames[i].Bgra, y * Size * 4, bitmap.GetPixels() + y * bitmap.RowBytes + i * Size * 4, Size * 4);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("the strip could not be encoded");
        return data.ToArray();
    }

    private static bool IsClipped(SourceImage image, int ax, int ay, int factor)
    {
        int left = ax - Size / 2 * factor, right = ax + Size / 2 * factor, top = ay - Size * factor;
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                if (image.Bgra[(y * image.Width + x) * 4 + 3] >= ShimejiConstants.AlphaThreshold
                    && (x < left || x >= right || y < top || y >= ay))
                    return true;
        return false;
    }
}
