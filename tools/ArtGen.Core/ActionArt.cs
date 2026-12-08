// Procedural action, grab, throw and landing strips (09-09, D-00a). Pure deterministic transforms over the existing
// 32x32 logical grids (Idle0, Idle1, Blink, Held, WalkRows) with GridArt helpers plus a few local ones (Squash,
// HCompress, scaled quarter-turn rotation, leg rewriting). No external image, no Random, no clock.
// Margin rule: logical cols 0-3 and 28-31 stay empty in every frame (the head and tail already touch cols 4 and 27).
namespace ArtGen.Core;

public static class ActionArt
{
    /// <summary>All strip names this class produces (idle, walk and held come from the existing GridArt code).</summary>
    public static readonly IReadOnlyList<string> Names =
    [
        "jump_ant", "land", "land_hard", "turn", "dangling", "grabbed", "struggle_a", "thrown", "run_a", "run_b",
        "jump_a", "jump_b", "sit_a", "sit_b", "sleep_a", "sleep_b", "walk_a", "idle_a",
        "fidget_look", "fidget_yawn", "fidget_stretch",
    ];

    public static IReadOnlyList<string[]> Frames(string animation) => animation switch
    {
        "jump_ant" => JumpAnt(),
        "land" => Land(),
        "land_hard" => LandHard(),
        "turn" => Turn(),
        "dangling" => Dangling(),
        "grabbed" => Grabbed(),
        "struggle_a" => Struggle(),
        "thrown" => Thrown(),
        "run_a" => RunA(),
        "run_b" => RunB(),
        "jump_a" => JumpA(),
        "jump_b" => JumpB(),
        "sit_a" => SitA(),
        "sit_b" => SitB(),
        "sleep_a" => SleepA(),
        "sleep_b" => SleepB(),
        "walk_a" => WalkA(),
        "idle_a" => IdleA(),
        "fidget_look" => FidgetLook(),
        "fidget_yawn" => FidgetYawn(),
        "fidget_stretch" => FidgetStretch(),
        _ => throw new ArgumentException("unknown action animation: " + animation, nameof(animation)),
    };

    private static string[] I0 => GridArt.Idle0;
    private static string[] I1 => GridArt.Idle1;
    private static string[] Bl => GridArt.Blink;

    // ---- local transforms ---------------------------------------------------

    /// <summary>Removes n torso rows (rows 27 downwards to 23) and adds n blank rows on top: the sprite gets shorter, feet stay on row 31.</summary>
    internal static string[] Squash(string[] f, int n)
    {
        var l = f.ToList();
        for (var k = 0; k < n; k++) l.RemoveAt(27 - k);
        for (var k = 0; k < n; k++) l.Insert(0, EmotionArt.Blank);
        return [.. l];
    }

    /// <summary>Horizontal squeeze to w columns, centred (outline cells win): the mid-flip look of a turn.</summary>
    internal static string[] HCompress(string[] f, int w)
    {
        var off = (32 - w) / 2;
        var res = new string[32];
        for (var y = 0; y < 32; y++)
        {
            var row = new char[32];
            Array.Fill(row, '.');
            for (var o = 0; o < w; o++)
            {
                var s = o * 32 / w;
                var e = Math.Max(s + 1, (o + 1) * 32 / w);
                row[off + o] = Pick(f[y], s, e);
            }
            res[y] = new string(row);
        }
        return res;
    }

    private static char Pick(string row, int s, int e)
    {
        var first = '.';
        for (var x = s; x < e && x < row.Length; x++)
        {
            if (row[x] == 'K') return 'K';
            if (first == '.') first = row[x];
        }
        return first;
    }

