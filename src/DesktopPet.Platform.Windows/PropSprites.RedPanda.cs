using SkiaSharp;

namespace DesktopPet.Platform.Windows;

public static partial class PropSprites
{
    /// <summary>The sleeping red panda in the doorway, its ringed tail curled under its chin.</summary>
    private static void DrawSleepingRedPanda(SKCanvas c)
    {
        using var rust = Fill(0xFFB86A2B);
        using var white = Fill(0xFFFFF8EE);
        using var cream = Fill(0xFFF0DFC4);
        using var dark = Fill(0xFF4A3A33);
        using var outline = Stroke(0xFF2B1D16, 1.2f);

        using var ears = new SKPath();
        ears.MoveTo(23.4f, 53); ears.LineTo(23, 45); ears.LineTo(30.4f, 48.6f); ears.Close();
        ears.MoveTo(33.6f, 48.6f); ears.LineTo(41, 45); ears.LineTo(40.6f, 53); ears.Close();
        c.DrawPath(ears, white);
        c.DrawPath(ears, outline);
        c.DrawCircle(25.2f, 48, 1.3f, dark);
        c.DrawCircle(38.8f, 48, 1.3f, dark);

        var head = new SKRect(23.2f, 47.6f, 40.8f, 61);
        c.DrawOval(head, rust);
        c.Save();
        using (var clip = new SKPath())
        {
            clip.AddOval(head);
            c.ClipPath(clip, SKClipOperation.Intersect, true);
            c.DrawCircle(25, 57.4f, 3.4f, white);
            c.DrawCircle(39, 57.4f, 3.4f, white);
            c.DrawOval(new SKRect(28, 55.6f, 36, 62), white);
        }
        c.Restore();
        c.DrawOval(head, outline);
        c.DrawOval(new SKRect(27, 49.8f, 30.4f, 52), white); // brow spots
        c.DrawOval(new SKRect(33.6f, 49.8f, 37, 52), white);
        DrawSleepyFace(c, 54.6f, 0xFF2A2422);

        var tail = new SKRect(23f, 59.4f, 41f, 65);
        c.DrawRoundRect(tail, 2.8f, 2.8f, rust);
        c.Save();
        using (var clip = new SKPath())
        {
            clip.AddRoundRect(tail, 2.8f, 2.8f);
            c.ClipPath(clip, SKClipOperation.Intersect, true);
            foreach (var x in new[] { 25.4f, 30.4f, 35.4f }) c.DrawRect(new SKRect(x, 59, x + 2.2f, 66), cream);
            c.DrawRect(new SKRect(39, 59, 42, 66), dark);
        }
        c.Restore();
        c.DrawRoundRect(tail, 2.8f, 2.8f, outline);
    }
}
