using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping pig's head in the house doorway: floppy ears, closed eyes and the big disc snout.</summary>
    private static void DrawSleepingPig(SKCanvas c)
    {
        using var skin = Fill(0xFFF2A0A8);
        using var shade = Fill(0xFFB8505E);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        using var ears = new SKPath(); // tips folding outward
        ears.MoveTo(26.6f, 52); ears.QuadTo(22.6f, 49, 22.8f, 44.6f); ears.QuadTo(28.4f, 45.4f, 31, 50); ears.Close();
        ears.MoveTo(37.4f, 52); ears.QuadTo(41.4f, 49, 41.2f, 44.6f); ears.QuadTo(35.6f, 45.4f, 33, 50); ears.Close();
        c.DrawPath(ears, skin);
        c.DrawPath(ears, outline);
        c.DrawCircle(25.8f, 48, 1.1f, shade);
        c.DrawCircle(38.2f, 48, 1.1f, shade);

        var head = new SKRect(24, 48.5f, 40, 63);
        c.DrawOval(head, skin);
        c.DrawOval(head, outline);

        using var eyes = new SKPath();
        eyes.MoveTo(26.4f, 53.8f); eyes.QuadTo(27.9f, 55.2f, 29.4f, 53.8f);
        eyes.MoveTo(34.6f, 53.8f); eyes.QuadTo(36.1f, 55.2f, 37.6f, 53.8f);
        c.DrawPath(eyes, line);

        var snout = new SKRect(27.8f, 55, 36.2f, 61);
        c.DrawOval(snout, skin);
        c.DrawOval(snout, outline);
        c.DrawOval(new SKRect(29.6f, 56.6f, 31.2f, 59.4f), shade); // nostrils
        c.DrawOval(new SKRect(32.8f, 56.6f, 34.4f, 59.4f), shade);
    }
}