    /// <summary>Scales a 32x32 grid to 21x21 (2/3, outline cells win) and rotates it by quarter turns clockwise.</summary>
    internal static char[][] ScaledRotated(string[] f, int quarterTurns)
    {
        const int n = 21;
        var small = new char[n][];
        for (var y = 0; y < n; y++)
        {
            small[y] = new char[n];
            for (var x = 0; x < n; x++)
            {
                var ys = y * 3 / 2; var ye = Math.Min(32, Math.Max(ys + 1, ((y + 1) * 3 + 1) / 2));
                var xs = x * 3 / 2; var xe = Math.Min(32, Math.Max(xs + 1, ((x + 1) * 3 + 1) / 2));
                var c = '.';
                for (var yy = ys; yy < ye && c != 'K'; yy++)
                    for (var xx = xs; xx < xe; xx++)
                    {
                        var p = f[yy][xx];
                        if (p == 'K') { c = 'K'; break; }
                        if (c == '.') c = p;
                    }
                small[y][x] = c;
            }
        }
        for (var t = 0; t < (quarterTurns & 3); t++)
        {
            var r = new char[n][];
            for (var y = 0; y < n; y++) r[y] = new char[n];
            for (var y = 0; y < n; y++) for (var x = 0; x < n; x++) r[x][n - 1 - y] = small[y][x];
            small = r;
        }
        return small;
    }

    private static string[] Place(char[][] sprite, int ox, int oy)
    {
        var rows = new char[32][];
        for (var y = 0; y < 32; y++) { rows[y] = new char[32]; Array.Fill(rows[y], '.'); }
        for (var y = 0; y < sprite.Length; y++)
            for (var x = 0; x < sprite[y].Length; x++)
                if (sprite[y][x] != '.') rows[oy + y][ox + x] = sprite[y][x];
        return rows.Select(r => new string(r)).ToArray();
    }

    /// <summary>
    /// Rewrites the Held leg rows 25-31: legs at cols 10 and 18 (4 wide), tail at col 21. dx sways both legs (full at rows 29-31,
    /// half at rows 27-28, none at rows 25-26); endL/endR are the foot rows (31 = Held's own legs). HeldLegs(Held, 0, 31, 31) == Held.
    /// </summary>
    public static string[] HeldLegs(string[] f, int dx, int endL, int endR)
    {
        var r = (string[])f.Clone();
        for (var y = 25; y <= 31; y++)
        {
            var row = new char[32];
            Array.Fill(row, '.');
            Draw(row, 21, y == 31 ? "KKKK" : y <= 27 ? "KWWK" : y <= 29 ? "KOOK" : "KooK");
            var d = y <= 26 ? 0 : y <= 28 ? dx / 2 : dx;
            if (y <= endL) Draw(row, 10 + d, y == endL ? "KKKK" : "KWWK");
            if (y <= endR) Draw(row, 18 + d, y == endR ? "KKKK" : "KWWK");
            r[y] = new string(row);
        }
        return r;
    }

    private static void Draw(char[] row, int x, string seg) { for (var k = 0; k < seg.Length; k++) row[x + k] = seg[k]; }

    // Held eye rows are 9-11 (left cols 8-10, right cols 21-23), mouth rows 13-14 over cols 14-17.
    private static string[] HeldEyes(string[] f, string[] l, string[] r)
    {
        var g = f;
        for (var k = 0; k < 3; k++) { g = GridArt.SetCells(g, 9 + k, 8, l[k]); g = GridArt.SetCells(g, 9 + k, 21, r[k]); }
        return g;
    }

    private static string[] HeldMouth(string[] f, string r13, string r14) =>
        GridArt.SetCells(GridArt.SetCells(f, 13, 14, r13), 14, 14, r14);

    private static string[] Z(string[] f, int row, int col)
    {
        var g = GridArt.SetCells(f, row, col, "KKK");
        g = GridArt.SetCells(g, row + 1, col + 1, "K");
        return GridArt.SetCells(g, row + 2, col, "KKK");
    }

    private static readonly string[] SqueezeL = ["WKWW", "WWKW", "WKWW"]; // ">" cols 8-11
    private static readonly string[] SqueezeR = ["WWKW", "WKWW", "WWKW"]; // "<" cols 20-23
    private static readonly string[] LookLeft = ["KKWW", "KKWW", "KKWW"];
    private static readonly string[] LookRight = ["WWKK", "WWKK", "WWKK"];

    // ---- walk, run, jump, landing, turn ------------------------------------

