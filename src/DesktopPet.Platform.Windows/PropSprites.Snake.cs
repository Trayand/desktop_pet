using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping snake in the doorway: its green head resting on two coils.</summary>
    private static void DrawSleepingSnake(SKCanvas c)
    {
        using var green = Fill(0xFF7CC34A);
        using var pale = Fill(0xFFF5C451);
        using var outline = Stroke(0xFF2B1D16, 1.2f);

        foreach (var coil in new[] { new SKRect(23, 58, 41, 65), new SKRect(24.6f, 54.6f, 39.4f, 61) })
        {
            c.DrawRoundRect(coil, 3.2f, 3.2f, green);
            c.DrawRect(new SKRect(coil.Left + 3, coil.Bottom - 2.4f, coil.Right - 3, coil.Bottom - 0.6f), pale);
            c.DrawRoundRect(coil, 3.2f, 3.2f, outline);
        }
        var head = new SKRect(24.8f, 46.4f, 39.2f, 57.4f);
        c.DrawOval(head, green);
        c.DrawOval(head, outline);
        DrawSleepyFace(c, 51.6f, 0xFF2A2422);
    }
}
