using System.Collections.Concurrent;
using DesktopPet.Core;
using SkiaSharp;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Code-drawn house and bowl frames (D-21): original art, no asset files. Drawn in a 64-unit space scaled to the
/// requested pixel size and bottom-anchored (the bottom edge is the feet line, D-11). Cached per (kind, state, size).
/// </summary>
public static partial class PropSprites
{
    private const int MinSize = 16;
    private static readonly ConcurrentDictionary<(PropKind Kind, bool State, HouseGuest Guest, int Size), FrameBuffer> s_cache = new();

    public static FrameBuffer House(int sizePx, bool occupied, HouseGuest guest = HouseGuest.Cat)
    {
        var s = Math.Max(MinSize, sizePx);
        return s_cache.GetOrAdd((PropKind.House, occupied, occupied ? guest : HouseGuest.Cat, s), k => Render(k.Size, c => DrawHouse(c, occupied, k.Guest)));
    }

    private static readonly ConcurrentDictionary<(bool Occupied, HouseGuest Guest, int Size, int Count), FrameBuffer> s_balloons = new();
    private static readonly ConcurrentDictionary<int, FrameBuffer> s_pops = new();

    /// <summary>Balloons in the bunch when it is full.</summary>
    public const int FullBunch = 5;

    /// <summary>0.4.0: the house with a bunch of balloons above it; twice as tall as the house, house at the bottom.
    /// ADR 0015: <paramref name="balloons"/> (0 to 5) draws a bunch that is still regrowing, one balloon at a time.</summary>
    public static FrameBuffer BalloonHouse(int sizePx, bool occupied, HouseGuest guest = HouseGuest.Cat, int balloons = FullBunch)
    {
        var s = Math.Max(1, sizePx);
        var n = Math.Clamp(balloons, 0, FullBunch);
        return s_balloons.GetOrAdd((occupied, occupied ? guest : HouseGuest.Cat, s, n), k => Render(k.Size, c =>
        {
            DrawBalloons(c, k.Count);
            c.Translate(0, 64);
            DrawHouse(c, k.Occupied, k.Guest);
        }, k.Size * 2));
    }

    /// <summary>ADR 0015: the moment the balloons burst: the house with a burst of bits and loose strings where the bunch
    /// was. Same size as <see cref="BalloonHouse"/>.</summary>
    public static FrameBuffer BalloonPop(int sizePx)
    {
        var s = Math.Max(1, sizePx);
        return s_pops.GetOrAdd(s, size => Render(size, c =>
        {
            DrawPop(c);
            c.Translate(0, 64);
            DrawHouse(c, false, HouseGuest.Cat);
        }, size * 2));
    }

    // Drawn in the 64 x 128 space: the strings meet at the roof peak (32, 74). Listed back to front.
    private static readonly (float X, float Y, uint Argb)[] s_bunch =
    [
        (15, 30, 0xFF5B9BD5), (49, 30, 0xFF7CC576), (23, 16, 0xFFF4C542), (41, 15, 0xFFB57EDC), (32, 34, 0xFFE2574C),
    ];

    // Which balloons a regrowing bunch has: the front red one first, then the sides, then the top two.
    private static readonly int[] s_growOrder = [4, 0, 1, 2, 3];

    private static void DrawPop(SKCanvas c)
    {
        using var thread = Stroke(0xFF4A3322, 0.8f);
        using var flash = Stroke(0xFFFFF4C2, 2.2f);
        using var flashEdge = Stroke(0xFF4A3322, 3.6f);
        // Loose strings hanging from the roof peak, cut short.
        foreach (var (x, y, _) in s_bunch)
            c.DrawLine(32, 74, 32 + (x - 32) * 0.35f, 74 - (74 - y) * 0.35f, thread);
        // A burst at the middle of the bunch.
        for (var i = 0; i < 8; i++)
        {
            var a = i * MathF.PI / 4 + 0.2f;
            float x0 = 32 + 7 * MathF.Cos(a), y0 = 26 + 7 * MathF.Sin(a);
            float x1 = 32 + 15 * MathF.Cos(a), y1 = 26 + 15 * MathF.Sin(a);
            c.DrawLine(x0, y0, x1, y1, flashEdge);
            c.DrawLine(x0, y0, x1, y1, flash);
        }
        // Rubber bits in the balloon colours, flying out.
        foreach (var (x, y, argb) in s_bunch)
        {
            using var bit = Fill(argb);
            float dx = (x - 32) * 0.9f, dy = (y - 26) * 0.9f;
            c.DrawCircle(32 + dx * 1.6f, 26 + dy * 1.6f, 3.4f, bit);
            c.DrawCircle(32 + dx * 1.1f + 3, 26 + dy * 1.1f - 3, 2.4f, bit);
        }
    }