    // Walk variant: paw order swapped against GridArt.WalkRows (touch frames 0,2,4 on the ground line, 1,3,5 lifted).
    private static string[][] WalkA() =>
    [
        GridArt.PawB(I0),
        GridArt.Lift(GridArt.TailUp(GridArt.PawB(I0))),
        GridArt.PawA(I0),
        GridArt.Lift(GridArt.TailUp(GridArt.PawA(I0))),
        GridArt.TailUp(GridArt.PawB(I0)),
        GridArt.Lift(GridArt.PawA(I0)),
    ];

    private static string[][] Gait(string[] b, int phase)
    {
        var a = GridArt.PawA(b); var c = GridArt.PawB(b);
        string[][] seq = [a, GridArt.Lift(GridArt.TailUp(a)), c, GridArt.Lift(GridArt.TailUp(c)), GridArt.TailUp(a), GridArt.Lift(c)];
        return [.. Enumerable.Range(0, 6).Select(i => seq[(i + phase) % 6])];
    }

    // Run A: ears laid back, open mouth. Run B: ears back, slit eyes, tail raised, gait phase shifted by 2 frames.
    private static string[][] RunA() => Gait(EmotionArt.Mouth(EmotionArt.FlatEars(I0), "WKKKKW", "WKWWKW"), 0);

    private static string[][] RunB() =>
        Gait(EmotionArt.HighTail(EmotionArt.Eyes(EmotionArt.FlatEars(I0), EmotionArt.EyesSquint, EmotionArt.EyesSquint)), 2);

    private static string[] Excited(string[] b) =>
        EmotionArt.HighTail(EmotionArt.Mouth(EmotionArt.Eyes(b, EmotionArt.EyesSparkleA, EmotionArt.EyesSparkleA), "WKKKKW", "WKWWKW"));

    private static string[] Tucked(string[] f) => GridArt.PawB(GridArt.PawA(f));

    // Jump A: crouch, rise, tucked peak, fall with wide eyes.
    private static string[][] JumpA() =>
    [
        Squash(I0, 2),
        GridArt.Lift(I0),
        GridArt.Lift(Tucked(I0)),
        GridArt.Lift(EmotionArt.Eyes(I1, ["KKKW", "KWKW", "KKKW"], ["WKKK", "WKWK", "WKKK"])),
    ];

    // Jump B: the same four beats with the excited face.
    private static string[][] JumpB() =>
    [
        Squash(Excited(I0), 3),
        GridArt.Lift(Excited(I0)),
        GridArt.Lift(Tucked(Excited(I0))),
        Squash(Excited(I1), 1),
    ];

    private static string[][] JumpAnt() =>
    [
        Squash(EmotionArt.HighTail(I0), 1),
        Squash(EmotionArt.Eyes(EmotionArt.HighTail(I0), ["WWWW", "WKKW", "WWWW"], ["WWWW", "WKKW", "WWWW"]), 3),
    ];

    private static string[][] Land() => [Squash(Bl, 3), Squash(I0, 1)];

    private static string[][] LandHard() =>
    [
        Squash(EmotionArt.Eyes(Bl, SqueezeL, SqueezeR), 4),
        Squash(EmotionArt.Eyes(Bl, SqueezeL, SqueezeR), 5),
        Squash(I1, 2),
    ];

    private static string[][] Turn() => [HCompress(I0, 14), HCompress(I0, 24)];

    // ---- grab, dangle, struggle, throw -------------------------------------

    private static readonly string[] Wide = ["KKK", "KKK", "KKK"];

    private static string[][] Grabbed() =>
    [
        GridArt.SetCells(GridArt.SetCells(HeldMouth(HeldEyes(GridArt.Held, Wide, Wide), "KKKK", "KKKK"), 0, 8, "K"), 0, 23, "K"),
        HeldLegs(HeldMouth(HeldEyes(EmotionArt.FlatEars(GridArt.Held), Wide, Wide), "KKKK", "WKKW"), 1, 31, 31),
    ];

