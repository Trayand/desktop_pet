using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping hedgehog in the doorway: a crown of brown spines round a cream face with a black button nose.</summary>
    private static void DrawSleepingHedgehog(SKCanvas c)
    {
        using var brown = Fill(0xFF8B5A2B);
        using var cream = Fill(0xFFF0DFC4);
        using var tan = Fill(0xFFC98A42);
        using var nose = Fill(0xFF2A2422);
        using var outline = Stroke(0xFF2B1D16, 1.2f);

        using var spines = new SKPath();
        spines.MoveTo(23.2f, 63);
        spines.LineTo(25f, 58); spines.LineTo(23f, 54.6f); spines.LineTo(26f, 52.6f); spines.LineTo(24.6f, 48);
        spines.LineTo(29f, 48.6f); spines.LineTo(30f, 43.6f); spines.LineTo(33.4f, 47.4f); spines.LineTo(36.6f, 44.2f);
        spines.LineTo(37.6f, 49); spines.LineTo(41, 48.6f); spines.LineTo(39, 53); spines.LineTo(41f, 56);
        spines.LineTo(39, 58.6f); spines.LineTo(40.8f, 63);
        spines.Close();
        c.DrawPath(spines, brown);
        c.DrawPath(spines, outline);

        foreach (var x in new[] { 26.8f, 37.2f })
        {
            c.DrawCircle(x, 52.6f, 2.2f, tan);
            c.DrawCircle(x, 52.6f, 2.2f, outline);
        }
        var face = new SKRect(25.4f, 51, 38.6f, 63);
        c.DrawOval(face, cream);
        c.DrawOval(face, outline);
        DrawSleepyFace(c, 56.4f, 0xFF2A2422);
        c.DrawOval(new SKRect(30.4f, 58, 33.6f, 60.6f), nose);
    }
}
