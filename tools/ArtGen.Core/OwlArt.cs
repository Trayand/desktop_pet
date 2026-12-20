// Little brown owl (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union, binary alpha,
// palette chars). Three-quarter view facing RIGHT (facesLeft = false). A big round head with two ear tufts, a cream
// face disc, big amber eyes, a tiny beak, a speckled cream tummy, dark folded wings and small golden feet.
// Same 32 strip names, fps and loop flags as the v3 cat; species substitutes: a slow blink (idle), turning its head
// right round to look back (idle_a, fidget_look), wing flutters (idle_happy, idle_excited, run_a), nodding off
// (idle_sleepy), dozing puffed up (sleep_a) or with the head tipped over (sleep_b) and tugging at a worm (eat).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum OwEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }

public static class OwlArt
{
    public const string PackDir = "assets/builtin-pack-owl";
    public const string DisplayName = "Owl";

    /// <summary>The 32 strips, in the cat's order, then fly and glide.</summary>
    public static IReadOnlyList<string> Names => PetPack.WingedStripNames;

    private static V P(double x, double y) => new(x, y);

    private static V Unit(V d)
    {
        var l = Math.Sqrt(d.X * d.X + d.Y * d.Y);
        return l < 1e-9 ? P(0, 1) : P(d.X / l, d.Y / l);
    }