    private static string[] Resigned(string[] f) =>
        HeldMouth(HeldEyes(f, ["KKK", "WWW", "WWW"], ["KKK", "WWW", "WWW"]), "WWWW", "KKKK");

    private static string[][] Dangling() =>
    [
        HeldLegs(Resigned(GridArt.Held), -2, 31, 31),
        HeldLegs(Resigned(GridArt.Held), 0, 31, 31),
        HeldLegs(Resigned(GridArt.Held), 1, 31, 31),
    ];

    private static string[][] Struggle()
    {
        var face = HeldMouth(HeldEyes(GridArt.Held, ["KWW", "WKW", "KWW"], ["WWK", "WKW", "WWK"]), "KKKK", "KKKK");
        return
        [
            HeldLegs(face, -1, 31, 28),
            HeldLegs(face, 1, 28, 31),
            HeldLegs(face, -1, 31, 29),
            HeldLegs(face, 1, 29, 31),
        ];
    }

    // Thrown: the held cat at 2/3 size, one quarter turn per frame, on a small arc.
    private static string[][] Thrown() =>
    [
        Place(ScaledRotated(GridArt.Held, 0), 5, 9),
        Place(ScaledRotated(GridArt.Held, 1), 5, 7),
        Place(ScaledRotated(GridArt.Held, 2), 5, 7),
        Place(ScaledRotated(GridArt.Held, 3), 5, 9),
    ];

    // ---- rest: sit, sleep, idle variant, fidgets ----------------------------

    private static string[][] SitA() => [Squash(I0, 1), Squash(I1, 1)];

    private static string[][] SitB() =>
    [
        Squash(EmotionArt.HighTail(I0), 2),
        Squash(EmotionArt.Eyes(I1, ["WWWW", "KKKK", "WKKW"], ["WWWW", "KKKK", "WKKW"]), 2),
    ];

    private static string[][] SleepA()
    {
        var b = EmotionArt.LowTail(Bl);
        return
        [
            Z(Squash(b, 5), 3, 23),
            Z(Squash(b, 4), 2, 23),
            Z(Squash(b, 5), 3, 24),
            Z(Squash(b, 4), 1, 24),
        ];
    }

    private static string[][] SleepB()
    {
        var b = EmotionArt.HighTail(Bl);
        return
        [
            Z(Squash(b, 4), 2, 6),
            Z(Squash(b, 5), 3, 6),
            Z(Squash(b, 5), 3, 7),
            Z(Squash(b, 4), 1, 7),
        ];
    }

    private static string[][] IdleA() =>
    [
        EmotionArt.ShiftEarsRight(I0),
        EmotionArt.HighTail(I1),
        EmotionArt.ShiftEarsRight(EmotionArt.Eyes(I0, ["WWWW", "WKKW", "WKKW"], ["WWWW", "WKKW", "WKKW"])),
        EmotionArt.LowTail(Bl),
    ];

    private static string[][] FidgetLook() =>
    [
        EmotionArt.Eyes(I0, LookLeft, LookLeft),
        EmotionArt.ShiftEarsRight(EmotionArt.Eyes(I1, LookLeft, LookLeft)),
        EmotionArt.Eyes(I0, LookRight, LookRight),
        EmotionArt.ShiftEarsRight(EmotionArt.Eyes(I1, LookRight, LookRight)),
    ];

    private static string[][] FidgetYawn() =>
    [
        EmotionArt.Mouth(Bl, "WWKKWW", "WKWWKW"),
        EmotionArt.Mouth(Bl, "WKKKKW", "WKWWKW"),
        EmotionArt.Mouth(Bl, "KKKKKK", "KWWWWK"),
        EmotionArt.Mouth(Bl, "WKKKKW", "WKWWKW"),
    ];

    private static string[][] FidgetStretch() =>
    [
        EmotionArt.Eyes(I0, ["WWWW", "KKKK", "WKKW"], ["WWWW", "KKKK", "WKKW"]),
        GridArt.Lift(EmotionArt.HighTail(Bl)),
        GridArt.Lift(Tucked(EmotionArt.HighTail(Bl))),
        I1,
    ];
}
