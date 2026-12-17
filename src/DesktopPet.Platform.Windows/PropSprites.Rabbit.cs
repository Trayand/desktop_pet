using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>
    /// The sleeping rabbit in the house doorway, matching its front view: soft grey head, one long ear up and one flopped
    /// over, a white puffy muzzle, pink nose and cheeks, and its white paws under the chin.
    /// </summary>
    private static void DrawSleepingRabbit(SKCanvas c)
    {
        using var fur = Fill(0xFFD3D9E2);
        using var white = Fill(0xFFFFF8EE);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);

        void Ear(float x, float y, float degrees)
        {
            c.Save();
            c.RotateDegrees(degrees, x, y);
            var ear = new SKRect(x - 2.8f, y - 14, x + 2.8f, y + 2);
            c.DrawOval(ear, fur);
            c.DrawOval(ear, outline);
            c.DrawOval(new SKRect(x - 1.3f, y - 11.5f, x + 1.3f, y - 2), pink);
            c.Restore();
        }

        Ear(29, 50, -12);
        Ear(36.5f, 50, 58); // the floppy one

        var head = new SKRect(24.5f, 47.5f, 39.5f, 61.5f);
        c.DrawOval(head, fur);
        c.Save();
        using (var clip = new SKPath())
        {
            clip.AddOval(head);
            c.ClipPath(clip, SKClipOperation.Intersect, true);
            c.DrawOval(new SKRect(27, 55.5f, 37, 63), white); // muzzle
        }
        c.Restore();
        c.DrawOval(head, outline);

        foreach (var x in new[] { 28.5f, 35.5f })
        {
            var paw = new SKRect(x - 3, 60, x + 3, 64);
            c.DrawOval(paw, white);
            c.DrawOval(paw, outline);
        }

        DrawSleepyFace(c, 54.5f, 0xFFF2A0A8);
        c.DrawCircle(27.2f, 57.2f, 1.0f, pink);
        c.DrawCircle(36.8f, 57.2f, 1.0f, pink);
    }
}
