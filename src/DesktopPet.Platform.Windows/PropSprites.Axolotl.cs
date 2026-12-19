using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping axolotl in the doorway: a wide pink head, three feathery gills a side and a smile.</summary>
    private static void DrawSleepingAxolotl(SKCanvas c)
    {
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var gill = Stroke(0xFFD8504D, 2.4f);
        using var edge = Stroke(0xFF2B1D16, 3.8f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        using var gills = new SKPath();
        foreach (var s in new[] { -1f, 1f })
        {
            gills.MoveTo(32 + s * 6, 52); gills.LineTo(32 + s * 7.6f, 45);
            gills.MoveTo(32 + s * 6, 55); gills.LineTo(32 + s * 8f, 51.6f);
            gills.MoveTo(32 + s * 6, 57); gills.LineTo(32 + s * 8f, 58);
        }
        c.DrawPath(gills, edge);
        c.DrawPath(gills, gill);
        var head = new SKRect(24, 50, 40, 63);
        c.DrawOval(head, pink);
        c.DrawOval(head, outline);
        DrawSleepyFace(c, 55.6f, 0xFF2A2422);
        using var smile = new SKPath();
        smile.MoveTo(28, 59); smile.QuadTo(32, 62, 36, 59);
        c.DrawPath(smile, line);
    }
}
