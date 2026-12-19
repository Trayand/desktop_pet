using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping baby dragon in the doorway: two cream horns, a red head and a yellow snout.</summary>
    private static void DrawSleepingDragon(SKCanvas c)
    {
        using var red = Fill(0xFFD8504D);
        using var cream = Fill(0xFFF0DFC4);
        using var yellow = Fill(0xFFF5C451);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var nostril = Fill(0xFF2A2422);

        using var horns = new SKPath();
        horns.MoveTo(25.6f, 51); horns.LineTo(25, 43); horns.LineTo(30.4f, 49); horns.Close();
        horns.MoveTo(33.6f, 49); horns.LineTo(39, 43); horns.LineTo(38.4f, 51); horns.Close();
        c.DrawPath(horns, cream);
        c.DrawPath(horns, outline);
        var head = new SKRect(23.6f, 47.6f, 40.4f, 63);
        c.DrawOval(head, red);
        c.DrawOval(head, outline);
        var snout = new SKRect(26.6f, 55.6f, 37.4f, 62.4f);
        c.DrawOval(snout, yellow);
        c.DrawOval(snout, outline);
        DrawSleepyFace(c, 53, 0xFF2A2422);
        c.DrawCircle(30.2f, 58, 0.7f, nostril);
        c.DrawCircle(33.8f, 58, 0.7f, nostril);
    }
}
