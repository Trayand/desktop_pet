using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping capybara in the doorway: tiny ears, the long blunt head and its broad dark muzzle.</summary>
    private static void DrawSleepingCapybara(SKCanvas c)
    {
        using var tan = Fill(0xFFC98A42);
        using var brown = Fill(0xFF8B5A2B);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.1f);

        foreach (var x in new[] { 26.4f, 37.6f })
        {
            c.DrawCircle(x, 47.6f, 2.4f, brown);
            c.DrawCircle(x, 47.6f, 2.4f, outline);
        }

        var head = new SKRect(24, 47, 40, 64);
        c.DrawRoundRect(head, 7, 7, tan);
        c.DrawRoundRect(head, 7, 7, outline);
        var muzzle = new SKRect(25.8f, 55, 38.2f, 63);
        c.DrawRoundRect(muzzle, 4, 4, brown);

        using var face = new SKPath(); // shut eyes high on the sides, nostrils and a level mouth
        face.MoveTo(26.4f, 52); face.LineTo(29.6f, 52.4f);
        face.MoveTo(34.4f, 52.4f); face.LineTo(37.6f, 52);
        face.MoveTo(29, 57); face.LineTo(30.2f, 57.8f);
        face.MoveTo(35, 57); face.LineTo(33.8f, 57.8f);
        face.MoveTo(29.6f, 60.8f); face.LineTo(34.4f, 60.8f);
        c.DrawPath(face, line);
        c.DrawCircle(26.2f, 54.6f, 0.9f, pink);
        c.DrawCircle(37.8f, 54.6f, 0.9f, pink);
    }
}