    private static void DrawBalloons(SKCanvas c, int count)
    {
        using var thread = Stroke(0xFF4A3322, 0.8f);
        using var outline = Stroke(0xFF4A3322, 1.2f);
        using var shine = Fill(0x99FFFFFF);
        for (var i = 0; i < s_bunch.Length; i++)
        {
            if (Array.IndexOf(s_growOrder, i) >= count) continue;
            var (x, y, argb) = s_bunch[i];
            c.DrawLine(x, y + 12, 32, 74, thread);
            using var fill = Fill(argb);
            var oval = new SKRect(x - 10, y - 12, x + 10, y + 12);
            c.DrawOval(oval, fill);
            c.DrawOval(oval, outline);
            c.DrawCircle(x - 4, y - 5, 2.4f, shine);
        }
    }

    public static FrameBuffer Bowl(int sizePx, bool full)
    {
        var s = Math.Max(MinSize, sizePx);
        return s_cache.GetOrAdd((PropKind.Bowl, full, HouseGuest.Cat, s), k => Render(k.Size, c => DrawBowl(c, full)));
    }

    private static FrameBuffer Render(int size, Action<SKCanvas> draw, int? tall = null)
    {
        var height = tall ?? size;
        var info = new SKImageInfo(size, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(size / 64f);
        draw(canvas);
        canvas.Flush();
        var bytes = new byte[size * height * 4];
        using var pixmap = surface.PeekPixels();
        System.Runtime.InteropServices.Marshal.Copy(pixmap.GetPixels(), bytes, 0, bytes.Length);
        return new FrameBuffer { Width = size, Height = height, Bgra = bytes, OpaqueBounds = ComputeBounds(bytes, size, height) };
    }

    internal static PxRect ComputeBounds(byte[] bgra, int w, int h)
    {
        int l = w, t = h, r = 0, b = 0;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (bgra[(y * w + x) * 4 + 3] != 0)
                {
                    if (x < l) l = x;
                    if (x + 1 > r) r = x + 1;
                    if (y < t) t = y;
                    if (y + 1 > b) b = y + 1;
                }
        return r == 0 ? default : new PxRect(l, t, r, b);
    }

    private static SKPaint Fill(uint argb) => new() { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(argb) };

    private static SKPaint Stroke(uint argb, float w) => new()
    {
        IsAntialias = true, Style = SKPaintStyle.Stroke, Color = new SKColor(argb), StrokeWidth = w,
        StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round,
    };

    private static void DrawHouse(SKCanvas c, bool occupied, HouseGuest guest)
    {
        using var wall = Fill(0xFFE8C98F);
        using var roof = Fill(0xFFB5523B);
        using var door = Fill(0xFF6B4226);
        using var glass = Fill(0xFF9ED8F0);
        using var outline = Stroke(0xFF4A3322, 1.5f);

        var body = new SKRect(10, 30, 54, 64);
        c.DrawRect(body, wall);
        c.DrawRect(body, outline);

        using var roofPath = new SKPath();
        roofPath.MoveTo(5, 32);
        roofPath.LineTo(32, 10);
        roofPath.LineTo(59, 32);
        roofPath.Close();
        c.DrawPath(roofPath, roof);
        c.DrawPath(roofPath, outline);

        var doorRect = new SKRect(26, 44, 38, 64);
        c.DrawRoundRect(doorRect, 5, 5, door);
        c.DrawRect(new SKRect(14, 38, 22, 46), glass);
        c.DrawRect(new SKRect(14, 38, 22, 46), outline);
        c.DrawRect(new SKRect(42, 38, 50, 46), glass);
        c.DrawRect(new SKRect(42, 38, 50, 46), outline);

        if (occupied)
        {
            switch (guest)
            {
                case HouseGuest.Cat: DrawSleepingHead(c); break;
                case HouseGuest.Hamster: DrawSleepingHamster(c); break;
                case HouseGuest.Dog: DrawSleepingDog(c); break;
                case HouseGuest.Gecko: DrawSleepingGecko(c); break;
                case HouseGuest.Goose: DrawSleepingGoose(c); break;
                case HouseGuest.Pig: DrawSleepingPig(c); break;
                case HouseGuest.Elephant: DrawSleepingElephant(c); break;
                case HouseGuest.Turtle: DrawSleepingTurtle(c); break;
                case HouseGuest.Duck: DrawSleepingDuck(c); break;
                case HouseGuest.Rabbit: DrawSleepingRabbit(c); break;
                case HouseGuest.Frog: DrawSleepingFrog(c); break;
                case HouseGuest.Penguin: DrawSleepingPenguin(c); break;
                case HouseGuest.Owl: DrawSleepingOwl(c); break;
                case HouseGuest.Fox: DrawSleepingFox(c); break;
                case HouseGuest.RedPanda: DrawSleepingRedPanda(c); break;
                case HouseGuest.Panda: DrawSleepingPanda(c); break;
                case HouseGuest.Monkey: DrawSleepingMonkey(c); break;
                case HouseGuest.Capybara: DrawSleepingCapybara(c); break;
                case HouseGuest.Hedgehog: DrawSleepingHedgehog(c); break;
                case HouseGuest.Sheep: DrawSleepingSheep(c); break;
                case HouseGuest.Otter: DrawSleepingOtter(c); break;
                case HouseGuest.Axolotl: DrawSleepingAxolotl(c); break;
                case HouseGuest.Dragon: DrawSleepingDragon(c); break;
                case HouseGuest.Snake: DrawSleepingSnake(c); break;
            }
            using var z = Stroke(0xFFDDEBFF, 1.8f);
            using var zo = Stroke(0xFF3A4A66, 3.4f);
            foreach (var p in new[] { z, zo })
            {
                using var big = new SKPath();
                big.MoveTo(48, 3); big.LineTo(56, 3); big.LineTo(48, 11); big.LineTo(56, 11);
                c.DrawPath(big, p);
                using var small = new SKPath();
                small.MoveTo(41, 8); small.LineTo(46, 8); small.LineTo(41, 13); small.LineTo(46, 13);
                c.DrawPath(small, p);
            }
        }
    }

    /// <summary>The sleeping cat's head resting in the doorway: calico patches, closed eyes, ears up.</summary>
    private static void DrawSleepingHead(SKCanvas c)
    {
        using var fur = Fill(0xFFFBF3E6);
        using var orange = Fill(0xFFD9822B);
        using var dark = Fill(0xFF3B2A22);
        using var pink = Fill(0xFFF2A7B0);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var lid = Stroke(0xFF2B1D16, 1.0f);

        using var ears = new SKPath();
        ears.MoveTo(25.8f, 54); ears.LineTo(27.4f, 45.5f); ears.LineTo(31, 51); ears.Close();
        ears.MoveTo(33, 51); ears.LineTo(36.6f, 45.5f); ears.LineTo(38.2f, 54); ears.Close();
        c.DrawPath(ears, fur);
        c.DrawPath(ears, outline);
        using var inner = new SKPath();
        inner.MoveTo(27.6f, 51.5f); inner.LineTo(28.2f, 48.2f); inner.LineTo(29.9f, 51); inner.Close();
        inner.MoveTo(34.1f, 51); inner.LineTo(35.8f, 48.2f); inner.LineTo(36.4f, 51.5f); inner.Close();
        c.DrawPath(inner, pink);

        var head = new SKRect(25, 49.5f, 39, 62);
        c.DrawOval(head, fur);
        c.Save();
        using (var clip = new SKPath())
        {
            clip.AddOval(head);
            c.ClipPath(clip, SKClipOperation.Intersect, true);
            c.DrawOval(new SKRect(22, 47, 31, 56), orange);
            c.DrawOval(new SKRect(33.5f, 47, 41, 54), dark);
        }
        c.Restore();
        c.DrawOval(head, outline);

        using var eyes = new SKPath();
        eyes.MoveTo(28, 56); eyes.QuadTo(29.5f, 57.4f, 31, 56);
        eyes.MoveTo(33, 56); eyes.QuadTo(34.5f, 57.4f, 36, 56);
        c.DrawPath(eyes, lid);
        c.DrawCircle(32, 58.6f, 0.9f, pink);
    }

    /// <summary>Closed sleepy eyes and a small nose, shared by the doorway heads.</summary>
    private static void DrawSleepyFace(SKCanvas c, float eyeY, uint noseArgb)
    {
        using var lid = Stroke(0xFF2B1D16, 1.0f);
        using var nose = Fill(noseArgb);
        using var eyes = new SKPath();
        eyes.MoveTo(28, eyeY); eyes.QuadTo(29.5f, eyeY + 1.4f, 31, eyeY);
        eyes.MoveTo(33, eyeY); eyes.QuadTo(34.5f, eyeY + 1.4f, 36, eyeY);
        c.DrawPath(eyes, lid);
        c.DrawCircle(32, eyeY + 2.6f, 0.9f, nose);
    }

    /// <summary>The sleeping hamster in the doorway: golden fur, white cheeks, small round ears.</summary>
    private static void DrawSleepingHamster(SKCanvas c)
    {
        using var fur = Fill(0xFFEBAD5E);
        using var white = Fill(0xFFFFF8EE);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);

        foreach (var x in new[] { 26.6f, 37.4f })
        {
            c.DrawCircle(x, 51, 2.8f, fur);
            c.DrawCircle(x, 51, 2.8f, outline);
            c.DrawCircle(x, 51.2f, 1.4f, pink);
        }

        var head = new SKRect(24, 50, 40, 62.5f);
        c.DrawOval(head, fur);
        c.Save();
        using (var clip = new SKPath())
        {
            clip.AddOval(head);
            c.ClipPath(clip, SKClipOperation.Intersect, true);
            c.DrawOval(new SKRect(25.5f, 56, 38.5f, 65), white); // cheeks and muzzle
        }
        c.Restore();
        c.DrawOval(head, outline);
        DrawSleepyFace(c, 55.5f, 0xFFF2A0A8);
    }

