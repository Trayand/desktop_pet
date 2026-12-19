// Butter-yellow duck (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union, binary
// alpha, palette chars). Side view facing RIGHT (facesLeft = false). A plump round body with an upturned tail, hardly
// any neck, a big round head with a curly tuft, a big dark eye, a flat rounded orange bill and short webbed feet.
// Same 32 strip names, fps and loop flags as the v3 cat; species substitutes: a rolling waddle with a swinging tail
// (walk), a quack with a tail wag (idle_happy, idle_excited), dabbling head-down and tail-up in a puddle (idle_a) and
// for its food (eat), sleeping with the bill tucked into its back (sleep_a) or sunk into its chest (sleep_b), wings out
// when jumping and thrown, a front view (turn) and flapping up the wall with the feet paddling (climb).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum DkEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }
internal enum DkBrow { None, Angry, Sad }

public static class DuckArt
{
    public const string PackDir = "assets/builtin-pack-duck";
    public const string DisplayName = "Duck";

    /// <summary>The 32 strips, in the cat's order, then fly and glide.</summary>
    public static IReadOnlyList<string> Names => PetPack.WingedStripNames;

    private static V P(double x, double y) => new(x, y);

    /// <summary>Screen direction: 0 = right, positive turns clockwise on screen (down), -90 = up.</summary>
    private static V Dir(double deg) => P(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));

    private static V Turn(V v, double deg)
    {
        double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
        return P(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    private static Mask Union(params Mask[] ms)
    {
        var all = new Mask();
        foreach (var m in ms)
            for (var y = 0; y < Mask.N; y++) for (var x = 0; x < Mask.N; x++) all.M[y, x] |= m.M[y, x];
        return all;
    }

    /// <summary>Paints over the art: dark outline against empty space, <paramref name="inner"/> where it lies over the body.</summary>
    private static void Over(Canvas c, Mask m, char inner, Func<double, double, char> fill)
    {
        const int n = Mask.N;
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                if (m.M[y, x]) continue;
                if ((x > 0 && m.M[y, x - 1]) || (x < n - 1 && m.M[y, x + 1]) || (y > 0 && m.M[y - 1, x]) || (y < n - 1 && m.M[y + 1, x]))
                    c.P[y, x] = c.P[y, x] is '.' or 'K' ? 'K' : inner;
            }
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
                if (m.M[y, x]) c.P[y, x] = fill(x + 0.5, y + 0.5);
    }

    // ---- parts ---------------------------------------------------------------

    private sealed record Face(DkEyes Eyes = DkEyes.Open, double Open = 0, DkBrow Brow = DkBrow.None, bool Blush = true);

    /// <summary>A wing: folded on the side (Lift raises the tip), or spread from the shoulder at Angle.</summary>
    private sealed record Wing(bool Spread = false, double Angle = -120, double Lift = 0);

    private static readonly Wing Folded = new();

    private static Wing Out(double angle) => new(true, angle);

    private sealed record D
    {
        public double Dx, Dy, Tilt, TailUp, Wag, Puff, Low;
        public V Head = P(40.5, 33);               // head centre before Dx/Dy
        public double BillDeg = 2;
        public Face Face = new();
        public Wing Near = Folded, Far = Folded;
        public double NX = 34, FX = 26.5, NL, FL, NDeg, FDeg;
        public V? NA, FA;                          // absolute ankles (air, held, climb)
        public bool Sit, Tuck, HeadOver;
    }

    private const double HeadRx = 8.4, HeadRy = 7.8;
    private static readonly V Pivot = P(28, 50);
    private static readonly V Shoulder = P(29.5, 45);

    private static Mask Leg(V hip, V ankle, double deg)
    {
        var m = new Mask().Capsule(hip, ankle, 1.4, 1.2);
        V R(double x, double y) => ankle + Turn(P(x, y), deg);
        m.Triangle(R(-1.4, 2.0), R(5.8, 2.0), R(0.2, -0.8));
        m.Capsule(R(-0.6, 1.2), R(5.0, 1.4), 0.8, 0.8);
        return m;
    }

    private static Mask SpreadWing(V sh, double deg)
    {
        var d = Dir(deg);
        V n1 = P(-d.Y, d.X), n2 = P(d.Y, -d.X);
        var tr = -n1.X + n1.Y >= -n2.X + n2.Y ? n1 : n2; // the trailing edge faces back / down
        var tip = sh + d * 15;
        var m = new Mask().Capsule(sh, tip, 3.6, 1.6);
        for (var k = 0; k < 3; k++) // three round feather tips
        {
            var a = sh + d * (3 + k * 3.6);
            m.Capsule(a, a + tr * (5.2 - k * 0.5) + d * (1.5 + k), 2.4, 1.6);
        }
        return m;
    }

    // ---- the standing rig ----------------------------------------------------

    private static Canvas Stand(D g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var low = g.Low + (g.Sit ? 4.5 : 0);
        V T(V p) => Pivot + Turn(p + P(0, low) - Pivot, -g.Tilt) + P(g.Dx, g.Dy);

        if (g.Far.Spread) c.Paint(SpreadWing(T(Shoulder + P(1, -3)), g.Far.Angle), (_, _) => 'y');
        if (!g.Sit)
        {
            var fa = g.FA ?? P(g.FX + g.Dx, 59.9 + g.Dy - g.FL);
            c.Paint(Leg(T(P(26, 54)), fa, g.FDeg), (_, _) => 'n');
            var na = g.NA ?? P(g.NX + g.Dx, 59.9 + g.Dy - g.NL);
            c.Paint(Leg(T(P(31, 54.5)), na, g.NDeg), (_, _) => 'N');
        }

        // body: a round egg with a perky tail
        var tail = new Mask().Capsule(T(P(19, 48)), T(P(11.5 + g.Wag, 41 - g.TailUp)), 6, 1.2);
        var body = new Mask().Ellipse(T(P(27.5, 49.5)), 13.5 + g.Puff, 9.6 + g.Puff).Ellipse(T(P(33, 48)), 9.5 + g.Puff, 9.5 + g.Puff);
        var head = g.Head + P(g.Dx, g.Dy);
        var mH = new Mask().Ellipse(head, HeadRx, HeadRy);
        var neck = new Mask().Capsule(T(P(34, 45)), head, 6.4, 5.6);
        var all = Union(tail, body, neck, mH);
        var bellyAt = T(P(31, 57));
        c.Paint(all, (x, y) => !mH.M[(int)y, (int)x] && In(x, y, bellyAt, 11, 4.2) ? 'G' : 'Y');

        if (g.Near.Spread) Over(c, SpreadWing(T(Shoulder), g.Near.Angle), 'g', (_, _) => 'G');
        else
        {
            var lift = g.Near.Lift;
            var w = new Mask().Capsule(T(P(31, 48 - lift)), T(P(23, 49.5 - lift * 1.6)), 5.0, 3.8)
                .Capsule(T(P(23, 49.5 - lift * 1.6)), T(P(16, 46 - g.TailUp * 0.4 - lift * 2.6)), 3.6, 0.8);
            var tipX = T(P(22, 50)).X;
            Over(c, w, 'g', (x, y) => x < tipX && ((int)(x + y) % 4) == 0 ? 'g' : 'G');
        }

        // the head over the body (preening, tucked), then the bill and face
        if (g.HeadOver) Over(c, mH, 'g', (_, _) => 'Y');
        if (!g.Tuck) Tuft(c, head);
        Bill(c, head, g.BillDeg, g.Face.Open, g.Tuck);
        if (!g.Tuck) Features(c, head, g.BillDeg, g.Face);
        else
        {
            // the bill buried in the back feathers: only its root shows
            Over(c, new Mask().Capsule(head + P(-6, 2.5), head + P(-10, 4.5), 2.3, 1.6), 'K', (_, _) => 'N');
            c.Stamp((int)Math.Round(head.X - 4), (int)Math.Round(head.Y - 2), "K..K", ".KK.");
        }
        after?.Invoke(c);
    });

    private static void Tuft(Canvas c, V head) =>
        c.Stamp((int)Math.Round(head.X) - 3, (int)Math.Round(head.Y - HeadRy) - 3, ".KK..", "KYYK.", "KYKYK", ".YY..");

    private static void Bill(Canvas c, V head, double deg, double open, bool tucked)
    {
        if (tucked) return;
        var bd = Dir(deg);
        var s = bd.X >= -0.1 ? 1 : -1;
        var bb = head + bd * 6.2 + P(0, 2.4);
        var tipU = bb + Dir(deg - open * 18 - 3 * s) * 6.2;
        var lb = bb + Turn(P(0, 1.8), deg);
        var tipL = lb + Dir(deg + open * 34 * s) * 4.6;
        if (open > 0.15) Over(c, new Mask().Triangle(bb, tipU, tipL), 'K', (_, _) => 'p');
        Over(c, new Mask().Capsule(lb - bd * 1.2, tipL, 1.5, 1.2), 'K', (_, _) => 'n');
        Over(c, new Mask().Capsule(bb - bd * 1.4, tipU, 2.5, 1.9), 'K', (_, _) => 'N');
        var nos = bb + bd * 2.6 + P(0, -0.8);
        c.Ink((int)Math.Floor(nos.X), (int)Math.Floor(nos.Y), 'n');
    }

    private static void Features(Canvas c, V head, double billDeg, Face f)
    {
        var s = Math.Cos(billDeg * Math.PI / 180) >= -0.1 ? 1 : -1;
        int ex = (int)Math.Round(head.X + 1.0 * s), ey = (int)Math.Round(head.Y - 2.8);
        void St(int x, int y, params string[] rows)
        {
            if (s < 0) rows = rows.Select(r => new string(r.Reverse().ToArray())).ToArray();
            var w = rows.Max(r => r.Length);
            c.Stamp(s > 0 ? x : 2 * ex + 1 - x - w, y, rows);
        }
        switch (f.Eyes)
        {
            case DkEyes.Open: St(ex - 1, ey - 1, ".KK.", "KKWK", "KKKK", "KKKK", ".KK."); break;
            case DkEyes.Wide: St(ex - 1, ey - 2, ".KK.", "KWWK", "KWKK", "KKKK", "KKKK", ".KK."); break;
            case DkEyes.Half: St(ex - 1, ey + 1, "KKKK", "KKWK", ".KK."); break;
            case DkEyes.Angry: St(ex - 1, ey, "KK..", "KKKK", "KKWK", ".KK."); break;
            case DkEyes.Closed: St(ex - 1, ey + 1, "K..K", ".KK."); break;
            case DkEyes.Happy: St(ex - 1, ey, ".KK.", "K..K"); break;
            case DkEyes.Squeeze: St(ex - 1, ey - 1, "KK..", "..KK", "KK.."); break;
        }
        if (f.Brow == DkBrow.Angry) St(ex - 2, ey - 3, "K...", ".KK.");
        if (f.Brow == DkBrow.Sad) St(ex - 2, ey - 3, "..KK", "KK..");
        if (f.Blush) St(ex - 4, ey + 4, "PP");
    }

    // ---- other views -----------------------------------------------------------

    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
        {
            var a = P(32 + sx * 5.5, 58.6);
            var leg = new Mask().Capsule(P(32 + sx * 5, 54), a, 1.4, 1.2).Triangle(a + P(-3.6, 3.2), a + P(3.6, 3.2), a + P(0, -1))
                .Capsule(a + P(-3, 2.5), a + P(3, 2.5), 0.8, 0.8);
            c.Paint(leg, (_, _) => 'N');
        }
        var body = new Mask().Ellipse(P(32, 49), 13.5, 9.8);
        var head = new Mask().Ellipse(P(32 + look, 34), 10, 9);
        c.Paint(Union(body, head), (x, y) => body.M[(int)y, (int)x] && In(x, y, P(32, 57), 8, 4) ? 'G' : 'Y');
        foreach (var sx in new[] { -1, 1 }) Over(c, new Mask().Ellipse(P(32 + sx * 10.5, 50), 3.2, 6.4), 'g', (_, _) => 'G');
        var bx = 32 + look;
        Tuft(c, P(bx + 1, 34 - 1.2));
        Over(c, new Mask().Ellipse(P(bx, 38.6), 5.4, 3.0), 'K', (_, y) => y > 39.6 ? 'n' : 'N');
        c.Set(bx - 1, 37, 'n'); c.Set(bx + 1, 37, 'n');
        foreach (var ex in new[] { bx - 7, bx + 3 }) c.Stamp(ex, 30, ".KK.", "KWWK", "KKKK", "KKWK", ".KK.");
        c.Stamp(bx - 9, 37, "PP"); c.Stamp(bx + 7, 37, "PP");
    });

    // ---- props ---------------------------------------------------------------

    private static void Puddle(Canvas c, int ripple)
    {
        Over(c, new Mask().Ellipse(P(49, 60.6), 12.5, 2.4), 'K', (_, _) => 'S');
        c.Stamp(40 + ripple, 60, "sss");
        c.Stamp(54 - ripple, 61, "sss");
    }

    private static void Peas(Canvas c, params int[] at)
    {
        foreach (var x in at) c.Stamp(x - 1, 59, ".KK.", "KCGK", "KGgK", ".KK.");
    }

    private static void Drops(Canvas c, int i) { c.Stamp(58, 50 - i, "s", "S"); c.Stamp(39, 53 + i, "s"); }

    // ---- strips --------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new D
            {
                Puff = i % 4 is 1 or 2 ? 0.4 : 0, Wag = i == 2 ? 1.2 : i == 3 ? -0.6 : 0,
                Head = P(40.5, 33 + (i is 3 or 4 ? 0.7 : 0)),
                Face = new Face(i == 6 ? DkEyes.Closed : i is 5 or 7 ? DkEyes.Half : DkEyes.Open),
            });
    }

    /// <summary>The waddle: the body rolls onto the stepping foot and bobs, the tail swings from side to side.</summary>
    private static IEnumerable<Canvas> Walk(double half, double lift, Func<int, Face> face, double rock = 7, double fwd = 0, double lean = 0,
        bool flap = false)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var n = Step(p, 33, 0, half, lift); var f = Step(p - 0.5, 27, 0, half, lift);
            var bob = Math.Abs(Sin(p));
            yield return Stand(new D
            {
                Face = face(i), Tilt = rock * Sin(p) - lean, Dy = -bob * 1.2, Wag = Sin(p) * 2, TailUp = bob * 1.5,
                Head = P(40.5 + fwd + Sin(2 * p) * 0.8, 33 + bob * 0.8 + fwd * 0.5),
                NX = n.X, NL = -n.Y, FX = f.X, FL = -f.Y, NDeg = n.Y < 0 ? 20 : 0, FDeg = f.Y < 0 ? 20 : 0,
                Near = flap ? Out(i % 2 == 0 ? -150 : -175) : Folded, Far = flap ? Out(i % 2 == 0 ? -110 : -135) : Folded,
            });
        }
    }

    private static D Quack(double open, DkEyes eyes = DkEyes.Happy) => new()
    {
        Head = P(41.5, 32), BillDeg = -16, Face = new Face(eyes, open),
    };

    /// <summary>In flight: the neck forward, the feet tucked back under the tail.</summary>
    private static Canvas Aloft(double dy, double near, double far) => Stand(new D
    {
        Dy = dy, Tilt = 3, Near = Out(near), Far = Out(far), Head = P(43, 35), TailUp = 1,
        NA = P(22, 56.5 + dy), FA = P(19, 55 + dy), NDeg = 160, FDeg = 160,
    });

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // quack and wag
                for (var i = 0; i < 6; i++)
                    yield return Stand(Quack(i is 1 or 2 or 4 ? 1 : 0.1, i is 1 or 4 ? DkEyes.Happy : DkEyes.Open) with
                    {
                        Wag = i % 2 == 0 ? 3 : -1.5, TailUp = 4 + (i % 2) * 1.5, Dy = i is 2 or 4 ? -1 : 0,
                    });
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new D
                    {
                        Head = P(40.5, 39 + (i is 1 or 2 ? 1 : 0)), BillDeg = 30, TailUp = -4, HeadOver = true,
                        Face = new Face(i == 3 ? DkEyes.Closed : DkEyes.Half, 0, DkBrow.Sad, false),
                    });
                break;
            case "sleepy":
            {
                (double Y, DkEyes E)[] nod = [(34, DkEyes.Half), (36, DkEyes.Half), (39, DkEyes.Closed), (36, DkEyes.Half)];
                foreach (var (y, eyes) in nod)
                    yield return Stand(new D { Head = P(40.5, y), BillDeg = 2 + (y - 34) * 4, Puff = 0.6, HeadOver = y > 37, Face = new Face(eyes) });
                break;
            }
            case "excited": // flapping hops with quacks
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(Quack(up ? 1 : 0.5, up ? DkEyes.Wide : DkEyes.Happy) with
                    {
                        Dy = up ? -3 : 0, Near = Out(up ? -140 : 175), Far = Out(up ? -100 : -130), TailUp = up ? 4 : 1,
                        Wag = up ? 2 : -1,
                    });
                }
                break;
            case "grumpy":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new D
                    {
                        Head = P(i == 2 ? 45 : 44, 38), BillDeg = 8, Tilt = -7, Puff = 0.8, HeadOver = true, TailUp = 3,
                        Near = new Wing(Lift: i % 2 == 0 ? 1.8 : 1),
                        Face = new Face(DkEyes.Angry, i is 1 or 2 ? 0.8 : 0.3, DkBrow.Angry, false),
                    });
                break;
            case "scared":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new D
                    {
                        Head = P(36 + (i % 2), 33), BillDeg = 8, Tilt = 7, Dx = i % 2 * 0.8, TailUp = -3,
                        Near = new Wing(Lift: 1.2), Face = new Face(DkEyes.Wide, 0.4, DkBrow.Sad, false),
                    });
                break;
            case "curious":
                yield return Stand(new D { Head = P(42, 30) });
                yield return Stand(new D { Head = P(44, 29), BillDeg = 14, Face = new Face(DkEyes.Wide) });
                yield return Stand(new D { Head = P(44, 31), BillDeg = 24, Face = new Face(DkEyes.Wide, 0.3) });
                yield return Stand(new D { Head = P(41, 30), BillDeg = -8 });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new D
                    {
                        Sit = true, Head = P(40.5, 42 + (i is 1 or 2 ? 0.8 : 0)), BillDeg = 28, HeadOver = true, TailUp = -3,
                        Face = new Face(i == 3 ? DkEyes.Closed : DkEyes.Half, 0, DkBrow.Sad, false),
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    private static Canvas Air(double dy, Wing near, Wing far, Face face, double tuck, double bill = 0) => Stand(new D
    {
        Dy = dy, Near = near, Far = far, Face = face, Head = P(41, 33), BillDeg = bill, TailUp = 3,
        NA = P(31 - tuck * 2, 59 + dy - tuck * 3), FA = P(25 - tuck * 2, 58.5 + dy - tuck * 3), NDeg = 25 + tuck * 25, FDeg = 25 + tuck * 25,
    });

    private static IEnumerable<Canvas> Thrown()
    {
        var f = new Face(DkEyes.Wide, 1, DkBrow.None, false);
        yield return Air(-8, Out(170), Out(-80), f, -0.4, -18);
        yield return Air(-7, Out(-155), Out(-105), f with { Eyes = DkEyes.Squeeze }, -0.6, -12);
        yield return Air(-8, Out(150), Out(-60), f, -0.4, -18);
        yield return Air(-7, Out(-135), Out(-95), f with { Eyes = DkEyes.Squeeze, Open = 0.6 }, -0.6, -8);
    }

    private static Canvas Hold(double sway, Face face, Wing near, Wing far, double kick = 0) => Stand(new D
    {
        Tilt = 38 + sway * 4, Dx = 1 + sway, Dy = -6, Head = P(38.5 + sway, 29), BillDeg = 6, Face = face, Near = near, Far = far,
        NA = P(36 + sway + kick * 2, 56 - kick), FA = P(29 + sway - kick * 2, 57 + kick), NDeg = 50 - kick * 14, FDeg = 50 + kick * 14,
        TailUp = -1,
    });

    private static Canvas Climbing(double p)
    {
        var s = Sin(p);
        var up = s > 0;
        return Stand(new D
        {
            Tilt = 62, Dx = 12, Dy = -5 - Math.Abs(s), Head = P(39, 25 + s * 0.6), BillDeg = -45,
            Near = Out(up ? -170 : 160), Far = Out(up ? -135 : -110),
            NA = P(56.6, 45 + s * 3.5), FA = P(55.6, 53 - s * 3.5), NDeg = -90, FDeg = -90,
        });
    }

    /// <summary>Head down, tail up: the dabble.</summary>
    private static D Dabble(double wag, bool deep) => new()
    {
        Tilt = deep ? -20 : -15, Dx = -3, Head = P(deep ? 45 : 44, deep ? 50 : 46), BillDeg = deep ? 46 : 36, HeadOver = true,
        TailUp = 2, Wag = wag, Face = new Face(DkEyes.Closed),
    };

    private static IEnumerable<Canvas> Eat()
    {
        yield return Stand(new D { Head = P(41, 33), BillDeg = 22, Face = new Face(DkEyes.Wide) }, after: c => Peas(c, 49, 54, 59));
        yield return Stand(Dabble(2, true), after: c => Peas(c, 54, 59));
        yield return Stand(new D { BillDeg = -10, Face = new Face(DkEyes.Happy, 0.5) }, after: c => Peas(c, 54, 59));
        yield return Stand(Dabble(-1.5, true), after: c => Peas(c, 59));
        yield return Stand(new D { BillDeg = -10, Face = new Face(DkEyes.Happy, 0.5) }, after: c => Peas(c, 59));
        yield return Stand(new D { Face = new Face(DkEyes.Happy), Wag = 1.5 });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(4, 3, _ => new Face()),
        "walk_a" => Walk(4, 3, i => new Face(i is 2 or 5 ? DkEyes.Happy : DkEyes.Open), fwd: 1.5),
        "run_a" => Walk(5.5, 4, i => new Face(DkEyes.Wide, i % 3 == 0 ? 0.8 : 0.3, DkBrow.Angry), rock: 4, fwd: 3, lean: 6, flap: true),
        "held" => Enumerable.Range(0, 4).Select(i => Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 },
            new Face(i == 3 ? DkEyes.Half : DkEyes.Wide, i is 0 or 2 ? 0.4 : 0, DkBrow.Sad, false),
            new Wing(Lift: 0.6), Folded, i % 2 == 0 ? 0.6 : -0.6)),
        "idle_a" => // dabbling in a little puddle
        [
            Stand(new D { BillDeg = 24, Face = new Face(DkEyes.Happy) }, after: c => Puddle(c, 0)),
            Stand(Dabble(2.5, true), after: c => { Puddle(c, 2); Drops(c, 0); }),
            Stand(Dabble(-2, true), after: c => { Puddle(c, 4); Drops(c, 2); }),
            Stand(new D { BillDeg = -12, Face = new Face(DkEyes.Happy, 0.6) }, after: c => Puddle(c, 1)),
        ],
        "fly" => [Aloft(-6, -118, -82), Aloft(-7, -168, -130), Aloft(-9, 140, 120), Aloft(-7, -168, -130)],
        "glide" => [Aloft(-7, -142, -108), Aloft(-7, -150, -116)],
        "jump_a" =>
        [
            Air(-5, Out(-125), Out(-95), new Face(DkEyes.Wide, 0.6), 0.6, -10),
            Air(-9, Out(-150), Out(-110), new Face(DkEyes.Happy, 1), 1, -14),
            Air(-8, Out(-170), Out(-130), new Face(), 0.8),
            Air(-4, Out(165), Out(-150), new Face(DkEyes.Wide), 0.2, 10),
        ],
        "jump_ant" => [Stand(new D { Low = 1.5, Head = P(41, 34.5), Near = new Wing(Lift: 0.6) }),
            Stand(new D { Low = 2.8, Head = P(41.5, 37), Tilt = -5, Near = new Wing(Lift: 1.6), Face = new Face(DkEyes.Wide) })],
        "land" => [Stand(new D { Low = 2.5, Head = P(41, 37), Puff = 0.8, Near = new Wing(Lift: 1), Face = new Face(DkEyes.Closed) }),
            Stand(new D { Low = 0.8, Head = P(40.5, 34) })],
        "land_hard" =>
        [
            Stand(new D { Sit = true, Low = 1, Head = P(45, 46), BillDeg = 18, HeadOver = true, Near = Out(-175), Far = Out(-40),
                Face = new Face(DkEyes.Squeeze, 0.5, DkBrow.None, false) }),
            Stand(new D { Sit = true, Head = P(42, 40), BillDeg = 16, Near = new Wing(Lift: 1.5), Face = new Face(DkEyes.Squeeze, 0, DkBrow.Sad, false) }),
            Stand(new D { Low = 1, Head = P(40.5, 34), Face = new Face(DkEyes.Half) }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(new D
        {
            Sit = true, Head = P(40.5, 36 + (i is 2 or 3 ? 0.7 : 0)), Puff = i is 2 or 3 ? 0.5 : 0,
            Face = new Face(i == 4 ? DkEyes.Closed : DkEyes.Open),
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => i is 0 or 5 // preening its back
            ? Stand(new D { Sit = true, Head = P(40.5, 36), Face = new Face(i == 0 ? DkEyes.Open : DkEyes.Happy) })
            : Stand(new D
            {
                Sit = true, HeadOver = true, Head = P(i % 2 == 0 ? 32 : 30.5, 40 + (i % 2)), BillDeg = i % 2 == 0 ? 150 : 162,
                Near = new Wing(Lift: i % 2 == 0 ? 0.6 : 1.4), Face = new Face(DkEyes.Closed),
            })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Stand(new D // bill tucked into its back
        {
            Sit = true, Tuck = true, HeadOver = true, Head = P(32, 42 - (i is 2 or 3 or 4 ? 0.7 : 0)), BillDeg = 170,
            Puff = i is 2 or 3 or 4 ? 0.6 : 0,
        }, after: c => Zzz(c, 48, 33, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(new D // head sunk into its chest
        {
            Sit = true, HeadOver = true, Head = P(39, 43 - (i is 2 or 3 or 4 ? 0.7 : 0)), BillDeg = 20, Puff = i is 2 or 3 or 4 ? 0.6 : 0,
            Face = new Face(DkEyes.Closed),
        }, after: c => Zzz(c, 51, 32, i / 5.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Hold(i % 2 == 0 ? -1 : 1,
            new Face(i % 2 == 0 ? DkEyes.Squeeze : DkEyes.Wide, 1, DkBrow.Angry, false), Out(i % 2 == 0 ? -160 : 165), Out(i % 2 == 0 ? -95 : -60),
            i % 2 == 0 ? 1 : -1)),
        "fidget_look" =>
        [
            Stand(new D()), Stand(new D { Head = P(42, 31), BillDeg = -4 }),
            Stand(new D { Head = P(43, 30), BillDeg = -10, Face = new Face(DkEyes.Wide) }),
            Stand(new D { Head = P(37, 31), BillDeg = 6 }),
            Stand(new D { Head = P(42, 32), Face = new Face(DkEyes.Wide) }), Stand(new D { Face = new Face(DkEyes.Happy) }),
        ],
        "fidget_yawn" =>
        [
            Stand(new D { Face = new Face(DkEyes.Half) }),
            Stand(new D { Head = P(40, 32), BillDeg = -12, Face = new Face(DkEyes.Closed, 0.4) }),
            Stand(new D { Head = P(39.5, 31), BillDeg = -26, Puff = 0.6, Face = new Face(DkEyes.Squeeze, 1) }),
            Stand(new D { Head = P(39.5, 30.5), BillDeg = -30, Puff = 0.9, Near = new Wing(Lift: 1), Face = new Face(DkEyes.Squeeze, 1) }),
            Stand(new D { Head = P(40, 33), Face = new Face(DkEyes.Closed) }),
            Stand(new D { Face = new Face(DkEyes.Half) }),
        ],
        "fidget_stretch" => // wings out, then a tail wag
        [
            Stand(new D { Near = new Wing(Lift: 1.2), Face = new Face(DkEyes.Half) }),
            Stand(new D { Near = Out(-155), Far = Out(-115), Face = new Face(DkEyes.Closed) }),
            Stand(new D { Head = P(41, 31), Near = Out(-135), Far = Out(-95), Tilt = 4, Face = new Face(DkEyes.Squeeze, 0.8) }),
            Stand(new D { Head = P(41, 31), Near = Out(-130), Far = Out(-90), Tilt = 4, Face = new Face(DkEyes.Squeeze, 0.4) }),
            Stand(new D { TailUp = 4, Wag = 3, Face = new Face(DkEyes.Happy) }),
            Stand(new D { TailUp = 4, Wag = -1.5, Face = new Face(DkEyes.Happy) }),
        ],
        "grabbed" => [Hold(0, new Face(DkEyes.Wide, 1, DkBrow.None, false), Out(-150), Out(-95), 1),
            Hold(0.5, new Face(DkEyes.Wide, 0.3, DkBrow.Sad, false), new Wing(Lift: 1.5), Folded, -1)],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Hold(s, new Face(i == 3 ? DkEyes.Closed : DkEyes.Half, 0, DkBrow.Sad, false),
            Folded, Folded, s * 0.4)),
        "thrown" => Thrown(),
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown duck animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the quack with the tail wag.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor, PetPack.FlightStrips);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants(), PetPack.FlightStrips);
}
