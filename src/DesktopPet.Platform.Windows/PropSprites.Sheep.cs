using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping sheep in the doorway: a dark face with floppy ears under a puffy white tuft.</summary>
    private static void DrawSleepingSheep(SKCanvas c)
    {
        using var wool = Fill(0xFFFFF8EE);
        using var dark = Fill(0xFF4A3A33);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var lid = Stroke(0xFFFFF8EE, 1.1f);

        foreach (var (x, tilt) in new[] { (26.4f, -22f), (37.6f, 22f) })
        {
            c.Save();
            c.RotateDegrees(tilt, x, 54);
            var ear = new SKRect(x - 3.4f, 52, x + 3.4f, 56);
            c.DrawOval(ear, dark);
            c.DrawOval(ear, outline);
            c.Restore();
        }
        var head = new SKRect(26, 49, 38, 63);
        c.DrawOval(head, dark);
        c.DrawOval(head, outline);
        foreach (var (x, y, r) in new[] { (28f, 49.6f, 3.2f), (36f, 49.6f, 3.2f), (32f, 48f, 4f) })
        {
            c.DrawCircle(x, y, r, outline);
            c.DrawCircle(x, y, r, wool);
        }
        using var eyes = new SKPath();
        eyes.MoveTo(28, 55); eyes.QuadTo(29.4f, 56.6f, 30.8f, 55);
        eyes.MoveTo(33.2f, 55); eyes.QuadTo(34.6f, 56.6f, 36, 55);
        c.DrawPath(eyes, lid);
        c.DrawOval(new SKRect(30.4f, 58.6f, 33.6f, 60.6f), pink);
    }
}