    /// <summary>The sleeping dog in the doorway: orange coat, white muzzle, pointed ears.</summary>
    private static void DrawSleepingDog(SKCanvas c)
    {
        using var fur = Fill(0xFFD98A3D);
        using var white = Fill(0xFFFFF8EE);
        using var innerEar = Fill(0xFFF0DFC4);
        using var outline = Stroke(0xFF2B1D16, 1.2f);

        using var ears = new SKPath();
        ears.MoveTo(25.4f, 54); ears.LineTo(26.6f, 44.5f); ears.LineTo(31.4f, 50.5f); ears.Close();
        ears.MoveTo(32.6f, 50.5f); ears.LineTo(37.4f, 44.5f); ears.LineTo(38.6f, 54); ears.Close();
        c.DrawPath(ears, fur);
        c.DrawPath(ears, outline);
        using var inner = new SKPath();
        inner.MoveTo(27.2f, 51.5f); inner.LineTo(27.6f, 47.6f); inner.LineTo(29.9f, 50.6f); inner.Close();
        inner.MoveTo(34.1f, 50.6f); inner.LineTo(36.4f, 47.6f); inner.LineTo(36.8f, 51.5f); inner.Close();
        c.DrawPath(inner, innerEar);

        var head = new SKRect(25, 49.5f, 39, 62);
        c.DrawOval(head, fur);
        c.Save();
        using (var clip = new SKPath())
        {
            clip.AddOval(head);
            c.ClipPath(clip, SKClipOperation.Intersect, true);
            c.DrawOval(new SKRect(27.5f, 56.5f, 36.5f, 64), white); // muzzle
        }
        c.Restore();
        c.DrawOval(head, outline);
        c.DrawCircle(29, 54, 0.8f, white); // shiba eyebrow dots
        c.DrawCircle(35, 54, 0.8f, white);
        DrawSleepyFace(c, 56, 0xFF2A2422);
    }

