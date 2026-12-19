// Shared bits for the new code-drawn species (hamster, dog, gecko, goose): an extended palette, small drawing helpers on top of the
// v3 cat's Canvas/Mask, and preview rendering (labelled upscaled sheet and a 1x actual-size strip).
// The cat's palette and output are untouched: GridArt.Palette stays at 7 colours, this palette is a superset.
using SkiaSharp;

namespace ArtGen.Core;

public static class PetPalette
{
    /// <summary>GridArt.Palette plus the species colours: G/g golden hamster fur, R/r dog collar, Y/y/B/p gecko, S/s/N/n goose.</summary>
    public static readonly IReadOnlyDictionary<char, uint> Colors = Build();

    private static Dictionary<char, uint> Build()
    {
        var d = new Dictionary<char, uint>(GridArt.Palette)
        {
            ['G'] = 0xFFEBAD5E, // golden hamster fur
            ['g'] = 0xFFC98A42, // golden shade
            ['R'] = 0xFFD8504D, // collar
            ['r'] = 0xFFA83A3E, // collar shade
            ['Y'] = 0xFFF5C451, // gecko yellow
            ['y'] = 0xFFD99A3A, // gecko shade (far legs, tail tip)
            ['B'] = 0xFF8B5A2B, // gecko spots and tail bands
            ['p'] = 0xFFB8505E, // open mouth (yawn)
            ['S'] = 0xFFD3D9E2, // goose grey shading (wings, back)
            ['s'] = 0xFF98A1B0, // goose darker grey (feather lines, far wing)
            ['N'] = 0xFFF79A2C, // goose beak and feet orange
            ['n'] = 0xFFCC6A1C, // goose orange shade (lower beak, far foot)
            ['V'] = 0xFF7CC34A, // frog and turtle green
            ['v'] = 0xFF4F8F3A, // green shade
            ['M'] = 0xFFB5E07A, // light green
        };
        return d;
    }

    public static byte[] EncodePng(char[,] g)
    {
        var h = g.GetLength(0); var w = g.GetLength(1);
        using var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                bmp.SetPixel(x, y, g[y, x] == '.' ? SKColors.Transparent : new SKColor(Colors[g[y, x]]));
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}

/// <summary>
/// Pack writer for the new species: the v3 cat's 32 strip names, fps and loop flags with the species' own frame counts,
/// encoded with <see cref="PetPalette"/> (the cat's encoder and output are untouched). The winged species add
/// <see cref="FlightStrips"/> after them (ADR 0023).
/// </summary>
public static class PetPack
{
    private static readonly Lazy<IReadOnlyList<StripSpec>> CatStrips = new(CatV3Art.Strips);

    public static IReadOnlyList<string> StripNames => CatStrips.Value.Select(s => s.Name).ToList();

    /// <summary>ADR 0023: the wingbeat and the glide.</summary>
    public static readonly IReadOnlyList<StripSpec> FlightStrips = [new("fly", 4, 10, true), new("glide", 2, 4, true)];

    public static IReadOnlyList<string> WingedStripNames => StripNames.Concat(FlightStrips.Select(s => s.Name)).ToList();

    private static IEnumerable<StripSpec> All(IReadOnlyList<StripSpec>? extraStrips) => CatStrips.Value.Concat(extraStrips ?? []);

    public static IReadOnlyList<StripSpec> Strips(Func<string, IReadOnlyList<char[,]>> framesFor,
        IReadOnlyList<StripSpec>? extraStrips = null) =>
        All(extraStrips).Select(s => s with { Frames = framesFor(s.Name).Count }).ToList();

    public static IReadOnlyDictionary<string, byte[]> Generate(string displayName, Func<string, IReadOnlyList<char[,]>> framesFor,
        IReadOnlyList<VariantSpec> variants, IReadOnlyList<StripSpec>? extraStrips = null)
    {
        var all = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var strips = new List<StripSpec>();
        foreach (var s in All(extraStrips))
        {
            var frames = framesFor(s.Name);
            foreach (var f in frames)
                for (var i = 0; i < 64; i++)
                    if (f[0, i] != '.' || f[i, 0] != '.' || f[i, 63] != '.') throw new InvalidOperationException($"{s.Name}: art touches a frame edge");
            var strip = GridArt.EncodeStrip(frames);
            if (frames.Count > GridArt.MaxFrames || strip.GetLength(1) > GridArt.MaxStripWidth)
                throw new InvalidOperationException($"{s.Name}: exceeds strip limits");
            var png = PetPalette.EncodePng(strip);
            if (png.Length > GridArt.MaxBytes) throw new InvalidOperationException($"{s.Name}: PNG too large");
            all[s.Name + ".png"] = png;
            strips.Add(s with { Frames = frames.Count });
        }
        all["pack.json"] = new System.Text.UTF8Encoding(false).GetBytes(PackSpec.ManifestJson(displayName, strips, variants));
        return all;
    }
}

internal static class PetParts
{
    public static bool In(double x, double y, V c, double rx, double ry) =>
        (x - c.X) * (x - c.X) / (rx * rx) + (y - c.Y) * (y - c.Y) / (ry * ry) <= 1;

    public static double Sin(double turns) => Math.Sin(turns * 2 * Math.PI);

    public static Canvas Draw(Action<Canvas> a) { var c = new Canvas(); a(c); return c; }

