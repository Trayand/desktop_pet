using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static class FrameLoader
{
    /// <summary>Decodes a PNG and scales it nearest-neighbor to premultiplied BGRA.</summary>
    public static FrameBuffer Load(string pngPath, double scale)
    {
        if (!File.Exists(pngPath)) throw new FileNotFoundException("Pet art file not found", pngPath);

        using var src = SKBitmap.Decode(pngPath)
            ?? throw new InvalidDataException("Could not decode " + pngPath);

        var w = Math.Max(1, (int)Math.Round(src.Width * scale));
        var h = Math.Max(1, (int)Math.Round(src.Height * scale));
        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);

        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        using var img = SKImage.FromBitmap(src);
        using var paint = new SKPaint();
        canvas.DrawImage(img, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None), paint);
        canvas.Flush();

        var bytes = new byte[w * h * 4];
        using var pixmap = surface.PeekPixels();
        System.Runtime.InteropServices.Marshal.Copy(pixmap.GetPixels(), bytes, 0, bytes.Length);
        return new FrameBuffer { Width = w, Height = h, Bgra = bytes, OpaqueBounds = ComputeOpaqueBounds(bytes, w, h) };
    }

    /// <summary>
    /// Slices a horizontal strip into frameWidth x frameHeight frames, scaled nearest-neighbor, optionally mirrored.
    /// Re-checks size and dimensions against PackLimits (TOCTOU / bomb guard, T-02-21/22).
    /// </summary>
    public static FrameBuffer[] LoadStrip(string pngPath, int frameWidth, int frameHeight, int expectedFrames, double scale, bool mirror)
    {
        if (!File.Exists(pngPath)) throw new FileNotFoundException("Pet art file not found", pngPath);
        if (new FileInfo(pngPath).Length > DesktopPet.Core.Packs.PackLimits.MaxFileBytes)
            throw new InvalidDataException("Pack art file too large: " + pngPath);
        if (frameWidth <= 0 || frameHeight <= 0) throw new InvalidDataException("Invalid frame size");

        using var src = DecodeStrict(pngPath);

        if (src.Height != frameHeight || src.Width % frameWidth != 0 || src.Width > DesktopPet.Core.Packs.PackLimits.MaxSheetWidth)
            throw new InvalidDataException("Strip dimensions do not match the manifest: " + pngPath);
        var count = src.Width / frameWidth;
        if (count < 1 || count > DesktopPet.Core.Packs.PackLimits.MaxFramesPerAnimation || count != expectedFrames)
            throw new InvalidDataException("Strip frame count does not match the validated count: " + pngPath);

        var w = Math.Max(1, (int)Math.Round(frameWidth * scale));
        var h = Math.Max(1, (int)Math.Round(frameHeight * scale));
        var frames = new FrameBuffer[count];
        using var img = SKImage.FromBitmap(src);
        for (var i = 0; i < count; i++)
            frames[i] = Render(img, new SKRect(i * frameWidth, 0, (i + 1) * frameWidth, frameHeight), w, h, mirror);
        return frames;
    }

    /// <summary>The first frame of a strip at 1x, with the same size guards as <see cref="LoadStrip"/> (ADR 0021).</summary>
    public static FrameBuffer LoadFirstFrame(string pngPath, int frameWidth, int frameHeight)
    {
        if (!File.Exists(pngPath)) throw new FileNotFoundException("Pet art file not found", pngPath);
        if (new FileInfo(pngPath).Length > DesktopPet.Core.Packs.PackLimits.MaxFileBytes)
            throw new InvalidDataException("Pack art file too large: " + pngPath);
        using var src = DecodeStrict(pngPath);
        if (frameWidth <= 0 || frameWidth > src.Width || src.Height != frameHeight)
            throw new InvalidDataException("Strip dimensions do not match the manifest: " + pngPath);
        using var img = SKImage.FromBitmap(src);
        return Render(img, new SKRect(0, 0, frameWidth, frameHeight), frameWidth, frameHeight, mirror: false);
    }

    /// <summary>
    /// Row-wise BGRA reverse into a NEW buffer, with OpaqueBounds mirrored (D-16, D-14). Pixel values are only moved,
    /// never recomputed, so alpha stays 0 or 255.
    /// </summary>
    public static FrameBuffer FlipHorizontal(FrameBuffer src)
    {
        ArgumentNullException.ThrowIfNull(src);
        int w = src.Width, h = src.Height;
        var dst = new byte[src.Bgra.Length];
        var s = src.Bgra.AsSpan();
        var d = dst.AsSpan();
        for (var y = 0; y < h; y++)
        {
            var row = y * w * 4;
            for (var x = 0; x < w; x++)
                s.Slice(row + x * 4, 4).CopyTo(d.Slice(row + (w - 1 - x) * 4, 4));
        }
        var b = src.OpaqueBounds;
        var bounds = b.Right <= b.Left || b.Bottom <= b.Top ? b : new DesktopPet.Core.PxRect(w - b.Right, b.Top, w - b.Left, b.Bottom);
        return new FrameBuffer { Width = w, Height = h, Bgra = dst, OpaqueBounds = bounds };
    }

    /// <summary>Decodes fully or throws: SKBitmap.Decode tolerates truncated PNGs, so use the codec and require Success.</summary>
    private static SKBitmap DecodeStrict(string pngPath)
    {
        using var codec = SKCodec.Create(pngPath)
            ?? throw new InvalidDataException("Could not decode " + pngPath);
        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || info.Width > DesktopPet.Core.Packs.PackLimits.MaxSheetWidth
            || info.Height > DesktopPet.Core.Packs.PackLimits.MaxFrameSize)
            throw new InvalidDataException("Image dimensions exceed pack limits: " + pngPath);
        var bmp = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        var result = codec.GetPixels(bmp.Info, bmp.GetPixels());
        if (result != SKCodecResult.Success)
        {
            bmp.Dispose();
            throw new InvalidDataException("Could not fully decode " + pngPath + " (" + result + ")");
        }
        return bmp;
    }

    private static FrameBuffer Render(SKImage img, SKRect source, int w, int h, bool mirror)
    {
        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        if (mirror) canvas.Scale(-1, 1, w / 2f, 0);
        using var paint = new SKPaint { IsAntialias = false };
        canvas.DrawImage(img, source, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None), paint);
        canvas.Flush();

        var bytes = new byte[w * h * 4];
        using var pixmap = surface.PeekPixels();
        System.Runtime.InteropServices.Marshal.Copy(pixmap.GetPixels(), bytes, 0, bytes.Length);
        return new FrameBuffer { Width = w, Height = h, Bgra = bytes, OpaqueBounds = ComputeOpaqueBounds(bytes, w, h) };
    }

    private static DesktopPet.Core.PxRect ComputeOpaqueBounds(byte[] bgra, int w, int h)
    {
        int l = w, t = h, r = 0, b = 0;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (bgra[(y * w + x) * 4 + 3] != 0)
                {
                    if (x < l) l = x;
                    if (x + 1 > r) r = x + 1;
                    if (y < t) t = y;
                    if (y + 1 > b) b = y + 1;
                }
        return r == 0 ? default : new DesktopPet.Core.PxRect(l, t, r, b);
    }
}
