using System.Collections.Concurrent;
using DesktopPet.Core;
using SkiaSharp;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Code-drawn house and bowl frames (D-21): original art, no asset files. Drawn in a 64-unit space scaled to the
/// requested pixel size and bottom-anchored (the bottom edge is the feet line, D-11). Cached per (kind, state, size).
/// </summary>
public static class PropSprites
{
    private const int MinSize = 16;
    private static readonly ConcurrentDictionary<(PropKind Kind, bool State, int Size), FrameBuffer> s_cache = new();

    public static FrameBuffer House(int sizePx, bool occupied)
    {
        var s = Math.Max(MinSize, sizePx);
        return s_cache.GetOrAdd((PropKind.House, occupied, s), k => Render(k.Size, c => DrawHouse(c, occupied)));
    }

    public static FrameBuffer Bowl(int sizePx, bool full)
    {
        var s = Math.Max(MinSize, sizePx);
        return s_cache.GetOrAdd((PropKind.Bowl, full, s), k => Render(k.Size, c => DrawBowl(c, full)));
    }

    private static FrameBuffer Render(int size, Action<SKCanvas> draw)
    {
        var info = new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(size / 64f);
        draw(canvas);
        canvas.Flush();
        var bytes = new byte[size * size * 4];
        using var pixmap = surface.PeekPixels();
        System.Runtime.InteropServices.Marshal.Copy(pixmap.GetPixels(), bytes, 0, bytes.Length);
        return new FrameBuffer { Width = size, Height = size, Bgra = bytes, OpaqueBounds = ComputeBounds(bytes, size, size) };
    }

    internal static PxRect ComputeBounds(byte[] bgra, int w, int h)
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
        return r == 0 ? default : new PxRect(l, t, r, b);
    }

    private static SKPaint Fill(uint argb) => new() { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(argb) };

    private static SKPaint Stroke(uint argb, float w) => new()
    {
        IsAntialias = true, Style = SKPaintStyle.Stroke, Color = new SKColor(argb), StrokeWidth = w,
        StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round,
    };

    private static void DrawHouse(SKCanvas c, bool occupied)
    {
        using var wall = Fill(0xFFE8C98F);
        using var roof = Fill(0xFFB5523B);
        using var door = Fill(0xFF6B4226);
        using var glass = Fill(0xFF9ED8F0);
        using var outline = Stroke(0xFF4A3322, 1.5f);

        var body = new SKRect(10, 30, 54, 64);
        c.DrawRect(body, wall);
        c.DrawRect(body, outline);

        using var roofPath = new SKPath();
        roofPath.MoveTo(5, 32);
        roofPath.LineTo(32, 10);
        roofPath.LineTo(59, 32);
        roofPath.Close();
        c.DrawPath(roofPath, roof);
        c.DrawPath(roofPath, outline);

        var doorRect = new SKRect(26, 44, 38, 64);
        c.DrawRoundRect(doorRect, 5, 5, door);
        c.DrawRect(new SKRect(14, 38, 22, 46), glass);
        c.DrawRect(new SKRect(14, 38, 22, 46), outline);
        c.DrawRect(new SKRect(42, 38, 50, 46), glass);
        c.DrawRect(new SKRect(42, 38, 50, 46), outline);

        if (occupied)
        {
            using var z = Stroke(0xFFDDEBFF, 1.8f);
            using var zo = Stroke(0xFF3A4A66, 3.4f);
            foreach (var p in new[] { z, zo })
            {
                using var big = new SKPath();
                big.MoveTo(48, 3); big.LineTo(56, 3); big.LineTo(48, 11); big.LineTo(56, 11);
                c.DrawPath(big, p);
                using var small = new SKPath();
                small.MoveTo(41, 8); small.LineTo(46, 8); small.LineTo(41, 13); small.LineTo(46, 13);
                c.DrawPath(small, p);
            }
        }
    }

    private static void DrawBowl(SKCanvas c, bool full)
    {
        using var dish = Fill(0xFF5B8DB8);
        using var rim = Fill(0xFF86B3D6);
        using var inner = Fill(0xFF2E4C68);
        using var food = Fill(0xFFB8793A);
        using var outline = Stroke(0xFF2A3F55, 1.5f);

        using var bodyPath = new SKPath();
        bodyPath.MoveTo(10, 50);
        bodyPath.LineTo(54, 50);
        bodyPath.LineTo(48, 63);
        bodyPath.LineTo(16, 63);
        bodyPath.Close();
        c.DrawPath(bodyPath, dish);
        c.DrawPath(bodyPath, outline);
        c.DrawRoundRect(new SKRect(14, 61, 50, 64), 1.5f, 1.5f, dish);

        var rimRect = new SKRect(8, 43, 56, 57);
        c.DrawOval(rimRect, rim);
        c.DrawOval(rimRect, outline);
        c.DrawOval(new SKRect(12, 45, 52, 55), inner);

        if (full)
        {
            foreach (var (x, y, r) in new[] { (24f, 48f, 4f), (32f, 46f, 4.5f), (40f, 48f, 4f), (28f, 43f, 3.5f), (36f, 42f, 3.5f) })
            {
                c.DrawCircle(x, y, r, food);
                c.DrawCircle(x, y, r, outline);
            }
        }
    }
}
