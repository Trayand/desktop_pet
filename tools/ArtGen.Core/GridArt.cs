// Grids, palette, transforms and PNG/ICO encoding for the original placeholder art (D-01). No third-party sprites.
// Owner art direction 2026-10-30: chibi calico cat, sitting, facing front.
// Frames are hand-authored as 32x32 LOGICAL grids of string literals (one string per row) and expanded
// 2x2 onto the 64x64 canvas. Tray faces are hand-authored 1:1 at 32/24/16. Alpha is strictly 0 or 255
// (OVL-01: visible shape == clickable shape), so there is deliberately no ground shadow.
// Deterministic by construction: pure functions of the literals below, no clocks, no ambient state.
using SkiaSharp;

namespace ArtGen.Core;

public static class GridArt
{
    // Palette (UI-SPEC "Pet Sprite Spec"): 7 colors, the eye/mouth reuse the outline color.
    public static readonly IReadOnlyDictionary<char, uint> Palette = new Dictionary<char, uint>()
    {
        ['K'] = 0xFF2A2422, // outline / eye / mouth
        ['W'] = 0xFFFFF8EE, // white (warm, never pure white)
        ['C'] = 0xFFF0DFC4, // cream shade
        ['O'] = 0xFFD98A3D, // orange patch
        ['o'] = 0xFFB86A2B, // orange shade
        ['D'] = 0xFF4A3A33, // dark patch
        ['P'] = 0xFFF2A0A8, // pink: inner ear, blush
    };

    // ---- 32x32 logical frames ------------------------------------------
    // Legend: . transparent  K outline  W white  C cream  O orange  o orange shade  D dark patch  P pink
    // Cols 0-3 and 28-31 stay empty (8 canvas px margin); the last row (31) is the ground line.

    public static readonly string[] Blank3 =
    [
        "................................",
        "................................",
        "................................",
    ];

    // Idle 0: sitting, eyes open. Head rows 3-18, body rows 19-31.
    public static readonly string[] Idle0 = TallerHead(
    [
        .. Blank3,
        "........K..............K........", // 3  ear tips
        ".......KOK............KDK.......", // 4
        "......KOPOK..........KDPDK......", // 5
        ".....KOOPOOK........KDDPDDK.....", // 6
        "....KOOOOOOOKKKKKKKKDDDDDDDK....", // 7  head top
        "....KOOOOOOOOOWWWWWWWDDDDDDK....", // 8
        "....KOOOOOOOOWWWWWWWWWWDDDDK....", // 9
        "....KoooooooWWWWWWWWWWWWWDDK....", // 10
        "....KoooWKKWWWWWWWWWWKKWWDDK....", // 11 eyes (2x3)
        "....KWWWWKKWWWWWWWWWWKKWWWWK....", // 12
        "....KWWWWKKWWWWWWWWWWKKWWWWK....", // 13
        "....KWWPPWWWWWWWWWWWWWWPPWWK....", // 14 blush
        "....KWWPPWWWWWKWWKWWWWWPPWWK....", // 15 mouth
        ".....KWWWWWWWWWKKWWWWWWWWWK.....", // 16
        "......KCCCCCCCCCCCCCCCCCCK......", // 17
        "......KKKKKKKKKKKKKKKKKKKK......", // 18 chin
        ".......KCCCCCCCCCCCCCCCCK.......", // 19 body, head shadow on chest
        ".......KWWWWWWWWWWWWWWWWKKK.....", // 20 tail cap
        ".......KWWWWWWWWWWWWWWWWKOOK....", // 21 tail tip
        ".......KWWWWWWWWWWWWWWWWKOOK....", // 22
        "......KWWWWWWWWWWWWWWDDDKooK....", // 23
        "......KCCWWWWWWWWWWWWDDDKWWK....", // 24
        "......KCCCWWWWWWWWWWWDDDKWWK....", // 25
        "......KCCCWWWWWWWWWWWDDDKWWK....", // 26
        "......KCCCWWWWWWWWWWWDDDKWWK....", // 27
        "......KCCCWWWWWWWWWWWCCCKWWK....", // 28
        "......KCCCWWWWWKKWWWWCCCKWWK....", // 29 paws
        ".......KCCWWWWWKKWWWWCCCKWWK....", // 30
        "........KKKKKKKKKKKKKKKKKKK.....", // 31 ground line
    ]);

    // Idle 1: tail tip 1 row lower, two chest pixels shaded (breathing). Silhouette moves by 1 tail pixel row.
    public static readonly string[] Idle1 = Replace(Idle0, new()
    {
        [20] = ".......KWWWWWWWCCWWWWWWWK.......",
        [21] = ".......KWWWWWWWWWWWWWWWWKKK.....",
        [22] = ".......KWWWWWWWWWWWWWWWWKOOK....",
    });

    // Blink: eyes become closed curves.
    public static readonly string[] Blink = Replace(Idle0, new()
    {
        [11] = "....KoooWWWWWWWWWWWWWWWWWDDK....",
        [12] = "....KWWWKWWKWWWWWWWWKWWKWWWK....",
        [13] = "....KWWWWKKWWWWWWWWWWKKWWWWK....",
    });

