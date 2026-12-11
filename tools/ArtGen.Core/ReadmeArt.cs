// README images for the project page: the five built-in pets side by side, and a small mock desktop scene built from real
// frames. Pet pixels come straight from the code-drawn frames (the same ones the packs are encoded from) and are scaled
// nearest-neighbour; the window and taskbar in the scene are plain neutral shapes, not any real system UI.
using SkiaSharp;

namespace ArtGen.Core;

/// <summary>
/// The house and bowl are drawn by the app (DesktopPet.Platform.Windows.PropSprites), which ArtGen.Core does not reference.
/// The CLI passes them in; without them the scene is drawn without the props.
/// </summary>
/// <param name="HouseWithSleeper">Size in px to the house with a sleeping pet in the doorway (bottom edge = floor).</param>
/// <param name="FullBowl">Size in px to the full bowl (bottom edge = floor).</param>
public sealed record ReadmeProps(Func<int, SKBitmap> HouseWithSleeper, Func<int, SKBitmap> FullBowl);

public static class ReadmeArt
{
    public const string LineupFile = "pets-lineup.png";
    public const string SceneFile = "scene.png";
    public const int LineupWidth = 1080, LineupHeight = 300;
    public const int SceneWidth = 1200, SceneHeight = 560;

    private const int LineupScale = 3, SceneScale = 2;

    /// <summary>The built-in pets in Settings order, with their frame source.</summary>
    public static IReadOnlyList<(string Name, Func<string, IReadOnlyList<char[,]>> Frames)> Pets { get; } =
    [
        ("Cat", CatV3Art.FramesFor),
        (HamsterArt.DisplayName, HamsterArt.FramesFor),
        (DogArt.DisplayName, DogArt.FramesFor),
        (GeckoArt.DisplayName, GeckoArt.FramesFor),
        (GooseArt.DisplayName, GooseArt.FramesFor),
    ];

    /// <summary>Writes <see cref="LineupFile"/> and <see cref="SceneFile"/> into <paramref name="dir"/> and returns their paths.</summary>
    public static IReadOnlyList<string> Write(string dir, ReadmeProps? props)
    {
        Directory.CreateDirectory(dir);
        var lineup = Path.Combine(dir, LineupFile);
        var scene = Path.Combine(dir, SceneFile);
        File.WriteAllBytes(lineup, Lineup());
        File.WriteAllBytes(scene, Scene(props));
        return [lineup, scene];
    }

