// Snake (own art, code-drawn): no legs, so it does not use the CritterArt rig. A green body with a pale belly and darker
// saddles, a big friendly head held up on an S-shaped neck, and a pink forked tongue. It slithers (waves travel down its
// body), sits and sleeps coiled, hangs like a rope when held and winds up walls. Faces RIGHT. The head is the front-most
// thing in the upper half of the art and keeps one height through idle, walk and run (the cursor prank holds the cursor at
// its snout); the tongue stays in during the strips the prank uses (idle and its moods, walk, run, jump).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Snake
{
    private static V P(double x, double y) => new(x, y);

    /// <summary>One pose on the ground: the head's place, the wave along the body and the face.</summary>
    private sealed record Pose
    {
        public V Head = new(45, 36);
        public double Wave = 3.5, Phase, Tail;
        public CrEyes Eyes = CrEyes.Open;
        public bool Mouth, Tongue;
    }

    // ---- drawing ----------------------------------------------------------------

    /// <summary>A smooth line through the control points (Catmull-Rom).</summary>
    private static List<V> Spline(params V[] p)
    {
        var r = new List<V>();
        for (var i = 0; i + 1 < p.Length; i++)
        {
            V a = p[Math.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Math.Min(p.Length - 1, i + 2)];
            for (var k = 0; k < 8; k++)
            {
                var t = k / 8.0;
                r.Add((b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * (t * t) + (b * 3 - a - c * 3 + d) * (t * t * t)) * 0.5);
            }
        }
        r.Add(p[^1]);
        return r;
    }

    /// <summary>A length of body: thickness runs from r0 to r1; pale underneath, a dark saddle every few pixels.</summary>
    private static void Body(Canvas c, IReadOnlyList<V> line, double r0, double r1)
    {
        var m = new Mask().Path(line, r0, r1);
        var along = new double[line.Count];
        for (var i = 1; i < line.Count; i++)
        {
            var d = line[i] - line[i - 1];
            along[i] = along[i - 1] + Math.Sqrt(d.X * d.X + d.Y * d.Y);
        }
        Critter.PaintShape(c, m, 'K', (x, y) =>
        {
            var best = 0;
            var bd = double.MaxValue;
            for (var i = 0; i < line.Count; i++)
            {
                var d = (line[i].X - x) * (line[i].X - x) + (line[i].Y - y) * (line[i].Y - y);
                if (d < bd) { bd = d; best = i; }
            }
            var r = r0 + (r1 - r0) * best / (line.Count - 1);
            if (y - line[best].Y > r * 0.35) return 'Y';
            return along[best] % 9 < 3.2 && y < line[best].Y ? 'v' : 'V';
        });
    }

    private static void Head(Canvas c, V h, CrEyes e, bool mouth, bool tongue)
    {
        if (tongue)
        {
            var from = h + P(10.5, 3.5);
            c.Paint(new Mask().Capsule(from, from + P(3.5, 0.5), 0.6, 0.6).Capsule(from + P(3.5, 0.5), from + P(5, -1.5), 0.6, 0.5)
                .Capsule(from + P(3.5, 0.5), from + P(5, 2.5), 0.6, 0.5), (_, _) => 'R');
        }
        var skull = new Mask().Ellipse(h, 9.5, 8.2).Capsule(h + P(3, 1.5), h + P(8, 2.2), 6, 4.6);
        Critter.PaintShape(c, skull, 'K', (x, y) => In(x, y, h + P(5, 6.5), 9, 3.4) ? 'Y' : 'V');
        int ex = (int)Math.Round(h.X + 2), ey = (int)Math.Round(h.Y - 2);
        switch (e)
        {
            case CrEyes.Open: c.Stamp(ex - 2, ey - 3, ".KKK.", "KWWKK", "KWKKK", "KKKKK", ".KKK."); break;
            case CrEyes.Wide: c.Stamp(ex - 3, ey - 4, ".KKKK.", "KWWWKK", "KWWKKK", "KWKKKK", "KKKKKK", ".KKKK."); break;
            case CrEyes.Half: c.Stamp(ex - 2, ey - 1, "KKKKK", "KWKKK", ".KKK."); break;
            case CrEyes.Angry: c.Stamp(ex - 2, ey - 2, "K....", ".KKKK", ".KWKK", "..KK."); break;
            case CrEyes.Closed: c.Stamp(ex - 2, ey, "K...K", ".KKK."); break;
            case CrEyes.Happy: c.Stamp(ex - 2, ey - 1, ".KKK.", "K...K"); break;
            case CrEyes.Squeeze: c.Stamp(ex - 1, ey - 2, "KK..", "..KK", "KK.."); break;
        }
        c.Ink((int)h.X + 11, (int)h.Y, 'K'); // nostril
        int mx = (int)Math.Round(h.X + 2), my = (int)Math.Round(h.Y + 4);
        if (mouth) c.Stamp(mx + 1, my - 1, "KKKKKKKK", ".KpppppK", "..KKKKK.");
        else c.Stamp(mx, my - 1, "K.........", ".KK.....KK", "...KKKKK..");
        c.Ink(ex - 4, ey + 4, 'P'); c.Ink(ex - 3, ey + 4, 'P'); c.Ink(ex - 2, ey + 4, 'P');
    }

    /// <summary>Tail on the ground, then the neck rising in an S to the head.</summary>
    private static Canvas Slither(Pose g, Action<Canvas>? after = null) => Draw(c =>
    {
        var ground = 57.0;
        double Y(double x, double k) => ground - g.Wave * k * (0.5 + 0.5 * Math.Sin(x / 3.6 - g.Phase * 2 * Math.PI));
        var line = new List<V>();
        for (var x = 7.0; x <= 34; x += 1.5) line.Add(P(x, Y(x, Math.Min(1, (36 - x) / 10)) - (x < 14 ? g.Tail * (14 - x) / 7 : 0)));
        var h = g.Head;
        var neck = Spline(line[^1], P(41, ground), P(44.5, ground - 5), P(40, (ground + h.Y) / 2 + 2), h + P(-3, 5), h);
        line.AddRange(neck.Skip(1));
        Body(c, line, 1.4, 5.2);
        Head(c, h, g.Eyes, g.Mouth, g.Tongue);
        after?.Invoke(c);
    });

    /// <summary>Coiled up: two loops of body with the tail tip out, the head resting on top or lifted on a short neck.</summary>
    private static Canvas Coil(V head, CrEyes e, double puff, bool tongue = false, Action<Canvas>? after = null) => Draw(c =>
    {
        Body(c, Spline(P(6, 57.5), P(12, 55), P(22, 57), P(38, 57), P(47, 55), P(44, 51), P(30, 50.5)), 1.4, 5 + puff);
        Body(c, Spline(P(41, 51), P(28, 52.5), P(18, 50), P(20, 46), P(32, 45), P(40, 47)), 5 + puff, 4.8 + puff);
        Body(c, Spline(P(38, 48), P(29, 45), P(31, (45 + head.Y) / 2 + 1), head + P(-4, 3), head), 4.8 + puff, 4.8);
        Head(c, head, e, false, tongue);
        c.Settle(3); // the coil rests on the same ground row as the slither
        after?.Invoke(c);
    });

    /// <summary>Held by the neck: the head up, the body hanging and swinging.</summary>
    private static Canvas Hang(double sway, CrEyes e, bool mouth, double wiggle = 0) => Draw(c =>
    {
        var h = P(38 + sway, 17);
        var line = Spline(P(30 + sway * 7 - wiggle * 4, 57), P(36 + sway * 5 + wiggle * 5, 50), P(27 + sway * 3 - wiggle * 6, 40),
            P(36 + sway * 2 + wiggle * 4, 31), h + P(-4, 5), h);
        Body(c, line, 1.4, 5.2);
        Head(c, h, e, mouth, false);
    });

    /// <summary>In the air: a loose wave with the head leading.</summary>
    private static Canvas Fly(double lift, double phase, double headY, CrEyes e, bool mouth) => Draw(c =>
    {
        var line = new List<V>();
        for (var x = 8.0; x <= 40; x += 1.5) line.Add(P(x, 52 - lift + 4 * Math.Sin(x / 5.0 - phase * 2 * Math.PI)));
        var h = P(46, headY);
        line.AddRange(Spline(line[^1], h + P(-6, 5), h).Skip(1));
        Body(c, line, 1.4, 5.2);
        Head(c, h, e, mouth, false);
    });

    /// <summary>Up the right-hand wall: the body winds against it, head at the top looking up and out.</summary>
    private static Canvas Climb(double p) => Draw(c =>
    {
        var line = new List<V>();
        for (var y = 58.0; y >= 24; y -= 1.5) line.Add(P(52.5 + 4 * Math.Sin(y / 5.5 + p * 2 * Math.PI), y));
        var h = P(48, 14);
        line.AddRange(Spline(line[^1], P(53, 21), h).Skip(1));
        Body(c, line, 1.4, 5);
        Head(c, h, CrEyes.Open, false, false);
    });

    /// <summary>Front view: a coil with the head facing the viewer.</summary>
    private static Canvas Front(int look) => Draw(c =>
    {
        Body(c, Spline(P(55, 52), P(48, 57), P(32, 57.5), P(17, 55), P(19, 50), P(32, 49)), 1.4, 5.2);
        Body(c, Spline(P(20, 51), P(33, 53), P(45, 50), P(40, 45), P(30, 43), P(32 + look, 34)), 5.2, 5);
        var h = P(32 + look, 30);
        Critter.PaintShape(c, new Mask().Ellipse(h, 11.5, 9), 'K', (x, y) => In(x, y, h + P(0, 7), 8, 4) ? 'Y' : 'V');
        foreach (var dx in new[] { -7, 3 }) c.Stamp((int)h.X + dx, (int)h.Y - 4, ".KKK.", "KWWKK", "KWKKK", "KKKKK", ".KKK.");
        c.Stamp((int)h.X - 4, (int)h.Y + 3, "K.......K", ".KKKKKKK.");
        c.Stamp((int)h.X - 1, (int)h.Y + 1, "K.K");
        c.Settle(3);
    });

    private static void Egg(Canvas c, double left)
    {
        var at = P(58, 59.5 - 4.5 * left);
        c.Paint(new Mask().Ellipse(at, 1.5 + 2.5 * left, 1.5 + 3.5 * left), (x, y) => x > at.X && y > at.Y ? 'C' : 'W');
    }

    // ---- the strips -------------------------------------------------------------

    private static IEnumerable<Canvas> Gait(double wave, double head, int frames, CrEyes eyes, bool mouth = false) =>
        Enumerable.Range(0, frames).Select(i => Slither(new Pose
        {
            Wave = wave, Phase = i / (double)frames, Eyes = eyes, Mouth = mouth, Head = P(45 + (i is 1 or 2 ? head : 0), 36),
        }));

    private static IEnumerable<Canvas> Emotion(string e) => e switch
    {
        "happy" => Enumerable.Range(0, 6).Select(i => Slither(new Pose
        {
            Eyes = CrEyes.Happy, Mouth = i % 3 != 0, Phase = i / 6.0, Head = P(45, 36 - (i % 2) * 2),
        })),
        "excited" => Enumerable.Range(0, 6).Select(i => Slither(new Pose
        {
            Eyes = i % 2 == 1 ? CrEyes.Happy : CrEyes.Wide, Mouth = i % 2 == 1, Wave = 6, Phase = i / 3.0,
            Head = P(45, i % 2 == 1 ? 30 : 34), Tail = 6,
        })),
        "sad" => Enumerable.Range(0, 4).Select(i => Slither(new Pose
        {
            Head = P(46, 47 + (i is 1 or 2 ? 1 : 0)), Wave = 1, Eyes = i == 3 ? CrEyes.Closed : CrEyes.Half,
        })),
        "sleepy" => new[] { 38, 41, 45, 42 }.Select((y, i) => Coil(P(39, y - 2), i == 2 ? CrEyes.Closed : CrEyes.Half, 0)),
        "grumpy" => Enumerable.Range(0, 4).Select(i => Slither(new Pose
        {
            Head = P(43, 41), Wave = 2, Eyes = CrEyes.Angry, Tail = i % 2 == 0 ? 7 : 1, Mouth = i % 2 == 1,
        })),
        "scared" => Enumerable.Range(0, 4).Select(i => Coil(P(38 + (i % 2 == 0 ? -0.5 : 0.5), 41), CrEyes.Wide, 0)),
        "curious" => new[] { (45, 34), (45, 27), (46, 28), (44, 31) }.Select((h, i) => Slither(new Pose
        {
            Head = P(h.Item1, h.Item2), Eyes = i == 0 ? CrEyes.Open : CrEyes.Wide,
        })),
        "lonely" => Enumerable.Range(0, 4).Select(i => Coil(P(40, 43 + (i is 1 or 2 ? 0.8 : 0)), i == 3 ? CrEyes.Closed : CrEyes.Half, 0)),
        _ => throw new ArgumentException("unknown emotion: " + e),
    };

    private static IEnumerable<Canvas> Eat()
    {
        (double Left, V Head, CrEyes E, bool Mouth)[] k =
        [
            (1, P(42, 40), CrEyes.Wide, false), (0.85, P(45, 49), CrEyes.Happy, true), (0.7, P(44, 46), CrEyes.Happy, false),
            (0.55, P(45, 49), CrEyes.Happy, true), (0.4, P(44, 46), CrEyes.Happy, false), (0.3, P(45, 36), CrEyes.Happy, false),
        ];
        return k.Select((f, i) => Slither(new Pose { Head = f.Head, Eyes = f.E, Mouth = f.Mouth, Tongue = i == 0 }, c => Egg(c, f.Left)));
    }

    private static IEnumerable<Canvas> Build(string name) => name switch
    {
        "idle" => Enumerable.Range(0, 8).Select(i => Slither(new Pose
        {
            Tail = i is 2 or 3 ? 3 : 0, Eyes = i == 3 ? CrEyes.Closed : CrEyes.Open, Head = P(45, i is 5 or 6 ? 36.6 : 36),
        })),
        "walk" => Gait(4.5, 0.8, 6, CrEyes.Open),
        "walk_a" => Gait(4.5, 0.8, 6, CrEyes.Happy),
        "run_a" => Gait(6.5, 1.5, 6, CrEyes.Open, true),
        "idle_a" => // the tail swishes; the tongue stays in here, the cursor prank would grab by its tip
        [
            Slither(new Pose { Tail = 6 }), Slither(new Pose { Tail = 3, Eyes = CrEyes.Happy, Head = P(45, 35) }),
            Slither(new Pose { Tail = 7, Eyes = CrEyes.Happy }), Slither(new Pose { Tail = 2, Eyes = CrEyes.Closed }),
        ],
        "jump_a" =>
        [
            Fly(4, 0, 31, CrEyes.Happy, false), Fly(10, 0.2, 24, CrEyes.Happy, true),
            Fly(9, 0.4, 28, CrEyes.Happy, true), Fly(3, 0.6, 34, CrEyes.Wide, false),
        ],
        "jump_ant" => [Coil(P(39, 38), CrEyes.Open, 0), Coil(P(38, 41), CrEyes.Wide, 0.4)],
        "land" => [Coil(P(40, 43), CrEyes.Closed, 0.8), Slither(new Pose { Head = P(45, 39), Wave = 2 })],
        "land_hard" =>
        [
            Slither(new Pose { Head = P(46, 51), Wave = 0, Eyes = CrEyes.Squeeze, Mouth = true }),
            Slither(new Pose { Head = P(46, 48), Wave = 1, Eyes = CrEyes.Squeeze }),
            Slither(new Pose { Head = P(45, 41), Wave = 2.5, Eyes = CrEyes.Half }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Coil(P(39, i is 2 or 3 ? 32 : 33), i == 3 ? CrEyes.Closed : CrEyes.Open, 0)),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Coil(P(39 + (i is 2 or 3 ? 2 : 0), 33), i is 0 or 5 ? CrEyes.Open : CrEyes.Happy, 0, i is 2 or 4)),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Coil(P(38, 44), CrEyes.Closed, i is 2 or 3 or 4 ? 0.5 : 0, after: c => Zzz(c, 53, 30, i / 6.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Slither(new Pose // stretched out, chin down
        {
            Head = P(46, 51), Wave = i is 2 or 3 or 4 ? 1.6 : 1, Eyes = CrEyes.Closed,
        }, c => { c.Settle(3); Zzz(c, 53, 34, i / 6.0); })),
        "held" => Enumerable.Range(0, 4).Select(i => Hang(i switch { 0 => -0.6, 2 => 0.6, _ => 0 }, i == 3 ? CrEyes.Half : CrEyes.Wide, false)),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Hang(i % 2 == 0 ? -0.8 : 0.8, i % 2 == 0 ? CrEyes.Squeeze : CrEyes.Angry, true, i % 2 == 0 ? 1 : -1)),
        "grabbed" => [Hang(0, CrEyes.Wide, true, 0.8), Hang(0.4, CrEyes.Wide, false, -0.4)],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Hang(s, i == 3 ? CrEyes.Closed : CrEyes.Half, false, s * 0.3)),
        "thrown" =>
        [
            Fly(10, 0, 22, CrEyes.Wide, true), Fly(11, 0.25, 27, CrEyes.Squeeze, true),
            Fly(9, 0.5, 33, CrEyes.Wide, true), Fly(10, 0.75, 27, CrEyes.Squeeze, false),
        ],
        "fidget_look" =>
        [
            Slither(new Pose()), Slither(new Pose { Head = P(42, 36), Eyes = CrEyes.Wide }),
            Slither(new Pose { Head = P(40, 31), Eyes = CrEyes.Wide }), Slither(new Pose { Head = P(45, 31), Tongue = true }),
            Slither(new Pose { Tail = 4 }), Slither(new Pose { Eyes = CrEyes.Happy }),
        ],
        "fidget_yawn" =>
        [
            Slither(new Pose { Eyes = CrEyes.Half }), Slither(new Pose { Head = P(44, 33), Eyes = CrEyes.Closed, Mouth = true }),
            Slither(new Pose { Head = P(43, 30), Eyes = CrEyes.Squeeze, Mouth = true }),
            Slither(new Pose { Head = P(42, 29), Eyes = CrEyes.Squeeze, Mouth = true, Tongue = true }),
            Slither(new Pose { Head = P(44, 34), Eyes = CrEyes.Closed }), Slither(new Pose { Eyes = CrEyes.Half }),
        ],
        "fidget_stretch" =>
        [
            Slither(new Pose { Eyes = CrEyes.Half }), Slither(new Pose { Head = P(46, 30), Wave = 2, Eyes = CrEyes.Closed }),
            Slither(new Pose { Head = P(47, 24), Wave = 1, Eyes = CrEyes.Squeeze, Mouth = true }),
            Slither(new Pose { Head = P(47, 23), Wave = 0.5, Eyes = CrEyes.Squeeze }),
            Slither(new Pose { Head = P(46, 31), Wave = 2.5, Eyes = CrEyes.Happy }), Slither(new Pose { Eyes = CrEyes.Happy }),
        ],
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climb(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown snake animation: " + name, nameof(name)),
    };

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Build(animation).Select(c => c.P).ToList();
}

public static class SnakeArt
{
    public const string PackDir = "assets/builtin-pack-snake";
    public const string DisplayName = "Snake";

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Snake.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