    // Held by the scruff: head up high, body and legs dangle, tail droops, wide surprised eyes.
    public static readonly string[] Held =
    [
        "................................", // 0
        "........K..............K........", // 1
        ".......KOK............KDK.......", // 2
        "......KOPOK..........KDPDK......", // 3
        ".....KOOPOOK........KDDPDDK.....", // 4
        "....KOOOOOOOKKKKKKKKDDDDDDDK....", // 5
        "....KOOOOOOOOOWWWWWWWDDDDDDK....", // 6
        "....KOOOOOOOOWWWWWWWWWWDDDDK....", // 7
        "....KoooooooWWWWWWWWWWWWWDDK....", // 8
        "....KoooKKKWWWWWWWWWWKKKWDDK....", // 9  wide eyes 3x3 with highlight
        "....KWWWKWKWWWWWWWWWWKWKWWWK....", // 10
        "....KWWWKKKWWWWWWWWWWKKKWWWK....", // 11
        "....KWWPPWWWWWWWWWWWWWWPPWWK....", // 12 blush
        "....KWWPPWWWWWWKKWWWWWWPPWWK....", // 13 small round mouth
        ".....KWWWWWWWWWKKWWWWWWWWWK.....", // 14
        "......KCCCCCCCCCCCCCCCCCCK......", // 15
        "......KKKKKKKKKKKKKKKKKKKK......", // 16 chin
        "..........KCCCCCCCCCCK..........", // 17 stretched torso
        "..........KWWWWWWWWWWK..........", // 18
        "..........KDDDWWWWWWWK..........", // 19
        "..........KDDDDWWWWWWKKKK.......", // 20 tail root
        "..........KDDDWWWWWWWKWWK.......", // 21
        "..........KWWWWWWWWWWKWWK.......", // 22
        "..........KWWWWWWWWWWKWWK.......", // 23
        "..........KWWKKKKKKWWKWWK.......", // 24 hips
        "..........KWWK....KWWKWWK.......", // 25 legs dangle
        "..........KWWK....KWWKWWK.......", // 26
        "..........KWWK....KWWKWWK.......", // 27
        "..........KWWK....KWWKOOK.......", // 28 tail tip
        "..........KWWK....KWWKOOK.......", // 29
        "..........KWWK....KWWKooK.......", // 30
        "..........KKKK....KKKKKKK.......", // 31 feet on the ground line
    ];

    // ---- walk cycle (original, derived only from the calico above) ------

    public static string[] SetCells(string[] src, int row, int col, string cells)
    {
        var r = (string[])src.Clone();
        r[row] = r[row].Substring(0, col) + cells + r[row].Substring(col + cells.Length);
        return r;
    }

    // Lifts the whole sprite 1 logical row (2 canvas px): feet leave the ground line.
    public static string[] Lift(string[] src) => [.. src.Skip(1), "................................"];

    public static string[] PawA(string[] f) => SetCells(SetCells(f, 30, 7, "...."), 29, 7, "..KC");
    public static string[] PawB(string[] f) => SetCells(SetCells(f, 30, 20, "..."), 29, 21, "CC.");
    public static string[] TailUp(string[] f) => Replace(f, new() { [20] = Idle1[20], [21] = Idle1[21], [22] = Idle1[22] });

    // 6-frame waddle: touch-down frames (0,2,4) keep the ground line, lifted frames (1,3,5) do not.
    public static readonly string[][] WalkRows =
    [
        PawA(Idle0),
        Lift(TailUp(PawA(Idle0))),
        PawB(Idle0),
        Lift(TailUp(PawB(Idle0))),
        TailUp(PawA(Idle0)),
        Lift(PawB(Idle0)),
    ];
    public static readonly bool[] WalkTouches = [true, false, true, false, true, false];
    public const int MaxStripWidth = 2048, MaxFrames = 32, MaxBytes = 1048576;

