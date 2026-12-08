// Build-time review preview (09-09, D-19): every frame of every PackSpec strip on one PNG, 64 px frames, 16 per row,
// a 10 px band above each strip. Preview artefact only: never loaded at runtime, never committed under assets/.
// The band is unlabelled (no pixel font); consecutive bands alternate shade and a bar in the band is
// 4 px per frame, so strip boundaries and lengths are readable in PackSpec order.
using SkiaSharp;

namespace ArtGen.Core;

public static class ContactSheet
{
    public const int FrameSize = 64, PerRow = 16, LabelBand = 10;

    /// <summary>Decoded size of the sheet: width 16 frames, height = per strip a 10 px band plus its frame rows.</summary>
    public static (int Width, int Height) Size()
    {
        var h = 0;
        foreach (var s in PackSpec.Strips) h += LabelBand + (s.Frames + PerRow - 1) / PerRow * FrameSize;
        return (PerRow * FrameSize, h);
    }

    public static byte[] Render()
    {
        var (w, h) = Size();
        using var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Erase(new SKColor(0x80, 0x80, 0x80));
        var y0 = 0;
        for (var si = 0; si < PackSpec.Strips.Count; si++)
        {
            var strip = PackSpec.Strips[si];
            var band = si % 2 == 0 ? new SKColor(0x30, 0x30, 0x38) : new SKColor(0x58, 0x58, 0x60);
            for (var y = 0; y < LabelBand; y++) for (var x = 0; x < w; x++) bmp.SetPixel(x, y0 + y, band);
            for (var y = 2; y < LabelBand - 2; y++) for (var x = 0; x < strip.Frames * 4 && x < w; x++) bmp.SetPixel(x, y0 + y, new SKColor(0xF0, 0xF0, 0xF0));
            var frames = PackSpec.FramesFor(strip.Name);
            for (var i = 0; i < frames.Count; i++)
            {
                var ox = i % PerRow * FrameSize;
                var oy = y0 + LabelBand + i / PerRow * FrameSize;
                var rows = frames[i];
                for (var y = 0; y < 32; y++)
                    for (var x = 0; x < 32; x++)
                    {
                        var c = rows[y][x];
                        if (c == '.') continue;
                        var col = new SKColor(GridArt.Palette[c]);
                        for (var dy = 0; dy < 2; dy++) for (var dx = 0; dx < 2; dx++) bmp.SetPixel(ox + x * 2 + dx, oy + y * 2 + dy, col);
                    }
            }
            y0 += LabelBand + (strip.Frames + PerRow - 1) / PerRow * FrameSize;
        }
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>Library entry point of the exe flag: writes exactly the given file.</summary>
    public static void WriteTo(string path) => File.WriteAllBytes(path, Render());
}