    /// <summary>
    /// The sleeping gecko in the doorway, matching its front view: a slim neck and a smooth head that narrows to a
    /// rounded crown, closed eyes high on the sides, a few brown spots, pink cheeks, the wide upturned smile and a pale
    /// lower jaw.
    /// </summary>
    private static void DrawSleepingGecko(SKCanvas c)
    {
        using var skin = Fill(0xFFF5C451);
        using var spot = Fill(0xFF8B5A2B);
        using var chin = Fill(0xFFFFF8EE);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.1f);

        var neck = new SKRect(28, 57, 36, 66);
        c.DrawOval(neck, skin);
        c.DrawOval(neck, outline);

        // one smooth outline: a wide lower head with a narrower crown, so it reads slim rather than as a ball
        using var head = new SKPath();
        head.MoveTo(32, 46.6f);
        head.CubicTo(36.4f, 46.6f, 37.6f, 49.2f, 38.2f, 51.2f);
        head.CubicTo(40.6f, 52.4f, 41.2f, 55.2f, 40.2f, 57.2f);
        head.CubicTo(38.6f, 60.6f, 35.2f, 61.6f, 32, 61.6f);
        head.CubicTo(28.8f, 61.6f, 25.4f, 60.6f, 23.8f, 57.2f);
        head.CubicTo(22.8f, 55.2f, 23.4f, 52.4f, 25.8f, 51.2f);
        head.CubicTo(26.4f, 49.2f, 27.6f, 46.6f, 32, 46.6f);
        head.Close();
        c.DrawPath(head, skin);
        c.Save();
        c.ClipPath(head, SKClipOperation.Intersect, true);
        c.DrawOval(new SKRect(27.4f, 59.4f, 36.6f, 63.4f), chin); // pale chin under the smile
        c.DrawCircle(32, 49, 1.1f, spot);
        c.DrawCircle(29.4f, 50.4f, 0.8f, spot);
        c.DrawCircle(34.6f, 50.4f, 0.8f, spot);
        c.Restore();
        c.DrawPath(head, outline);