    /// <summary>Screen direction: 0 = right, positive turns clockwise on screen (down), -90 = up.</summary>
    private static V Dir(double deg) => P(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));

    /// <summary>Rotates a point about <paramref name="c"/>; positive = clockwise on screen.</summary>
    private static V Rot(V p, V c, double deg)
    {
        double co = Math.Cos(deg * Math.PI / 180), si = Math.Sin(deg * Math.PI / 180);
        var v = p - c;
        return c + P(v.X * co - v.Y * si, v.X * si + v.Y * co);
    }

    /// <summary>Drops single-pixel bumps and fills single-pixel notches so outlines run smooth.</summary>
    private static void Smooth(Mask m)
    {
        const int n = Mask.N;
        for (var pass = 0; pass < 2; pass++)
        {
            var src = (bool[,])m.M.Clone();
            int Count(int x, int y) => (x > 0 && src[y, x - 1] ? 1 : 0) + (x < n - 1 && src[y, x + 1] ? 1 : 0)
                + (y > 0 && src[y - 1, x] ? 1 : 0) + (y < n - 1 && src[y + 1, x] ? 1 : 0);
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var k = Count(x, y);
                    if (src[y, x] && k <= 1) m.M[y, x] = false;
                    else if (!src[y, x] && k >= 3) m.M[y, x] = true;
                }
        }
    }

    /// <summary>Paints a part over the art: dark outline against empty space, a softer <paramref name="inner"/> line over the body.</summary>
    private static void PaintOver(Canvas c, Mask m, char inner, Func<double, double, char> fill)
    {
        var before = (char[,])c.P.Clone();
        c.Paint(m, fill);
        for (var y = 0; y < Mask.N; y++)
            for (var x = 0; x < Mask.N; x++)
                if (!m.M[y, x] && c.P[y, x] == 'K' && before[y, x] is not ('.' or 'K')) c.P[y, x] = inner;
    }

    // ---- the rig -------------------------------------------------------------

    /// <summary>
    /// Body and Head are centres. Turn is where the face looks: 1 ahead (right), 0 at the viewer, -1 back over the tail.
    /// Spread wings (Near/Far not null) use screen directions from the shoulder (180 = straight back, -90 = up).
    /// </summary>
    private sealed record G
    {
        public double Dx, Dy, Tilt, HeadTilt, Puff, Turn = 1, Tuft;
        public V Body = P(30.5, 47), Head = P(32.5, 32.5);
        public OwEyes Eyes = OwEyes.Open;
        public double Open;                  // beak open 0..1
        public bool Blush = true;
        public double? Near, Far;            // spread wing angles; null = folded
        public double WingLen = 14.5, Lift;    // Lift shrugs the folded wing
        public double NX = 34.5, FX = 26.5, NL, FL;
        public V? NA, FA;                    // absolute feet (air, held, climb)
        public double FootDeg;
    }

    /// <summary>How far the face sits from the middle of the head; further when looking back, so the turn reads.</summary>
    private static double FaceShift(double turn) => turn * (turn >= 0 ? 3.2 : 5.6);

    private static Mask Foot(V at, double deg)
    {
        V R(double x, double y) => Rot(at + P(x, y), at, deg);
        var m = new Mask().Capsule(R(0, -3.5), R(0, -0.5), 2.0, 2.0);
        m.Capsule(R(-1.5, 0.4), R(3.2, 0.4), 1.4, 1.4);
        return m;
    }

    private static void PaintFoot(Canvas c, V at, double deg, char col)
    {
        c.Paint(Foot(at, deg), (_, _) => col);
        var t = Rot(at + P(1.2, 1), at, deg);
        c.Ink((int)t.X, (int)t.Y, 'K'); // the split between the toes
    }

    private static void SpreadWing(Canvas c, V sh, double deg, double len, bool far)
    {
        var d = Dir(deg);
        V n1 = P(-d.Y, d.X), n2 = P(d.Y, -d.X);
        var tr = -n1.X + n1.Y >= -n2.X + n2.Y ? n1 : n2; // the trailing edge faces back / down
        var tip = sh + d * len;
        var m = new Mask().Capsule(sh, V.Lerp(sh, tip, 0.55), 3.6, 3.2).Capsule(V.Lerp(sh, tip, 0.55), tip, 3.2, 1.4);
        for (var k = 0; k < 4; k++)
        {
            var t = 0.25 + k * 0.2;
            var a = V.Lerp(sh, tip, t);
            var fd = Unit(tr * (1.1 - t * 0.5) + d * (0.3 + t * 0.7));
            m.Capsule(a, a + fd * (5.6 + t * 1.5), 2.4, 1.6);
        }
        Smooth(m);
        PaintOver(c, m, 'D', (x, y) =>
        {
            var o = (x - sh.X) * tr.X + (y - sh.Y) * tr.Y;
            var along = (x - sh.X) * d.X + (y - sh.Y) * d.Y;
            if (o > 2.2 && ((int)Math.Floor(along / 3.2) & 1) == 0) return far ? 'D' : 'g'; // barred flight feathers
            return far ? 'D' : 'B';
        });
    }

    private static Canvas Stand(G g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var off = P(g.Dx, g.Dy);
        var pv = P(30.5, 52);
        V T(V p) => Rot(p, pv, g.Tilt) + off;
        V body = T(g.Body), head = T(g.Head);

        if (g.Far is { } fd) SpreadWing(c, T(g.Body + P(7, -5)), fd, g.WingLen * 0.92, true);

        PaintFoot(c, g.FA ?? P(g.FX + g.Dx, 59.4 + g.Dy - g.FL), g.FootDeg, 'g');
        PaintFoot(c, g.NA ?? P(g.NX + g.Dx, 59.4 + g.Dy - g.NL), g.FootDeg, 'G');

        // body with a short barred tail
        var mB = new Mask().Ellipse(body, 12.2 + g.Puff, 11.4 + g.Puff * 0.5)
            .Triangle(T(g.Body + P(-9, -1)), T(g.Body + P(-18.5, 9)), T(g.Body + P(-5, 9)));
        Smooth(mB);
        var tummy = new Mask().Ellipse(body + Rot(P(4.2, 1.5), P(0, 0), g.Tilt), 8 + g.Puff * 0.6, 9.4);
        c.Paint(mB, (x, y) => tummy.M[(int)y, (int)x] ? 'C' : 'B');
        foreach (var (sx, sy) in new[] { (2, -2), (7, -1), (4, 3), (9, 4), (1, 6), (6, 7) })
        {
            var s = body + Rot(P(sx, sy), P(0, 0), g.Tilt);
            int x = (int)s.X, y = (int)s.Y;
            foreach (var (ox, oy) in new[] { (0, 0), (1, 1), (2, 0) }) // little chevrons
                if (x + ox is >= 0 and < 64 && y + oy is >= 0 and < 64 && c.P[y + oy, x + ox] == 'C') c.P[y + oy, x + ox] = 'g';
        }

        // folded wing on the side
        if (g.Near is null)
        {
            var w0 = T(g.Body + P(-4.5, -7 - g.Lift));
            var w1 = T(g.Body + P(-7.5, 0.5 - g.Lift * 1.5));
            var w2 = T(g.Body + P(-13.5, 8 - g.Lift * 3.5));
            var wm = new Mask().Capsule(w0, w1, 4.4, 5.6).Capsule(w1, w2, 5.6, 0.8);
            Smooth(wm);
            PaintOver(c, wm, 'D', (x, y) => (int)(y - w1.Y + 20) % 4 == 0 && y > w1.Y - 1 ? 'B' : 'D');
        }

        // the head: round, with two tufts, a cream face disc and big eyes; it can turn right round on the body
        V H(V p) => Rot(head + p, head, g.HeadTilt + g.Tilt * 0.4);
        var mH = new Mask().Ellipse(head, 13, 11.2);
        var droop = g.Tuft;
        mH.Triangle(H(P(-12, -3)), H(P(-11 - droop, -15 + droop * 2.2)), H(P(-4, -9.5)));
        mH.Triangle(H(P(12, -3)), H(P(11 + droop, -15 + droop * 2.2)), H(P(4, -9.5)));
        Smooth(mH);
        var fx = FaceShift(g.Turn);
        var discA = H(P(fx - 4.6, 0.8));
        var discB = H(P(fx + 4.6, 0.8));
        c.Paint(mH, (x, y) =>
        {
            bool Disc(double r) => In(x, y, discA, r, r + 0.4) || In(x, y, discB, r, r + 0.4);
            if (Disc(5.8)) return 'C';
            if (Disc(7.0)) return 'D';
            return 'B';
        });
        // speckles on the forehead
        foreach (var (sx, sy) in new[] { (-3, -9), (0, -8), (3, -9) })
        {
            var s = H(P(sx + fx * 0.5, sy));
            c.Ink((int)s.X, (int)s.Y, 'g');
        }

        Features(c, H, g);

        if (g.Near is { } nd) SpreadWing(c, T(g.Body + P(-8, -3)), nd, g.WingLen, false);
        after?.Invoke(c);
    });

    private static void Eye(Canvas c, int x, int y, OwEyes e, bool left, int look)
    {
        // (x, y) is the top-left of the 7x7 eye box
        switch (e)
        {
            case OwEyes.Open:
                c.Stamp(x, y, "..KKK..", ".KYYYK.", "KYYYYYK", "KYYYYYK", "KYYYYYK", ".KYYYK.", "..KKK..");
                c.Stamp(x + 2 + look, y + 2, "WKK", "KKK", "KKK");
                break;
            case OwEyes.Wide:
                c.Stamp(x, y, "..KKK..", ".KYYYK.", "KYYYYYK", "KYYYYYK", "KYYYYYK", ".KYYYK.", "..KKK..");
                c.Stamp(x + 2 + look, y + 2, "KW", "KK");
                break;
            case OwEyes.Half:
                c.Stamp(x, y + 2, "KKKKKKK", "KKKKKKK", "KYKKKYK", ".KYYYK.", "..KKK..");
                break;
            case OwEyes.Closed:
                c.Stamp(x, y + 3, "K.....K", ".KKKKK.");
                break;
            case OwEyes.Happy:
                c.Stamp(x, y + 2, "..KKK..", ".K...K.", "K.....K");
                break;
            case OwEyes.Angry:
                c.Stamp(x, y + 1, "KK.....", "KYKKK..", "KYYKKKK", "KYKKYYK", ".KYYYK.", "..KKK..");
                if (!left) // mirror, so both lids slant down to the beak
                {
                    for (var j = 1; j < 4; j++)
                    {
                        var row = Enumerable.Range(0, 7).Select(i => c.P[y + j, x + i]).ToArray();
                        for (var i = 0; i < 7; i++) c.Set(x + i, y + j, row[6 - i]);
                    }
                }
                break;
            case OwEyes.Squeeze:
                c.Stamp(x + 1, y + 1, left ? "KK..." : "...KK", left ? "..KK." : ".KK..", left ? "....K" : "K....",
                    left ? "..KK." : ".KK..", left ? "KK..." : "...KK");
                break;
        }
    }

    private static void Features(Canvas c, Func<V, V> h, G g)
    {
        var fx = FaceShift(g.Turn);
        var a = h(P(fx - 4.6, 0.3));
        var b = h(P(fx + 4.6, 0.3));
        var look = (int)Math.Round(g.Turn * 0.6);
        Eye(c, (int)Math.Floor(a.X) - 3, (int)Math.Round(a.Y) - 3, g.Eyes, true, look);
        Eye(c, (int)Math.Floor(b.X) - 3, (int)Math.Round(b.Y) - 3, g.Eyes, false, look);

        var n = h(P(fx + g.Turn * 0.6, 4.5));
        var beak = new Mask().Triangle(n + P(-2.2, -1), n + P(2.2, -1), n + P(g.Turn * 1.2, 3.8));
        c.Paint(beak, (_, _) => 'N');
        if (g.Open > 0.15)
        {
            var low = new Mask().Ellipse(n + P(g.Turn * 0.6, 4.6), 1.8, 0.6 + g.Open);
            c.Paint(low, (_, _) => 'p');
        }
        if (g.Blush && g.Turn >= 0)
        {
            var l = h(P(fx - 8, 5)); var r = h(P(fx + 7.5, 5));
            foreach (var q in new[] { l, r }) { c.Ink((int)q.X, (int)q.Y, 'P'); c.Ink((int)q.X + 1, (int)q.Y, 'P'); }
        }
    }

    // ---- strips --------------------------------------------------------------

    /// <summary>Idle with a slow blink: the lids sink, stay shut a moment and lift again.</summary>
    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new G
            {
                Puff = i is 1 or 2 ? 0.5 : 0,
                Head = P(32.5, 32.5 + (i is 2 or 3 or 6 ? 0.6 : 0)),
                Eyes = i is 4 or 7 ? OwEyes.Half : i is 5 or 6 ? OwEyes.Closed : OwEyes.Open,
            });
    }

    private static IEnumerable<Canvas> Walk(Func<int, OwEyes> eyes, double turnSwing)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var n = Step(p, 34.5, 0, 3.5, 2.5); var f = Step(p - 0.5, 27, 0, 3.5, 2.5);
            var bob = Math.Abs(Sin(p));
            yield return Stand(new G
            {
                Tilt = 5 * Sin(p), Dy = -bob * 1.4, Head = P(32.5 + Sin(2 * p) * 0.6, 32.5 + bob * 0.8), Eyes = eyes(i),
                HeadTilt = turnSwing * Sin(p), Lift = bob * 0.6,
                NX = n.X, NL = -n.Y, FX = f.X, FL = -f.Y,
            });
        }
    }

    /// <summary>A low fluttering scamper: wings beating, feet skimming.</summary>
    private static IEnumerable<Canvas> Flutter()
    {
        (double N, double F)[] beat = [(-120, -65), (-150, -40), (180, -5), (155, 25), (180, -5), (-150, -40)];
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var lift = 3 + Sin(p) * 1.5;
            yield return Stand(new G
            {
                Dy = -lift, Tilt = 8, Near = beat[i].N, Far = beat[i].F, WingLen = 15.5, Head = P(33, 32.5), Eyes = OwEyes.Open,
                NA = P(33 + 3 * Sin(p), 60 - lift), FA = P(26 - 3 * Sin(p), 59 - lift), FootDeg = 15,
            });
        }
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // a pleased flutter with smiling eyes
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(new G
                    {
                        Eyes = OwEyes.Happy, Open = i is 2 or 3 ? 0.6 : 0, HeadTilt = i < 3 ? -8 : 8,
                        Near = up ? -160 : 140, Far = up ? -20 : 30, WingLen = 15, Dy = up ? -1 : 0,
                    });
                }
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Head = P(33.5, 36 + (i is 1 or 2 ? 0.8 : 0)), Tuft = 3, Blush = false,
                        Eyes = i == 3 ? OwEyes.Closed : OwEyes.Half,
                    });
                break;
            case "sleepy":
            {
                (double Y, double Tip, OwEyes E)[] nod = [(33, 0, OwEyes.Half), (34, 5, OwEyes.Half), (36.5, 14, OwEyes.Closed), (33.5, 3, OwEyes.Half)];
                foreach (var (y, tip, eyes) in nod)
                    yield return Stand(new G { Head = P(32.5, y), HeadTilt = tip, Puff = 0.8, Tuft = 1.5, Eyes = eyes });
                break;
            }
            case "excited": // wings right up, hopping
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(new G
                    {
                        Eyes = up ? OwEyes.Wide : OwEyes.Happy, Open = 0.7, Dy = up ? -4 : 0,
                        Near = up ? -135 : 165, Far = up ? -50 : 15,
                    });
                }
                break;
            case "grumpy":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Puff = i is 1 or 2 ? 1.8 : 1.2, Head = P(32.5, 35), Tuft = i is 1 or 2 ? 2.5 : 2, Turn = i == 3 ? 0 : 1,
                        Eyes = OwEyes.Angry, Blush = false, Lift = 1,
                    });
                break;
            case "scared": // stretched tall and thin, tufts up, staring
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Puff = -2, Head = P(32 + (i % 2) * 0.8, 30), Tuft = -0.8, Eyes = OwEyes.Wide, Blush = false, Lift = 2.5,
                        Turn = i < 2 ? 1 : 0.7,
                    });
                break;
            case "curious": // the head tips one way, then the other
                yield return Stand(new G { HeadTilt = 10 });
                yield return Stand(new G { HeadTilt = 24, Eyes = OwEyes.Wide });
                yield return Stand(new G { HeadTilt = -10 });
                yield return Stand(new G { HeadTilt = -22, Eyes = OwEyes.Wide });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Stand(Sitting(P(32, 38 + (i is 1 or 2 ? 0.8 : 0))) with
                    {
                        Tuft = 3, Blush = false, Turn = i < 2 ? 0.4 : 0, Eyes = i == 3 ? OwEyes.Closed : OwEyes.Half,
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    /// <summary>Settled down on its tummy, only the toes showing.</summary>
    private static G Sitting(V head) => new() { Body = P(30.5, 49), Head = head, NA = P(36, 59.4), FA = P(27.5, 59.4) };

    private static G Air(double dy, double near, double far, OwEyes eyes, double open, double tuck, double tilt = 0) => new()
    {
        Dx = 1.5, Dy = dy, Tilt = tilt, Near = near, Far = far, Eyes = eyes, Open = open,
        NA = P(34 - tuck * 2, 60 + dy - tuck * 2.5), FA = P(26 - tuck * 2, 59 + dy - tuck * 2.5), FootDeg = 20 + tuck * 15,
    };

    /// <summary>In flight: level, tipped a little forward, the feet tucked up under the belly.</summary>
    private static G Aloft(double dy, double near, double far, double tilt, double len) => new()
    {
        Dx = 1, Dy = dy, Tilt = tilt, Near = near, Far = far, WingLen = len, Head = P(33.5, 33),
        NA = P(32.5, 57 + dy), FA = P(26, 56 + dy), FootDeg = 40,
    };

    private static G Hold(double sway, OwEyes eyes, double open, double? near, double? far, double kick = 0) => new()
    {
        Tilt = sway * 7, Dy = -6, Dx = sway + 1.5, Near = near, Far = far, Eyes = eyes, Open = open, Blush = false,
        NA = P(35 - sway * 1.5 + kick * 2, 60 - 5 - kick), FA = P(26 - sway * 1.5 - kick * 2, 60 - 5 + kick), FootDeg = 30 + kick * 15,
    };

    private static Canvas Climbing(int i)
    {
        var s = Sin(i / 6.0);
        var up = s > 0;
        return Stand(new G
        {
            Dx = 12, Dy = -2 - Math.Abs(s), Head = P(33, 32.5 + s * 0.6), Near = up ? -135 : 160, Far = up ? -95 : -80, WingLen = 16,
            NA = P(48, 52), FA = P(44, 54), // tucked behind the body; the gripping talons are drawn over it
        }, after: c =>
        {
            // talons gripping the wall to the right, one up, one down
            PaintFoot(c, P(57, 47 + s * 3.5), -80, 'G');
            PaintFoot(c, P(53, 53 - s * 3.5), -80, 'G');
        });
    }

    /// <summary>A pink worm on the ground; <paramref name="len"/> pixels of it are left.</summary>
    private static void Worm(Canvas c, int x, int y, int len)
    {
        for (var i = 0; i < len; i++)
        {
            var wy = y + ((i / 3) % 2 == 0 ? 0 : -1);
            c.Set(x + i, wy - 1, 'K'); c.Set(x + i, wy, 'P'); c.Set(x + i, wy + 1, 'P'); c.Set(x + i, wy + 2, 'K');
        }
        foreach (var ex in new[] { x - 1, x + len }) { c.Set(ex, y, 'K'); c.Set(ex, y + 1, 'K'); }
    }

    private static IEnumerable<Canvas> Eat()
    {
        G peck(OwEyes e) => new() { Dx = -2, Tilt = 12, Head = P(35, 41), HeadTilt = 16, Eyes = e, Open = 0.6, Lift = 2 };
        yield return Stand(new G { Head = P(33, 34), HeadTilt = 12, Eyes = OwEyes.Wide }, after: c => Worm(c, 47, 59, 12));
        yield return Stand(peck(OwEyes.Closed), after: c => Worm(c, 48, 59, 11));
        yield return Stand(new G { Head = P(32.5, 31), HeadTilt = -8, Eyes = OwEyes.Happy, Open = 0.4 }, after: c => Worm(c, 40, 41, 8));
        yield return Stand(peck(OwEyes.Closed), after: c => Worm(c, 50, 59, 6));
        yield return Stand(new G { Head = P(32.5, 31.5), Eyes = OwEyes.Happy, Puff = 1 }, after: c => Worm(c, 40, 41, 4));
        yield return Stand(new G { Head = P(32.5, 32.5), Eyes = OwEyes.Happy, HeadTilt = 6, Puff = 0.6 });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(_ => OwEyes.Open, 0),
        "walk_a" => Walk(i => i is 2 or 3 ? OwEyes.Happy : OwEyes.Open, 8),
        "run_a" => Flutter(),
        "held" => Enumerable.Range(0, 4).Select(i => Stand(Hold(i switch { 0 => -0.8, 2 => 0.8, _ => 0 },
            i == 3 ? OwEyes.Half : OwEyes.Wide, i is 0 or 2 ? 0.5 : 0, null, null))),
        "idle_a" => // the head swivels right round to look behind, and back
        [
            Stand(new G { Turn = 0 }),
            Stand(new G { Turn = -1 }),
            Stand(new G { Turn = -1, Eyes = OwEyes.Half }),
            Stand(new G { Turn = 0 }),
        ],
        "fly" => // wings up, level, down, level; the body lifts on the down stroke
        [
            Stand(Aloft(-5, -112, -68, 6, 16.5)), Stand(Aloft(-6, 182, -2, 6, 16.5)),
            Stand(Aloft(-8, 132, 48, 6, 16)), Stand(Aloft(-6, 182, -2, 6, 16.5)),
        ],
        "glide" => [Stand(Aloft(-6, 186, -6, 9, 17)), Stand(Aloft(-6, 174, -15, 9, 17))],
        "jump_a" =>
        [
            Stand(Air(-5, -130, -55, OwEyes.Wide, 0.4, 0.4)),
            Stand(Air(-9, 180, -5, OwEyes.Happy, 0.6, 1, 6)),
            Stand(Air(-8, 150, 30, OwEyes.Open, 0, 0.8, 8)),
            Stand(Air(-4, -145, -40, OwEyes.Wide, 0, 0.2)),
        ],
        "jump_ant" =>
        [
            Stand(new G { Body = P(30.5, 48), Head = P(32.5, 35), Lift = 1 }),
            Stand(new G { Body = P(30.5, 49), Head = P(32.5, 37.5), Puff = 0.8, Lift = 2.5, Eyes = OwEyes.Wide }),
        ],
        "land" =>
        [
            Stand(new G { Body = P(30.5, 49), Head = P(32.5, 37.5), Puff = 1.5, Near = 170, Far = 10, Eyes = OwEyes.Closed }),
            Stand(new G { Body = P(30.5, 47.5), Head = P(32.5, 34) }),
        ],
        "land_hard" =>
        [
            Stand(new G { Body = P(30.5, 49), Head = P(33, 40), HeadTilt = 15, Puff = 2, Near = 175, Far = 5, WingLen = 16,
                Eyes = OwEyes.Squeeze, Open = 0.7, Blush = false, Tuft = 3 }),
            Stand(new G { Body = P(30.5, 49), Head = P(32.5, 37), HeadTilt = -12, Puff = 1, Eyes = OwEyes.Squeeze, Blush = false, Tuft = 2 }),
            Stand(new G { Body = P(30.5, 47.5), Head = P(32.5, 34), Eyes = OwEyes.Half }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(Sitting(P(32.5, 34.5 + (i is 2 or 3 ? 0.7 : 0))) with
        {
            Puff = i is 2 or 3 ? 0.8 : 0.3, Eyes = i == 4 ? OwEyes.Half : OwEyes.Open,
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Stand(Sitting(P(32.5, 34.5)) with // a slow look around
        {
            Turn = i switch { 1 => 0, 2 or 3 => -1, 4 => 0, _ => 1 }, Eyes = i == 3 ? OwEyes.Closed : OwEyes.Open,
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Stand(Sitting(P(32.5, 36.5)) with // puffed up into a ball
        {
            Puff = i is 2 or 3 or 4 ? 2 : 1, Tuft = 2, Turn = 0.5, Eyes = OwEyes.Closed,
        }, after: c => Zzz(c, 52, 24, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(Sitting(P(33.5, 37)) with // head tipped over on its shoulder
        {
            Puff = i is 2 or 3 or 4 ? 1.6 : 0.8, Tuft = 3, HeadTilt = 20, Turn = 0.6, Eyes = OwEyes.Closed,
        }, after: c => Zzz(c, 52, 24, i / 5.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Stand(Hold(i % 2 == 0 ? -1.3 : 1.3, i % 2 == 0 ? OwEyes.Squeeze : OwEyes.Angry, 1,
            i % 2 == 0 ? -150 : 155, i % 2 == 0 ? 20 : -50, i % 2 == 0 ? 1.3 : -1.3))),
        "fidget_look" =>
        [
            Stand(new G()), Stand(new G { Turn = 0 }),
            Stand(new G { Turn = -1, Eyes = OwEyes.Wide }),
            Stand(new G { Turn = -1, HeadTilt = -12 }),
            Stand(new G { Turn = 0, Eyes = OwEyes.Half }), Stand(new G()),
        ],
        "fidget_yawn" =>
        [
            Stand(new G { Eyes = OwEyes.Half }),
            Stand(new G { Eyes = OwEyes.Closed, Open = 0.4 }),
            Stand(new G { Head = P(32.5, 31.5), HeadTilt = -8, Eyes = OwEyes.Squeeze, Open = 1.4, Puff = 0.8 }),
            Stand(new G { Head = P(32.5, 31), HeadTilt = -10, Eyes = OwEyes.Squeeze, Open = 1.6, Puff = 1.2, Lift = 1.5 }),
            Stand(new G { Eyes = OwEyes.Closed, Puff = 0.5 }),
            Stand(new G { Eyes = OwEyes.Half }),
        ],
        "fidget_stretch" =>
        [
            Stand(new G { Lift = 1.5, Eyes = OwEyes.Half }),
            Stand(new G { Near = 160, Far = 20, Dx = 1, Eyes = OwEyes.Closed }),
            Stand(new G { Near = -165, Far = -20, WingLen = 16, Dx = 1, Eyes = OwEyes.Squeeze, Open = 0.6 }),
            Stand(new G { Near = -140, Far = -40, WingLen = 16, Dx = 1, Eyes = OwEyes.Squeeze }),
            Stand(new G { Lift = 2, Puff = 1.2, Eyes = OwEyes.Happy }),
            Stand(new G { Eyes = OwEyes.Happy }),
        ],
        "grabbed" =>
        [
            Stand(Hold(0, OwEyes.Wide, 1, -140, -35, 1)),
            Stand(Hold(0.6, OwEyes.Wide, 0.3, null, null, -1)),
        ],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Stand(Hold(s, i == 3 ? OwEyes.Closed : OwEyes.Half, 0, null, null))),
        "thrown" =>
        [
            Stand(Air(-8, -155, -25, OwEyes.Wide, 1, -0.3, -12)),
            Stand(Air(-7, 160, 20, OwEyes.Squeeze, 1, -0.5, -5)),
            Stand(Air(-8, -125, -55, OwEyes.Wide, 1, -0.3, 8)),
            Stand(Air(-7, 180, 0, OwEyes.Squeeze, 0.6, -0.5, 0)),
        ],
        "turn" => [Stand(new G { Turn = 0, Body = P(32, 47), Head = P(32, 32.5) }), Stand(new G { Turn = 0.5, Body = P(31.5, 47), Head = P(32.5, 32.5) })],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(Climbing),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown owl animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; idle_a is the head turn, idle_happy the wing flutter.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor, PetPack.FlightStrips);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants(), PetPack.FlightStrips);
}
