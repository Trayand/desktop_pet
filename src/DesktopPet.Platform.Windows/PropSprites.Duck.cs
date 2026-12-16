using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>
    /// The sleeping duck in the house doorway, matching its front view: a fluffy yellow chest, a big round head with
    /// its curly tuft, closed eyes, pink cheeks and the wide flat orange bill.
    /// </summary>
    private static void DrawSleepingDuck(SKCanvas c)
    {
        using var down = Fill(0xFFF5C451);
        using var chest = Fill(0xFFEBAD5E);
        using var bill = Fill(0xFFF79A2C);
        using var billShade = Fill(0xFFCC6A1C);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 0.9f);

        var body = new SKRect(25.5f, 57, 38.5f, 69);
        c.DrawOval(body, chest);
        c.DrawOval(body, outline);

        using var tuft = new SKPath();
        tuft.MoveTo(31.5f, 48); tuft.QuadTo(29.5f, 43.5f, 33.5f, 44); tuft.QuadTo(35.5f, 45, 33.6f, 46.4f);
        c.DrawPath(tuft, line);

        var head = new SKRect(24.6f, 47, 39.4f, 60.5f);
        c.DrawOval(head, down);
        c.DrawOval(head, outline);

        using var eyes = new SKPath(); // closed eyes
        eyes.MoveTo(26.8f, 52.4f); eyes.QuadTo(28.4f, 54, 30, 52.4f);
        eyes.MoveTo(34, 52.4f); eyes.QuadTo(35.6f, 54, 37.2f, 52.4f);
        c.DrawPath(eyes, line);
        c.DrawCircle(26.8f, 55.8f, 1.0f, pink);
        c.DrawCircle(37.2f, 55.8f, 1.0f, pink);

        var beak = new SKRect(26.8f, 53.8f, 37.2f, 60f); // broad and flat
        c.DrawOval(beak, bill);
        c.Save();
        c.ClipRect(new SKRect(26, 57.8f, 38, 61));
        c.DrawOval(beak, billShade);
        c.Restore();
        c.DrawOval(beak, line);
        using var mouth = new SKPath();
        mouth.MoveTo(27.4f, 57.4f); mouth.QuadTo(32, 58.6f, 36.6f, 57.4f);
        c.DrawPath(mouth, line);
        c.DrawCircle(30.9f, 55.8f, 0.45f, billShade);
        c.DrawCircle(33.1f, 55.8f, 0.45f, billShade);
    }
}