    /// <summary>Two sleeping z's rising with the phase (0..1), as on the cat.</summary>
    public static void Zzz(Canvas c, int x, int y, double phase)
    {
        var zx = x + (int)(phase * 3); var zy = y - (int)(phase * 10);
        c.Stamp(zx, zy, "KKKK", "..K.", ".K..", "KKKK");
        c.Stamp(zx - 5, zy + 6, "KKK", ".K.", "KKK");
    }

    /// <summary>Paints a mask with one fill colour.</summary>
    public static void Fill(Canvas c, Mask m, char col) => c.Paint(m, (_, _) => col);

    /// <summary>Like Canvas.Paint but with a lighter outline colour (small props that must read on dark fur and paws).</summary>
    public static void PaintSoft(Canvas c, Mask m, char outline, Func<double, double, char> fill)
    {
        const int n = Mask.N;
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                if (m.M[y, x]) continue;
                if ((x > 0 && m.M[y, x - 1]) || (x < n - 1 && m.M[y, x + 1]) || (y > 0 && m.M[y - 1, x]) || (y < n - 1 && m.M[y + 1, x]))
                    c.P[y, x] = outline;
            }
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
                if (m.M[y, x]) c.P[y, x] = fill(x + 0.5, y + 0.5);
    }

    /// <summary>Gait helper: paw x and lift for a phase, stance part slides back, swing part arcs forward.</summary>
    public static (double X, double Y) Step(double phase, double home, double ground, double half, double lift)
    {
        phase -= Math.Floor(phase);
        const double stance = 0.6;
        if (phase < stance) return (home + half - 2 * half * (phase / stance), ground);
        var u = (phase - stance) / (1 - stance);
        return (home - half + 2 * half * u, ground - lift * Math.Sin(u * Math.PI) - (lift > 0 ? 0.6 : 0));
    }
}

/// <summary>Preview renderers for a species: one labelled row per animation, and an actual-size strip.</summary>
public static class PetSheets
{
    public static byte[] Sheet(string title, IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> rows, int scale)
    {
        const int label = 110, head = 34;
        var cell = 64 * scale + 4;
        var width = label + rows.Max(r => r.Frames.Count) * cell;
        var height = head + rows.Count * cell;
        using var bmp = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(new SKColor(0x70, 0x78, 0x88));
        using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var back = new SKPaint { Color = new SKColor(0x88, 0x90, 0xA0) };
        using var dot = new SKPaint();
        using var font = new SKFont(SKTypeface.Default, 16);
        using var big = new SKFont(SKTypeface.Default, 22);
        canvas.DrawText(title, 6, 26, SKTextAlign.Left, big, ink);
        var y0 = head;
        foreach (var (name, frames) in rows)
        {
            canvas.DrawText(name, 6, y0 + 24, SKTextAlign.Left, font, ink);
            canvas.DrawText(frames.Count + " fr", 6, y0 + 44, SKTextAlign.Left, font, ink);
            for (var i = 0; i < frames.Count; i++)
            {
                var ox = label + i * cell;
                canvas.DrawRect(ox, y0, 64 * scale, 64 * scale, back);
                Blit(canvas, dot, frames[i], ox, y0, scale);
            }
            y0 += cell;
        }
        return Png(bmp, canvas);
    }

    /// <summary>
    /// Every frame at 1x on a light and a dark desktop-like background, with the cat's idle frame first for scale.
    /// </summary>
    public static byte[] ActualSize(IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> rows, char[,] reference)
    {
        const int label = 70, gap = 4;
        var width = label + (rows.Max(r => r.Frames.Count) + 1) * (64 + gap) + 64 + gap;
        var height = rows.Count * 2 * (64 + gap) + gap;
        using var bmp = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(new SKColor(0x30, 0x34, 0x3C));
        using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var light = new SKPaint { Color = new SKColor(0xDD, 0xE4, 0xEE) };
        using var dark = new SKPaint { Color = new SKColor(0x1E, 0x3A, 0x5F) };
        using var dot = new SKPaint();
        using var font = new SKFont(SKTypeface.Default, 12);
        var y0 = gap;
        foreach (var (name, frames) in rows)
        {
            foreach (var bg in new[] { light, dark })
            {
                canvas.DrawText(name, 4, y0 + 36, SKTextAlign.Left, font, ink);
                canvas.DrawRect(label, y0, width - label - gap, 64, bg);
                Blit(canvas, dot, reference, label, y0, 1);
                for (var i = 0; i < frames.Count; i++) Blit(canvas, dot, frames[i], label + (i + 1) * (64 + gap) + 8, y0, 1);
                y0 += 64 + gap;
            }
        }
        return Png(bmp, canvas);
    }

    private static void Blit(SKCanvas canvas, SKPaint dot, char[,] f, int ox, int oy, int scale)
    {
        for (var y = 0; y < f.GetLength(0); y++)
            for (var x = 0; x < f.GetLength(1); x++)
            {
                if (f[y, x] == '.') continue;
                dot.Color = new SKColor(PetPalette.Colors[f[y, x]]);
                canvas.DrawRect(ox + x * scale, oy + y * scale, scale, scale, dot);
            }
    }

    private static byte[] Png(SKBitmap bmp, SKCanvas canvas)
    {
        canvas.Flush();
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
