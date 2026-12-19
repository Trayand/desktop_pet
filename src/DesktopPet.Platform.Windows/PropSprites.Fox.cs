using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping fox in the doorway: tall dark-tipped ears, the orange head, white cheeks and a black nose.</summary>
    private static void DrawSleepingFox(SKCanvas c)
    {
        using var orange = Fill(0xFFD98A3D);
        using var white = Fill(0xFFFFF8EE);
        using var dark = Fill(0xFF4A3A33);
        using var outline = Stroke(0xFF2B1D16, 1.2f);

        using var ears = new SKPath();
        ears.MoveTo(24.2f, 54); ears.LineTo(24, 42.6f); ears.LineTo(31, 50); ears.Close();
        ears.MoveTo(33, 50); ears.LineTo(40, 42.6f); ears.LineTo(39.8f, 54); ears.Close();
        c.DrawPath(ears, orange);
        c.DrawPath(ears, outline);
        using var tips = new SKPath();
        tips.MoveTo(24.1f, 46.4f); tips.LineTo(24, 42.6f); tips.LineTo(26.8f, 45.6f); tips.Close();
        tips.MoveTo(37.2f, 45.6f); tips.LineTo(40, 42.6f); tips.LineTo(39.9f, 46.4f); tips.Close();
        c.DrawPath(tips, dark);

        // a wide face that narrows to the chin, with pointed cheek fluff
        using var head = new SKPath();
        head.MoveTo(32, 48.6f);
        head.CubicTo(37, 48.6f, 39.4f, 51.4f, 39.6f, 54.4f);
        head.LineTo(41f, 57.6f);
        head.CubicTo(38, 59, 35.4f, 62.6f, 32, 62.6f);
        head.CubicTo(28.6f, 62.6f, 26, 59, 23f, 57.6f);
        head.LineTo(24.4f, 54.4f);
        head.CubicTo(24.6f, 51.4f, 27, 48.6f, 32, 48.6f);
        head.Close();
        c.DrawPath(head, orange);
        c.Save();
        c.ClipPath(head, SKClipOperation.Intersect, true);
        c.DrawOval(new SKRect(21, 56.4f, 31.4f, 65), white);
        c.DrawOval(new SKRect(32.6f, 56.4f, 43, 65), white);
        c.DrawOval(new SKRect(28, 57.4f, 36, 64), white);
        c.Restore();
        c.DrawPath(head, outline);
        DrawSleepyFace(c, 55.6f, 0xFF2A2422);
    }
}
