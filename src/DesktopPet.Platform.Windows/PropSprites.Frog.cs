using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>
    /// The sleeping frog in the house doorway, matching its front view: a wide green head with two eye bumps (eyes
    /// closed), a contented wide smile, pink cheeks, a cream throat and two little hands on the doorstep.
    /// </summary>
    private static void DrawSleepingFrog(SKCanvas c)
    {
        using var skin = Fill(0xFF7CC34A);
        using var cream = Fill(0xFFF0DFC4);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        // head and eye bumps as one outline
        using var head = new SKPath();
        head.AddOval(new SKRect(23, 49.5f, 41, 63));
        using var bumpLeft = new SKPath();
        bumpLeft.AddCircle(27.6f, 50.2f, 4.2f);
        using var bumpRight = new SKPath();
        bumpRight.AddCircle(36.4f, 50.2f, 4.2f);
        using var withLeft = head.Op(bumpLeft, SKPathOp.Union);
        using var shape = withLeft.Op(bumpRight, SKPathOp.Union);
        c.DrawPath(shape, skin);
        c.Save();
        c.ClipPath(shape, SKClipOperation.Intersect, true);
        c.DrawOval(new SKRect(25.5f, 58.5f, 38.5f, 66), cream); // throat
        c.Restore();
        c.DrawPath(shape, outline);

        using var eyes = new SKPath(); // closed eyes on the bumps
        eyes.MoveTo(25.4f, 50); eyes.QuadTo(27.6f, 52, 29.8f, 50);
        eyes.MoveTo(34.2f, 50); eyes.QuadTo(36.4f, 52, 38.6f, 50);
        c.DrawPath(eyes, line);
        using var smile = new SKPath();
        smile.MoveTo(26.4f, 55.6f); smile.QuadTo(32, 59.6f, 37.6f, 55.6f);
        c.DrawPath(smile, line);
        c.DrawCircle(30.8f, 54, 0.5f, outline);
        c.DrawCircle(33.2f, 54, 0.5f, outline);
        c.DrawCircle(25.8f, 57.6f, 1.1f, pink);
        c.DrawCircle(38.2f, 57.6f, 1.1f, pink);

        foreach (var x in new[] { 27f, 37f })
        {
            var hand = new SKRect(x - 2.8f, 61, x + 2.8f, 64);
            c.DrawOval(hand, skin);
            c.DrawOval(hand, outline);
        }
    }
}
