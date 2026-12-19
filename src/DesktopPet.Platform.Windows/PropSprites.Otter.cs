using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping otter in the doorway: tiny round ears, a wide brown head, a cream muzzle and whiskers.</summary>
    private static void DrawSleepingOtter(SKCanvas c)
    {
        using var brown = Fill(0xFF8B5A2B);
        using var cream = Fill(0xFFF0DFC4);
        using var nose = Fill(0xFF2A2422);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var whisker = Stroke(0xFF2B1D16, 0.7f);

        foreach (var x in new[] { 26f, 38f })
        {
            c.DrawCircle(x, 50.6f, 2.4f, brown);
            c.DrawCircle(x, 50.6f, 2.4f, outline);
        }
        var head = new SKRect(23.4f, 49.4f, 40.6f, 63);
        c.DrawOval(head, brown);
        c.DrawOval(head, outline);
        c.DrawOval(new SKRect(26.2f, 56, 32.6f, 62), cream);
        c.DrawOval(new SKRect(31.4f, 56, 37.8f, 62), cream);
        DrawSleepyFace(c, 54.6f, 0xFF2A2422);
        c.DrawOval(new SKRect(29.8f, 56.2f, 34.2f, 59), nose);
        foreach (var (x, dx) in new[] { (27.4f, -4.6f), (36.6f, 4.6f) })
        {
            c.DrawLine(x, 58.8f, x + dx, 58, whisker);
            c.DrawLine(x, 60, x + dx, 60.8f, whisker);
        }
    }
}
