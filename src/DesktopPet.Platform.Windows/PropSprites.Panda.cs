using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping panda in the doorway: round black ears, the white head and two dark eye patches.</summary>
    private static void DrawSleepingPanda(SKCanvas c)
    {
        using var white = Fill(0xFFFFF8EE);
        using var dark = Fill(0xFF4A3A33);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var lid = Stroke(0xFFFFF8EE, 1.0f);

        foreach (var x in new[] { 27f, 37f })
        {
            c.DrawCircle(x, 49, 3.8f, dark);
            c.DrawCircle(x, 49, 3.8f, outline);
        }

        var head = new SKRect(23.2f, 47.4f, 40.8f, 63);
        c.DrawOval(head, white);
        c.DrawOval(head, outline);
        foreach (var (x, tilt) in new[] { (28f, 28f), (36f, -28f) })
        {
            c.Save();
            c.RotateDegrees(tilt, x, 55.4f);
            c.DrawOval(new SKRect(x - 2.7f, 52.2f, x + 2.7f, 58.6f), dark);
            c.Restore();
        }
        using var eyes = new SKPath();
        eyes.MoveTo(26.8f, 55); eyes.QuadTo(28.4f, 56.6f, 30, 55);
        eyes.MoveTo(34, 55); eyes.QuadTo(35.6f, 56.6f, 37.2f, 55);
        c.DrawPath(eyes, lid);
        c.DrawOval(new SKRect(30.4f, 57.6f, 33.6f, 59.6f), dark);
        c.DrawCircle(25.8f, 59, 0.9f, pink);
        c.DrawCircle(38.2f, 59, 0.9f, pink);
    }
}