        using var eyes = new SKPath(); // closed eyes, high on the sides like a gecko's
        eyes.MoveTo(24.6f, 53.2f); eyes.QuadTo(26.4f, 55, 28.2f, 53.2f);
        eyes.MoveTo(35.8f, 53.2f); eyes.QuadTo(37.6f, 55, 39.4f, 53.2f);
        c.DrawPath(eyes, line);
        c.DrawCircle(26.6f, 56.4f, 1.0f, pink);
        c.DrawCircle(37.4f, 56.4f, 1.0f, pink);
        using var smile = new SKPath(); // the wide smile, corners turned up
        smile.MoveTo(25.6f, 56.4f); smile.QuadTo(32, 62, 38.4f, 56.4f);
        c.DrawPath(smile, line);
        c.DrawCircle(30.9f, 55.2f, 0.45f, spot); // nostrils
        c.DrawCircle(33.1f, 55.2f, 0.45f, spot);
    }

    /// <summary>
    /// The sleeping goose in the doorway, matching its front view: the long white neck pokes out of the door and the
    /// round head nods slightly to one side, closed eyes on its sides, pink cheeks and the orange beak with its smirk.
    /// </summary>
    private static void DrawSleepingGoose(SKCanvas c)
    {
        using var white = Fill(0xFFFFF8EE);
        using var grey = Fill(0xFFD3D9E2);
        using var beak = Fill(0xFFF79A2C);
        using var beakShade = Fill(0xFFCC6A1C);
        using var pink = Fill(0xFFF2A0A8);
        using var outline = Stroke(0xFF2B1D16, 1.2f);
        using var line = Stroke(0xFF2B1D16, 1.0f);

        // the neck rises from the bottom of the doorway, a little grey shading on one side
        using var neck = new SKPath();
        neck.MoveTo(28.4f, 64.5f);
        neck.CubicTo(28.6f, 60, 29.4f, 56, 30.2f, 52);
        neck.LineTo(35.4f, 52.4f);
        neck.CubicTo(35.2f, 56.4f, 35.4f, 60.2f, 35.8f, 64.5f);
        neck.Close();
        c.DrawPath(neck, white);
        c.Save();
        c.ClipPath(neck, SKClipOperation.Intersect, true);
        c.DrawRect(new SKRect(34, 54, 37, 65), grey);
        c.Restore();
        c.DrawPath(neck, outline);

        var head = new SKRect(25.6f, 44.6f, 38.6f, 55.4f);
        c.Save();
        c.RotateDegrees(-8, 32, 50);
        c.DrawOval(head, white);
        c.DrawOval(head, outline);
        using var eyes = new SKPath(); // closed eyes, set on the sides of the head
        eyes.MoveTo(26.8f, 48.6f); eyes.QuadTo(28.2f, 50, 29.6f, 48.6f);
        eyes.MoveTo(34.6f, 48.6f); eyes.QuadTo(36, 50, 37.4f, 48.6f);
        c.DrawPath(eyes, line);
        c.DrawCircle(27.6f, 51.6f, 0.9f, pink);
        c.DrawCircle(36.6f, 51.6f, 0.9f, pink);
        var bill = new SKRect(28.6f, 49.4f, 35.6f, 54.6f); // the beak toward us
        c.DrawOval(bill, beak);
        c.Save();
        c.ClipRect(new SKRect(28, 52.4f, 36, 55));
        c.DrawOval(bill, beakShade);
        c.Restore();
        c.DrawOval(bill, outline);
        using var smirk = new SKPath(); // the beak line, turned up at one corner
        smirk.MoveTo(29.6f, 52.2f); smirk.QuadTo(32, 53.4f, 34.2f, 52.4f); smirk.LineTo(35, 51.4f);
        c.DrawPath(smirk, line);
        c.Restore();
    }

    private static void DrawBowl(SKCanvas c, bool full)
    {
        using var dish = Fill(0xFF5B8DB8);
        using var rim = Fill(0xFF86B3D6);
        using var inner = Fill(0xFF2E4C68);
        using var food = Fill(0xFFB8793A);
        using var outline = Stroke(0xFF2A3F55, 1.5f);

        using var bodyPath = new SKPath();
        bodyPath.MoveTo(10, 50);
        bodyPath.LineTo(54, 50);
        bodyPath.LineTo(48, 63);
        bodyPath.LineTo(16, 63);
        bodyPath.Close();
        c.DrawPath(bodyPath, dish);
        c.DrawPath(bodyPath, outline);
        c.DrawRoundRect(new SKRect(14, 61, 50, 64), 1.5f, 1.5f, dish);

        var rimRect = new SKRect(8, 43, 56, 57);
        c.DrawOval(rimRect, rim);
        c.DrawOval(rimRect, outline);
        c.DrawOval(new SKRect(12, 45, 52, 55), inner);

        if (full)
        {
            foreach (var (x, y, r) in new[] { (24f, 48f, 4f), (32f, 46f, 4.5f), (40f, 48f, 4f), (28f, 43f, 3.5f), (36f, 42f, 3.5f) })
            {
                c.DrawCircle(x, y, r, food);
                c.DrawCircle(x, y, r, outline);
            }
        }
    }
}
