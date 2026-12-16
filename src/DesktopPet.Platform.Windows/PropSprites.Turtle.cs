using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>
    /// The sleeping turtle in the house doorway: its brown shell with honey scutes and cream rim, the big sandy head
    /// resting on the ground in front with closed eyes and pink cheeks.
    /// </summary>
    private static void DrawSleepingTurtle(SKCanvas c)
    {
        using var shell = Fill(0xFF8B5A2B);
        using var scute = Fill(0xFFC98A42);
        using var rim = Fill(0xFFF0DFC4);
        using var skin = Fill(0xFF7CC34A);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var seam = Stroke(0xFF4A3A33, 0.9f);

        using var dome = new SKPath();
        dome.MoveTo(22.5f, 58);
        dome.CubicTo(22.5f, 40.5f, 41.5f, 40.5f, 41.5f, 58);
        dome.Close();
        c.DrawPath(dome, shell);
        foreach (var (x, y, r) in new[] { (32f, 48f, 3f), (26.6f, 52.4f, 2.2f), (37.4f, 52.4f, 2.2f) })
        {
            c.DrawCircle(x, y, r, scute);
            c.DrawCircle(x, y, r, seam);
        }
        c.DrawPath(dome, outline);
        var lip = new SKRect(21.5f, 56.5f, 42.5f, 60.5f);
        c.DrawRoundRect(lip, 2, 2, rim);
        c.DrawRoundRect(lip, 2, 2, outline);

        var head = new SKRect(25, 52.5f, 39, 63.2f);
        c.DrawOval(head, skin);
        c.DrawOval(head, outline);
        using var pink = Fill(0xFFF2A0A8);
        c.DrawCircle(27.4f, 60, 1.0f, pink);
        c.DrawCircle(36.6f, 60, 1.0f, pink);
        DrawSleepyFace(c, 57.2f, 0xFF4F8F3A);
    }
}