    /// <summary>The five pets at 3x in their happy idle pose with their names, on a soft rounded card (transparent outside).</summary>
    public static byte[] Lineup()
    {
        using var bmp = new SKBitmap(new SKImageInfo(LineupWidth, LineupHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);

        var card = new SKRoundRect(new SKRect(1, 1, LineupWidth - 1, LineupHeight - 1), 28);
        using (var fill = new SKPaint { IsAntialias = true })
        {
            fill.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, LineupHeight),
                [new SKColor(0xFF, 0xF4, 0xE4), new SKColor(0xE8, 0xF1, 0xFF)], SKShaderTileMode.Clamp);
            canvas.DrawRoundRect(card, fill);
        }
        using (var border = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, Color = new SKColor(0x8A, 0x93, 0xA6, 0x55) })
            canvas.DrawRoundRect(card, border);

        const int margin = 40, floor = 222;
        var cell = (LineupWidth - 2 * margin) / Pets.Count;
        using var shadow = new SKPaint { IsAntialias = true, Color = new SKColor(0x40, 0x48, 0x60, 0x26) };
        using var ink = new SKPaint { IsAntialias = true, Color = new SKColor(0x3A, 0x40, 0x4E) };
        using var font = new SKFont(Typeface(), 26);
        for (var i = 0; i < Pets.Count; i++)
        {
            var frame = Pets[i].Frames("idle_happy")[0];
            var b = Bounds(frame);
            var cx = margin + cell * i + cell / 2;
            var w = (b.Right - b.Left) * LineupScale;
            canvas.DrawOval(new SKRect(cx - w / 2f + 6, floor - 7, cx + w / 2f - 6, floor + 7), shadow);
            DrawSprite(canvas, frame, cx - w / 2 - b.Left * LineupScale, floor - b.Bottom * LineupScale, LineupScale);
            canvas.DrawText(Pets[i].Name, cx, floor + 50, SKTextAlign.Center, font, ink);
        }
        return Png(bmp, canvas);
    }

    /// <summary>
    /// A mock desktop: a plain window, a taskbar strip, and the pets doing things built from real frames (one walks on the
    /// taskbar, one sits on the window top, one climbs the window side, one sleeps in the house, one pecks beside the bowl).
    /// </summary>
    public static byte[] Scene(ReadmeProps? props)
    {
        const int w = SceneWidth, h = SceneHeight, taskbar = 52, floor = h - taskbar;
        using var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);

        var card = new SKRoundRect(new SKRect(0, 0, w, h), 24);
        canvas.Save();
        canvas.ClipRoundRect(card, SKClipOperation.Intersect, true);

        // wallpaper: soft sky gradient with two gentle hills
        using (var sky = new SKPaint { IsAntialias = true })
        {
            sky.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, h),
                [new SKColor(0x9F, 0xC9, 0xF5), new SKColor(0xD9, 0xCF, 0xF6)], SKShaderTileMode.Clamp);
            canvas.DrawRect(0, 0, w, h, sky);
        }
        using (var hill = new SKPaint { IsAntialias = true, Color = new SKColor(0xFF, 0xFF, 0xFF, 0x30) })
        {
            canvas.DrawOval(new SKRect(-200, 360, 620, 760), hill);
            canvas.DrawOval(new SKRect(520, 400, 1500, 800), hill);
        }
        using (var sun = new SKPaint { IsAntialias = true, Color = new SKColor(0xFF, 0xF6, 0xD8, 0xB0) })
            canvas.DrawCircle(140, 110, 46, sun);

        // a plain window
        var win = new SKRect(420, 128, 940, 400);
        DrawWindow(canvas, win);

        // the taskbar strip: neutral bar with a few plain rounded tiles, no logos
        using (var bar = new SKPaint { Color = new SKColor(0x2C, 0x33, 0x42, 0xF0) })
            canvas.DrawRect(0, floor, w, taskbar, bar);
        using (var edge = new SKPaint { Color = new SKColor(0xFF, 0xFF, 0xFF, 0x30) })
            canvas.DrawRect(0, floor, w, 1, edge);
        var tiles = new[] { 0xFF6C7A93u, 0xFF7E9CC8u, 0xFF8FB89Au, 0xFFC9A46Eu, 0xFF9C8CC4u };
        using (var tile = new SKPaint { IsAntialias = true })
            for (var i = 0; i < tiles.Length; i++)
            {
                tile.Color = new SKColor(tiles[i]);
                var x = w / 2f - tiles.Length * 22 + i * 44 + 6;
                canvas.DrawRoundRect(new SKRect(x, floor + 12, x + 30, floor + 42), 7, 7, tile);
            }
        using (var clock = new SKPaint { IsAntialias = true, Color = new SKColor(0xFF, 0xFF, 0xFF, 0x90) })
        {
            canvas.DrawRoundRect(new SKRect(w - 92, floor + 16, w - 28, floor + 23), 3, 3, clock);
            canvas.DrawRoundRect(new SKRect(w - 84, floor + 29, w - 36, floor + 35), 3, 3, clock);
        }

        // props on the taskbar: the house with a sleeping pet and the full bowl
        if (props != null)
        {
            using var house = props.HouseWithSleeper(64 * SceneScale);
            canvas.DrawBitmap(house, 1010, floor - house.Height);
            using var bowl = props.FullBowl(64 * SceneScale);
            canvas.DrawBitmap(bowl, 764, floor - bowl.Height);
        }

        // the pets
        Place(canvas, CatV3Art.FramesFor("sit_a")[0], 640, (int)win.Top);               // sits on the window top
        var climb = GeckoArt.FramesFor("climb")[1];                                        // climbs the window's left side
        var cb = Bounds(climb);
        DrawSprite(canvas, climb, (int)win.Left - cb.Right * SceneScale + 2, 200 - cb.Top * SceneScale, SceneScale);
        Place(canvas, DogArt.FramesFor("walk")[2], 230, floor);                           // walks along the taskbar
        Place(canvas, GooseArt.FramesFor("eat")[1], 716, floor);                          // pecks corn beside the bowl

        canvas.Restore();
        return Png(bmp, canvas);
    }

    private static void DrawWindow(SKCanvas canvas, SKRect r)
    {
        using (var shade = new SKPaint { IsAntialias = true, Color = new SKColor(0x20, 0x28, 0x40, 0x30) })
        {
            shade.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 10);
            canvas.DrawRoundRect(new SKRect(r.Left + 4, r.Top + 8, r.Right + 4, r.Bottom + 10), 12, 12, shade);
        }
        using var body = new SKPaint { IsAntialias = true, Color = new SKColor(0xFB, 0xFC, 0xFE) };
        canvas.DrawRoundRect(r, 12, 12, body);
        canvas.Save();
        canvas.ClipRoundRect(new SKRoundRect(r, 12), SKClipOperation.Intersect, true);
        using (var title = new SKPaint { Color = new SKColor(0xE6, 0xEA, 0xF1) })
            canvas.DrawRect(r.Left, r.Top, r.Width, 38, title);
        canvas.Restore();
        using (var dot = new SKPaint { IsAntialias = true, Color = new SKColor(0xB4, 0xBC, 0xCA) })
            for (var i = 0; i < 3; i++) canvas.DrawCircle(r.Right - 24 - i * 22, r.Top + 19, 6, dot);
        using (var titleText = new SKPaint { IsAntialias = true, Color = new SKColor(0xB4, 0xBC, 0xCA) })
            canvas.DrawRoundRect(new SKRect(r.Left + 18, r.Top + 15, r.Left + 150, r.Top + 23), 4, 4, titleText);
        // content: a heading, a picture block and a few text lines
        using var line = new SKPaint { IsAntialias = true, Color = new SKColor(0xDA, 0xDF, 0xE8) };
        using var accent = new SKPaint { IsAntialias = true, Color = new SKColor(0xC4, 0xD8, 0xF2) };
        canvas.DrawRoundRect(new SKRect(r.Left + 28, r.Top + 62, r.Left + 260, r.Top + 76), 6, 6, accent);
        canvas.DrawRoundRect(new SKRect(r.Right - 180, r.Top + 62, r.Right - 28, r.Top + 170), 10, 10, accent);
        float[] widths = [300, 280, 310, 240, 290, 200];
        for (var i = 0; i < widths.Length; i++)
        {
            var y = r.Top + 98 + i * 26;
            var right = y + 10 < r.Top + 170 ? Math.Min(r.Left + 28 + widths[i], r.Right - 200) : r.Left + 28 + widths[i] + 120;
            canvas.DrawRoundRect(new SKRect(r.Left + 28, y, right, y + 10), 5, 5, line);
        }
        using var frame = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, Color = new SKColor(0xB8, 0xC0, 0xCE) };
        canvas.DrawRoundRect(r, 12, 12, frame);
    }

    /// <summary>Draws a frame at scene scale with its art's bottom row on <paramref name="floor"/>, centred on <paramref name="cx"/>.</summary>
    private static void Place(SKCanvas canvas, char[,] frame, int cx, int floor)
    {
        var b = Bounds(frame);
        var w = (b.Right - b.Left) * SceneScale;
        DrawSprite(canvas, frame, cx - w / 2 - b.Left * SceneScale, floor - b.Bottom * SceneScale, SceneScale);
    }

    /// <summary>Opaque bounds of a frame in frame pixels (Right/Bottom exclusive).</summary>
    public static (int Left, int Top, int Right, int Bottom) Bounds(char[,] f)
    {
        int l = f.GetLength(1), t = f.GetLength(0), r = 0, b = 0;
        for (var y = 0; y < f.GetLength(0); y++)
            for (var x = 0; x < f.GetLength(1); x++)
                if (f[y, x] != '.')
                {
                    l = Math.Min(l, x); t = Math.Min(t, y);
                    r = Math.Max(r, x + 1); b = Math.Max(b, y + 1);
                }
        return (l, t, r, b);
    }

    /// <summary>Nearest-neighbour blit: each frame pixel becomes a solid scale x scale square.</summary>
    private static void DrawSprite(SKCanvas canvas, char[,] f, int ox, int oy, int scale)
    {
        using var dot = new SKPaint { IsAntialias = false };
        var fw = f.GetLength(1);
        for (var y = 0; y < f.GetLength(0); y++)
            for (var x = 0; x < fw; x++)
            {
                if (f[y, x] == '.') continue;
                dot.Color = new SKColor(PetPalette.Colors[f[y, x]]);
                canvas.DrawRect(ox + x * scale, oy + y * scale, scale, scale, dot);
            }
    }

    private static SKTypeface Typeface() =>
        SKTypeface.FromFamilyName("Segoe UI", SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.Default;

    private static byte[] Png(SKBitmap bmp, SKCanvas canvas)
    {
        canvas.Flush();
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