    public static char[,] EncodeStrip(IReadOnlyList<char[,]> frames)
    {
        var h = frames[0].GetLength(0); var w = frames[0].GetLength(1);
        var g = new char[h, w * frames.Count];
        for (var i = 0; i < frames.Count; i++)
        {
            if (frames[i].GetLength(0) != h || frames[i].GetLength(1) != w) throw new Exception("strip frames differ in size");
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++) g[y, i * w + x] = frames[i][y, x];
        }
        return g;
    }

    public static char[,] Flip(char[,] g)
    {
        var h = g.GetLength(0); var w = g.GetLength(1);
        var r = new char[h, w];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) r[y, w - 1 - x] = g[y, x];
        return r;
    }
    // ---- tray faces: hand-authored 1:1 at each size ----------------------

    public static readonly string[] Face32 =
    [
        "................................", "................................", "................................",
        "................................", "................................", "................................",
        "................................", "................................",
        "........K..............K........",
        ".......KOK............KDK.......",
        "......KOPOK..........KDPDK......",
        ".....KOOPOOK........KDDPDDK.....",
        "....KOOOOOOOKKKKKKKKDDDDDDDK....",
        "....KOOOOOOOOOWWWWWWWDDDDDDK....",
        "....KOOOOOOOOWWWWWWWWWWDDDDK....",
        "....KoooooooWWWWWWWWWWWWWDDK....",
        "....KoooWKKWWWWWWWWWWKKWWDDK....",
        "....KWWWWKKWWWWWWWWWWKKWWWWK....",
        "....KWWWWKKWWWWWWWWWWKKWWWWK....",
        "....KWWPPWWWWWWWWWWWWWWPPWWK....",
        "....KWWPPWWWWWKWWKWWWWWPPWWK....",
        ".....KWWWWWWWWWKKWWWWWWWWWK.....",
        "......KCCCCCCCCCCCCCCCCCCK......",
        "......KKKKKKKKKKKKKKKKKKKK......",
        "................................", "................................", "................................",
        "................................", "................................", "................................",
        "................................", "................................",
    ];

    public static readonly string[] Face24 =
    [
        "........................", "........................", "........................",
        "........................", "........................",
        "...K................K...",
        "..KOK..............KDK..",
        ".KOPOK............KDPDK.",
        ".KOOOOKKKKKKKKKKKKDDDDK.",
        ".KOOOOOOOWWWWWWWWDDDDDK.",
        ".KOOOOOWWWWWWWWWWWWDDDK.",
        ".KoooKKWWWWWWWWWWKKWWWK.",
        ".KWWWKKWWWWWWWWWWKKWWWK.",
        ".KWWWKKWWWWWWWWWWKKWWWK.",
        ".KWPPWWWWWWWWWWWWWWPPWK.",
        ".KWWWWWWWWKWWKWWWWWWWWK.",
        ".KWWWWWWWWWKKWWWWWWWWWK.",
        "..KCCCCCCCCCCCCCCCCCCK..",
        "..KKKKKKKKKKKKKKKKKKKK..",
        "........................", "........................", "........................",
        "........................", "........................",
    ];

    public static readonly string[] Face16 =
    [
        "................", "................", "................",
        "..K..........K..",
        ".KOK........KDK.",
        ".KOOKKKKKKKKDDK.",
        ".KOOOOWWWWDDDDK.",
        ".KOOKWWWWWWKDDK.",
        ".KWWKWWWWWWKWWK.",
        ".KPPWWWKKWWWPPK.",
        "..KCCCCCCCCCCK..",
        "..KKKKKKKKKKKK..",
        "................", "................", "................", "................",
    ];

    // Drops 2 blank top rows and repeats the plain forehead row (row 9) twice, so the head is rounder (taller)
    // while every row from the eyes down keeps its index and the feet stay on row 31.
    public static string[] TallerHead(string[] raw)
    {
        var l = raw.Skip(2).ToList();
        l.Insert(8, raw[9]); l.Insert(8, raw[9]);
        return l.ToArray();
    }

    public static string[] Replace(string[] src, Dictionary<int, string> rows)
    {
        var r = (string[])src.Clone();
        foreach (var (i, s) in rows) r[i] = s;
        return r;
    }

    public static char[,] ToGrid(string name, string[] rows, int size, int scale)
    {
        if (rows.Length != size) throw new Exception($"{name}: {rows.Length} rows, expected {size}");
        var g = new char[size * scale, size * scale];
        for (var y = 0; y < size; y++)
        {
            if (rows[y].Length != size) throw new Exception($"{name}: row {y} has {rows[y].Length} cols, expected {size}: {rows[y]}");
            for (var x = 0; x < size; x++)
            {
                var c = rows[y][x];
                if (c != '.' && !Palette.ContainsKey(c)) throw new Exception($"{name}: row {y} col {x}: unknown '{c}'");
                for (var dy = 0; dy < scale; dy++)
                    for (var dx = 0; dx < scale; dx++)
                        g[y * scale + dy, x * scale + dx] = c;
            }
        }
        return g;
    }
    public static byte[] EncodePng(char[,] g, int _)
    {
        var h = g.GetLength(0); var w = g.GetLength(1);
        var info = new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bmp = new SKBitmap(info);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var c = g[y, x];
                bmp.SetPixel(x, y, c == '.' ? SKColors.Transparent : new SKColor(Palette[c]));
            }
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
    public static byte[] BuildIco(List<(int size, byte[] png)> entries)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)entries.Count);
        var offset = 6 + 16 * entries.Count;
        foreach (var (size, png) in entries)
        {
            w.Write((byte)size); w.Write((byte)size); w.Write((byte)0); w.Write((byte)0);
            w.Write((ushort)1); w.Write((ushort)32);
            w.Write((uint)png.Length); w.Write((uint)offset);
            offset += png.Length;
        }
        foreach (var (_, png) in entries) w.Write(png);
        w.Flush();
        return ms.ToArray();
    }
}
