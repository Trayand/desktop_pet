using System.Collections.Concurrent;
using DesktopPet.Core;
using SkiaSharp;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Toys (0.3.0): code-drawn toy frames (original art, no asset files), like the house and bowl. The ball is a squishy red rubber
/// ball with a cream stripe that turns as it rolls (<see cref="BallFrames"/> angles); the treat is a heart-shaped biscuit; the
/// laser dot is a bright red point with a soft glow. Drawn in a 32-unit space scaled to the pixel size; cached per (kind, size, frame).
/// </summary>
public static class ToySprites
{
    public const int BallFrames = 12;
    private const int MinSize = 6;

    /// <summary>The laser window is this many times the dot diameter (room for the glow).</summary>
    public const double LaserGlowFactor = 2.6;

    private enum Kind { Ball, Treat, Laser }

    private static readonly ConcurrentDictionary<(Kind Kind, int Size, int Frame), FrameBuffer> s_cache = new();

    /// <summary>The ball at <paramref name="sizePx"/>, its stripe turned to <paramref name="angleRadians"/> (quantised).</summary>
    public static FrameBuffer Ball(int sizePx, double angleRadians)
    {
        var s = Math.Max(MinSize, sizePx);
        var a = double.IsFinite(angleRadians) ? angleRadians : 0;
        var f = (int)Math.Round(a / (2 * Math.PI) * BallFrames) % BallFrames;
        if (f < 0) f += BallFrames;
        return s_cache.GetOrAdd((Kind.Ball, s, f), k => Render(k.Size, c => DrawBall(c, k.Frame * 360f / BallFrames)));
    }

    public static FrameBuffer Treat(int sizePx)
    {
        var s = Math.Max(MinSize, sizePx);
        return s_cache.GetOrAdd((Kind.Treat, s, 0), k => Render(k.Size, DrawTreat));
    }

    /// <summary>The laser dot window for a dot of <paramref name="dotPx"/> diameter (the window is bigger, for the glow).</summary>
    public static FrameBuffer Laser(int dotPx)
    {
        var s = Math.Max(MinSize, (int)Math.Round(Math.Max(3, dotPx) * LaserGlowFactor));
        return s_cache.GetOrAdd((Kind.Laser, s, 0), k => Render(k.Size, DrawLaser));
    }

    private static FrameBuffer Render(int size, Action<SKCanvas> draw)
    {
        var info = new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(size / 32f);
        draw(canvas);
        canvas.Flush();
        var bytes = new byte[size * size * 4];
        using var pixmap = surface.PeekPixels();
        System.Runtime.InteropServices.Marshal.Copy(pixmap.GetPixels(), bytes, 0, bytes.Length);
        return new FrameBuffer { Width = size, Height = size, Bgra = bytes, OpaqueBounds = PropSprites.ComputeBounds(bytes, size, size) };
    }

    private static SKPaint Fill(uint argb) => new() { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(argb) };

    private static SKPaint Stroke(uint argb, float w) => new()
    {
        IsAntialias = true, Style = SKPaintStyle.Stroke, Color = new SKColor(argb), StrokeWidth = w,
        StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round,
    };

    private static void DrawBall(SKCanvas c, float degrees)
    {
        const float cx = 16, cy = 16, r = 14.5f;
        using var body = Fill(0xFFE5484D);
        c.DrawCircle(cx, cy, r, body);

        // The stripe turns with the roll: clip to the ball, rotate, draw a band.
        c.Save();
        using (var clip = new SKPath())
        {
            clip.AddCircle(cx, cy, r);
            c.ClipPath(clip, SKClipOperation.Intersect, true);
        }
        c.RotateDegrees(degrees, cx, cy);
        using var band = Fill(0xFFFFF1D6);
        c.DrawRect(new SKRect(0, cy - 3.2f, 32, cy + 3.2f), band);
        using var dot = Fill(0xFF3B82C4);
        c.DrawCircle(cx + 7, cy, 2.2f, dot);
        c.DrawCircle(cx - 7, cy, 2.2f, dot);
        c.Restore();

        // Fixed light: a soft highlight top left and a shade bottom right.
        using var shade = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateRadialGradient(new SKPoint(cx - 4, cy - 5), r * 1.35f,
                new[] { new SKColor(255, 255, 255, 0), new SKColor(0, 0, 0, 0), new SKColor(60, 0, 10, 90) },
                new[] { 0f, 0.6f, 1f }, SKShaderTileMode.Clamp),
        };
        c.DrawCircle(cx, cy, r, shade);
        using var shine = Fill(0xB0FFFFFF);
        c.DrawOval(new SKRect(cx - 9, cy - 11, cx - 2, cy - 6), shine);
        using var outline = Stroke(0xFF7A1F26, 1.3f);
        c.DrawCircle(cx, cy, r, outline);
    }

    private static void DrawTreat(SKCanvas c)
    {
        // A heart-shaped biscuit with a little icing dot: reads as a treat for every species.
        using var heart = new SKPath();
        heart.MoveTo(16, 28);
        heart.CubicTo(3, 19, 2, 9, 9, 6);
        heart.CubicTo(13, 4.5f, 15.5f, 7, 16, 10);
        heart.CubicTo(16.5f, 7, 19, 4.5f, 23, 6);
        heart.CubicTo(30, 9, 29, 19, 16, 28);
        heart.Close();
        using var biscuit = Fill(0xFFD99A4E);
        c.DrawPath(heart, biscuit);
        using var outline = Stroke(0xFF7A4A1C, 1.6f);
        c.DrawPath(heart, outline);
        using var crumb = Fill(0xFF9C5F26);
        c.DrawCircle(11, 13, 1.4f, crumb);
        c.DrawCircle(20, 12, 1.4f, crumb);
        c.DrawCircle(16, 19, 1.4f, crumb);
        using var shine = Fill(0x90FFF4DC);
        c.DrawOval(new SKRect(8, 8, 12, 10.5f), shine);
    }

    private static void DrawLaser(SKCanvas c)
    {
        const float cx = 16, cy = 16;
        using var glow = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateRadialGradient(new SKPoint(cx, cy), 16,
                new[] { new SKColor(255, 40, 40, 150), new SKColor(255, 0, 0, 40), new SKColor(255, 0, 0, 0) },
                new[] { 0f, 0.45f, 1f }, SKShaderTileMode.Clamp),
        };
        c.DrawCircle(cx, cy, 16, glow);
        using var core = Fill(0xFFFF2020);
        c.DrawCircle(cx, cy, 6.2f, core);
        using var hot = Fill(0xFFFFD0D0);
        c.DrawCircle(cx, cy, 2.6f, hot);
    }
}
