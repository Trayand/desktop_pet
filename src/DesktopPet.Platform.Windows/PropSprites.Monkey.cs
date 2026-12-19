using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping monkey in the doorway: big side ears, the brown head and the cream face.</summary>
    private static void DrawSleepingMonkey(SKCanvas c)
    {
        using var brown = Fill(0xFF8B5A2B);
        using var cream = Fill(0xFFF0DFC4);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        foreach (var x in new[] { 26.6f, 37.4f })
        {
            c.DrawCircle(x, 54.6f, 3.6f, brown);
            c.DrawCircle(x, 54.6f, 3.6f, outline);
            c.DrawCircle(x, 54.6f, 1.9f, cream);
        }

        var head = new SKRect(25, 47.6f, 39, 62.6f);
        c.DrawOval(head, brown);
        c.DrawOval(head, outline);
        c.DrawCircle(29.2f, 53.8f, 3.2f, cream);
        c.DrawCircle(34.8f, 53.8f, 3.2f, cream);
        c.DrawOval(new SKRect(26.4f, 54.6f, 37.6f, 61.8f), cream);
        using var eyes = new SKPath();
        eyes.MoveTo(27.8f, 54); eyes.QuadTo(29.3f, 55.4f, 30.8f, 54);
        eyes.MoveTo(33.2f, 54); eyes.QuadTo(34.7f, 55.4f, 36.2f, 54);
        eyes.MoveTo(29.6f, 59); eyes.QuadTo(32, 60.6f, 34.4f, 59);
        c.DrawPath(eyes, line);
        c.DrawCircle(31.1f, 56.8f, 0.5f, outline);
        c.DrawCircle(32.9f, 56.8f, 0.5f, outline);
        c.DrawCircle(27.6f, 57.6f, 0.9f, pink);
        c.DrawCircle(36.4f, 57.6f, 0.9f, pink);
    }
}
