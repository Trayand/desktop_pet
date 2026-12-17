using System.Collections.Concurrent;
using DesktopPet.Core;
using SkiaSharp;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Skia rendering of speech-bubble bitmaps (premultiplied BGRA). Text comes only from the fixed
/// <see cref="BubbleTextTable"/>; the one exception is RenderName, which takes a sanitised pet name (R4, T-05-28, ADR 0010).
/// </summary>
public static class BubbleText
{
    private static readonly ConcurrentDictionary<(BubbleKey, double), FrameBuffer> s_text = new();
    private static readonly ConcurrentDictionary<double, (FrameBuffer, QuitRegions)> s_quit = new();

    /// <summary>Test seam: preferred typeface family; null means Segoe UI.</summary>
    internal static string? TypefaceOverride;

    private static readonly SKColor Body = new(0xFF, 0xFF, 0xF4, 0xFF);
    private static readonly SKColor Outline = new(0x20, 0x20, 0x20, 0xFF);
    private static readonly SKColor TextColor = new(0x10, 0x10, 0x10, 0xFF);
    private static readonly SKColor ByeFill = new(0xE8, 0x9A, 0x9A, 0xFF);
    private static readonly SKColor StayFill = new(0x9A, 0xD0, 0x9A, 0xFF);

    public static FrameBuffer RenderText(BubbleKey key, double scale)
    {
        var cacheKey = (key, scale);
        if (TypefaceOverride is null && s_text.TryGetValue(cacheKey, out var hit)) return hit;
        var frame = DrawText(key, scale);
        if (TypefaceOverride is null) s_text[cacheKey] = frame;
        return frame;
    }

    /// <summary>
    /// A pet's own name as a bubble (ADR 0010). The only free-text entry: the name is cleaned again here and the
    /// result is never cached or logged.
    /// </summary>
    internal static FrameBuffer RenderName(string name, double scale) =>
        DrawText(DesktopPet.Core.Persistence.PetNames.Sanitize(name, 1), scale);

    public static (FrameBuffer Frame, QuitRegions Regions) RenderQuit(double scale)
    {
        if (TypefaceOverride is null && s_quit.TryGetValue(scale, out var hit)) return hit;
        var result = DrawQuit(scale);
        if (TypefaceOverride is null) s_quit[scale] = result;
        return result;
    }

    private static SKTypeface ResolveTypeface() =>
        SKTypeface.FromFamilyName(TypefaceOverride ?? "Segoe UI") ?? SKTypeface.Default;

    private static FrameBuffer DrawText(BubbleKey key, double scale) => DrawText(BubbleTextTable.Text(key), scale);

    private static FrameBuffer DrawText(string text, double scale)
    {
        using var typeface = ResolveTypeface();
        using var font = new SKFont(typeface, (float)(12 * scale));
        var pad = (float)(6 * scale);
        var tail = (float)(6 * scale);
        var textW = font.MeasureText(text);
        var metrics = font.Metrics;
        var textH = metrics.Descent - metrics.Ascent;
        var bodyW = textW + 2 * pad;
        var bodyH = textH + 2 * pad;
        var w = Math.Max(2, (int)Math.Ceiling(bodyW) + 2);
        var h = Math.Max(2, (int)Math.Ceiling(bodyH + tail) + 2);

        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        var body = new SKRect(1, 1, w - 1, 1 + bodyH);
        DrawBody(canvas, body, (float)(6 * scale), tail);
        using var tp = new SKPaint { Color = TextColor, IsAntialias = true };
        canvas.DrawText(text, body.Left + pad, body.Top + pad - metrics.Ascent, font, tp);
        return Capture(surface, w, h);
    }

    private static (FrameBuffer, QuitRegions) DrawQuit(double scale)
    {
        using var typeface = ResolveTypeface();
        using var font = new SKFont(typeface, (float)(12 * scale));
        var pad = (float)(6 * scale);
        var bye = BubbleTextTable.Text(BubbleKey.Bye);
        var stay = BubbleTextTable.Text(BubbleKey.Stay);
        var metrics = font.Metrics;
        var textH = metrics.Descent - metrics.Ascent;
        var w = Math.Max(2, (int)Math.Ceiling(Math.Max(font.MeasureText(bye) + font.MeasureText(stay) + 6 * pad, 120 * scale)));
        // Button row is the bottom 40 percent, so the label line plus padding fills the top 60 percent.
        var h = Math.Max(2, (int)Math.Ceiling((textH + 2 * pad) / 0.6));
        var regions = BubbleLayout.QuitRegions(w, h);

        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        DrawBody(canvas, new SKRect(1, 1, w - 1, h - 1), (float)(6 * scale), 0);
        using var tp = new SKPaint { Color = TextColor, IsAntialias = true };
        canvas.DrawText(bye, (w - font.MeasureText(bye)) / 2f, pad - metrics.Ascent, font, tp);
        DrawButton(canvas, regions.Bye, ByeFill, bye, font, tp, scale);
        DrawButton(canvas, regions.Stay, StayFill, stay, font, tp, scale);
        return (Capture(surface, w, h), regions);
    }

    private static void DrawButton(SKCanvas canvas, PxRect r, SKColor fill, string label, SKFont font, SKPaint textPaint, double scale)
    {
        var rect = new SKRect(r.Left, r.Top, r.Right, r.Bottom);
        var radius = (float)(4 * scale);
        using var fp = new SKPaint { Color = fill, IsAntialias = true };
        using var op = new SKPaint { Color = Outline, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
        canvas.DrawRoundRect(rect, radius, radius, fp);
        canvas.DrawRoundRect(rect, radius, radius, op);
        var m = font.Metrics;
        var x = rect.MidX - font.MeasureText(label) / 2f;
        var y = rect.MidY - (m.Ascent + m.Descent) / 2f;
        canvas.DrawText(label, x, y, font, textPaint);
    }

    private static void DrawBody(SKCanvas canvas, SKRect body, float radius, float tail)
    {
        using var path = new SKPath();
        path.AddRoundRect(body, radius, radius);
        if (tail > 0)
        {
            var cx = (body.Left + body.Right) / 2f;
            path.MoveTo(cx - tail * 0.7f, body.Bottom - 1);
            path.LineTo(cx, body.Bottom + tail);
            path.LineTo(cx + tail * 0.7f, body.Bottom - 1);
            path.Close();
        }
        using var fill = new SKPaint { Color = Body, IsAntialias = true };
        using var line = new SKPaint { Color = Outline, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
        canvas.DrawPath(path, fill);
        canvas.DrawPath(path, line);
    }

    private static FrameBuffer Capture(SKSurface surface, int w, int h)
    {
        surface.Canvas.Flush();
        var bytes = new byte[w * h * 4];
        using var pixmap = surface.PeekPixels();
        System.Runtime.InteropServices.Marshal.Copy(pixmap.GetPixels(), bytes, 0, bytes.Length);
        return new FrameBuffer { Width = w, Height = h, Bgra = bytes, OpaqueBounds = OpaqueBounds(bytes, w, h) };
    }

    private static PxRect OpaqueBounds(byte[] bgra, int w, int h)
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
}
