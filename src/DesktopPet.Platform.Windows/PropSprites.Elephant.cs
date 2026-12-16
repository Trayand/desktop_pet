using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping elephant's head in the house doorway: big fan ears, little tusks and the curled trunk.</summary>
    private static void DrawSleepingElephant(SKCanvas c)
    {
        using var skin = Fill(0xFF98A1B0);
        using var rim = Fill(0xFFD3D9E2);
        using var pink = Fill(0xFFF2A0A8);
        using var tusk = Fill(0xFFFFF8EE);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        foreach (var ear in new[] { new SKRect(22.8f, 45, 31, 59), new SKRect(33, 45, 41.2f, 59) })
        {
            c.DrawOval(ear, rim);
            var x = ear.MidX < 32 ? ear.Left + 1.4f : ear.Right - 4.6f;
            c.DrawOval(new SKRect(x, ear.Top + 3, x + 3.2f, ear.Bottom - 3), pink);
            c.DrawOval(ear, outline);
        }

        var head = new SKRect(26.8f, 45.5f, 37.2f, 60);
        c.DrawOval(head, skin);
        c.DrawOval(head, outline);

        foreach (var side in new[] { -1f, 1f })
        {
            using var t = new SKPath();
            t.MoveTo(32 + side * 2.6f, 56.5f);
            t.QuadTo(32 + side * 6.4f, 58, 32 + side * 6.8f, 62.4f);
            t.QuadTo(32 + side * 3, 61, 32 + side * 2.2f, 59);
            t.Close();
            c.DrawPath(t, tusk);
            c.DrawPath(t, line);
        }

        using var trunk = new SKPath(); // hanging down, the tip curled to one side
        trunk.MoveTo(29.4f, 54.5f);
        trunk.CubicTo(29.8f, 59, 29.6f, 63.4f, 33.5f, 63.4f);
        trunk.CubicTo(36, 63.4f, 37, 62, 36.6f, 60.4f);
        trunk.CubicTo(35.6f, 61.4f, 34.4f, 61.2f, 34.3f, 59.6f);
        trunk.CubicTo(34.2f, 58, 34.4f, 56, 34.6f, 54.5f);
        c.DrawPath(trunk, skin);
        c.DrawPath(trunk, outline);
        c.DrawLine(30.6f, 58, 32.4f, 58.3f, line); // wrinkles
        c.DrawLine(30.8f, 60.3f, 32.4f, 60.2f, line);

        using var eyes = new SKPath();
        eyes.MoveTo(28f, 52.4f); eyes.QuadTo(29.2f, 53.8f, 30.4f, 52.4f);
        eyes.MoveTo(33.6f, 52.4f); eyes.QuadTo(34.8f, 53.8f, 36f, 52.4f);
        c.DrawPath(eyes, line);
        c.DrawCircle(28.4f, 55.4f, 0.8f, pink);
        c.DrawCircle(35.6f, 55.4f, 0.8f, pink);
    }
}
