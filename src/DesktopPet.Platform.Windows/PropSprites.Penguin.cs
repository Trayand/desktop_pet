using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>
    /// The sleeping penguin in the doorway, matching its front view: the round blue-grey head and shoulders, the
    /// heart-shaped white face, closed eyes, rosy cheeks, the stubby coral beak and the curly tuft.
    /// </summary>
    private static void DrawSleepingPenguin(SKCanvas c)
    {
        using var back = Fill(0xFF98A1B0);
        using var white = Fill(0xFFFFF8EE);
        using var beak = Fill(0xFFD8504D);
        using var beakShade = Fill(0xFFA83A3E);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        // shoulders and tummy rising from the bottom of the doorway
        var body = new SKRect(23.5f, 53, 40.5f, 74);
        c.DrawOval(body, back);
        c.DrawOval(body, outline);
        c.DrawOval(new SKRect(26.5f, 56, 37.5f, 72), white);

        using var tuft = new SKPath();
        tuft.MoveTo(31.6f, 46); tuft.CubicTo(31, 42, 34, 40.6f, 35, 42.4f); tuft.QuadTo(35.4f, 43.8f, 33.8f, 43.8f);
        c.DrawPath(tuft, line);

        var head = new SKRect(24.6f, 45, 39.4f, 58.6f);
        c.DrawOval(head, back);
        c.DrawOval(head, outline);

        // the heart-shaped face: two lobes round the eyes and a chin
        c.DrawOval(new SKRect(26, 48, 32.6f, 55.6f), white);
        c.DrawOval(new SKRect(31.4f, 48, 38, 55.6f), white);
        c.DrawOval(new SKRect(26.8f, 50.5f, 37.2f, 57.8f), white);

        using var eyes = new SKPath();
        eyes.MoveTo(27.6f, 51.4f); eyes.QuadTo(29, 52.8f, 30.4f, 51.4f);
        eyes.MoveTo(33.6f, 51.4f); eyes.QuadTo(35, 52.8f, 36.4f, 51.4f);
        c.DrawPath(eyes, line);
        c.DrawCircle(28, 54.6f, 1.1f, pink);
        c.DrawCircle(36, 54.6f, 1.1f, pink);

        // the stubby beak toward us: wide at the top, pointed below, the lower half shaded
        using var bill = new SKPath();
        bill.MoveTo(29.6f, 53.8f);
        bill.QuadTo(32, 51.8f, 34.4f, 53.8f);
        bill.LineTo(32, 57.4f);
        bill.Close();
        c.DrawPath(bill, beak);
        c.Save();
        c.ClipPath(bill, SKClipOperation.Intersect, true);
        c.DrawRect(new SKRect(29, 54.8f, 35, 58), beakShade);
        c.Restore();
        c.DrawPath(bill, line);
    }
}
