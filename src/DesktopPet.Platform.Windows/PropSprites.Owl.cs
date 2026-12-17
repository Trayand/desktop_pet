using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>
    /// The sleeping owl in the doorway, matching its front view: ear tufts, the round brown head, the cream face disc
    /// with shut eyes, a small orange beak and the speckled tummy below.
    /// </summary>
    private static void DrawSleepingOwl(SKCanvas c)
    {
        using var brown = Fill(0xFF8B5A2B);
        using var rim = Fill(0xFF4A3A33);
        using var cream = Fill(0xFFF0DFC4);
        using var gold = Fill(0xFFC98A42);
        using var beak = Fill(0xFFF79A2C);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        var body = new SKRect(23.5f, 54, 40.5f, 75);
        c.DrawOval(body, brown);
        c.DrawOval(body, outline);
        c.DrawOval(new SKRect(27, 57, 37, 72), cream);
        foreach (var (x, y) in new[] { (30f, 61f), (34f, 61f), (32f, 63f) }) c.DrawCircle(x, y, 0.7f, gold);

        using var tufts = new SKPath();
        tufts.MoveTo(24.6f, 50); tufts.LineTo(24.4f, 42); tufts.LineTo(30.5f, 46.6f); tufts.Close();
        tufts.MoveTo(39.4f, 50); tufts.LineTo(39.6f, 42); tufts.LineTo(33.5f, 46.6f); tufts.Close();
        c.DrawPath(tufts, brown);
        c.DrawPath(tufts, outline);

        var head = new SKRect(23.6f, 44.6f, 40.4f, 59);
        c.DrawOval(head, brown);
        c.DrawOval(head, outline);

        // the face disc: two overlapping circles with a darker rim
        c.DrawCircle(28.6f, 52, 4.9f, rim);
        c.DrawCircle(35.4f, 52, 4.9f, rim);
        c.DrawCircle(28.6f, 52, 4.0f, cream);
        c.DrawCircle(35.4f, 52, 4.0f, cream);

        using var eyes = new SKPath();
        eyes.MoveTo(26.4f, 51.4f); eyes.QuadTo(28.4f, 53.2f, 30.4f, 51.4f);
        eyes.MoveTo(33.6f, 51.4f); eyes.QuadTo(35.6f, 53.2f, 37.6f, 51.4f);
        c.DrawPath(eyes, line);
        c.DrawCircle(26.8f, 54.4f, 0.9f, pink);
        c.DrawCircle(37.2f, 54.4f, 0.9f, pink);

        using var bill = new SKPath();
        bill.MoveTo(30.4f, 53.4f); bill.LineTo(33.6f, 53.4f); bill.LineTo(32, 57); bill.Close();
        c.DrawPath(bill, beak);
        c.DrawPath(bill, line);
    }
}
