// Little blue-grey penguin (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union, binary
// alpha, palette chars). Three-quarter side view facing RIGHT (facesLeft = false). An egg-shaped body with a slate-blue
// back and hood, a heart-shaped white face, white belly, a stubby coral beak, pink feet, rosy cheeks and a curly tuft.
// Same 32 strip names, fps and loop flags as the v3 cat; species substitutes: a rocking waddle (walk), a belly slide
// (run_a), flipper flaps with a peep (idle_happy, idle_excited), a feather shake (idle_a), sleeping on its feet with the
// head sunk in (sleep_a) or flat on its tummy (sleep_b) and gulping a little fish (eat).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum PgEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }

public static class PenguinArt
{
    public const string PackDir = "assets/builtin-pack-penguin";
    public const string DisplayName = "Penguin";

    /// <summary>The 32 strips, in the cat's order.</summary>
    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

    private static V Unit(V d)
    {
        var l = Math.Sqrt(d.X * d.X + d.Y * d.Y);
        return l < 1e-9 ? P(0, -1) : P(d.X / l, d.Y / l);
    }

    /// <summary>Screen direction: 0 = right, positive turns clockwise on screen (down), -90 = up.</summary>
    private static V Dir(double deg) => P(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));

    /// <summary>Rotates a point about <paramref name="c"/>; positive = clockwise on screen (head tips forward).</summary>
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

    /// <summary>Paints a part over the art: black outline against empty space, a softer <paramref name="inner"/> line over the body.</summary>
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
    /// Lo and Hi are the two ends of the egg-shaped body (bottom and shoulders), Head the head centre. Flipper angles are
    /// screen directions from the shoulder (90 = hanging down, 180 = straight back, 0 = straight forward, -90 = up).
    /// </summary>
    private sealed record G
    {
        public double Dx, Dy, Tilt, Puff;
        public V Lo = P(31, 48.5), Hi = P(32, 39), Head = P(33, 30);
        public PgEyes Eyes = PgEyes.Open;
        public double Open;                   // beak open 0..1
        public double BeakDeg = 8;
        public bool Blush = true;
        public double Near = 107, Far = 70;   // flipper angles
        public double NearLen = 14, FarLen = 13;
        public double NX = 35, FX = 27, NL, FL, NDeg, FDeg; // feet: x, lift, toe angle
        public V? NA, FA;                     // absolute ankles (air, held, climb, slide)
        public V Shoulder = P(-5, 1.5);       // near flipper root, from Hi
    }

    private static Mask Foot(V ankle, double deg)
    {
        V R(double x, double y) => Rot(ankle + P(x, y), ankle, deg);
        return new Mask().Capsule(R(-0.5, -1.5), R(0, 0.3), 1.8, 1.8).Capsule(R(0, 0.3), R(4.6, 0.6), 1.6, 1.3);
    }

    private static Mask Flipper(V shoulder, double deg, double len)
    {
        var d = Dir(deg);
        var mid = shoulder + d * (len * 0.45);
        var m = new Mask().Capsule(shoulder, mid, 2.6, 3.1).Capsule(mid, shoulder + d * len, 3.1, 1.0);
        Smooth(m);
        return m;
    }

    private static Canvas Stand(G g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var off = P(g.Dx, g.Dy);
        var pv = P(31, 55);
        V T(V p) => Rot(p, pv, g.Tilt) + off;
        V lo = T(g.Lo), hi = T(g.Hi), head = T(g.Head);
        var u = Unit(hi - lo);
        var front = P(-u.Y, u.X); // screen-right for an upright bird, down for a sliding one

        var mBody = new Mask().Capsule(lo, hi, 11.4 + g.Puff, 9.4 + g.Puff)
            .Triangle(lo - u * 5 - front * 8, lo - u * 9 - front * 14.5, lo - front * 9); // the stubby tail
        var mHead = new Mask().Ellipse(head, 10.2, 9.6);

        // far side: flipper, then the feet (the body covers their tops)
        c.Paint(Flipper(T(g.Hi + P(4.5, 1)), g.Far + g.Tilt, g.FarLen), (_, _) => 's');
        var fa = g.FA ?? P(g.FX + g.Dx, 59.6 + g.Dy - g.FL);
        c.Paint(Foot(fa, g.FDeg), (_, _) => 'r');
        var na = g.NA ?? P(g.NX + g.Dx, 59.6 + g.Dy - g.NL);
        c.Paint(Foot(na, g.NDeg), (_, _) => 'P');

        var all = new Mask();
        for (var y = 0; y < Mask.N; y++)
            for (var x = 0; x < Mask.N; x++)
                all.M[y, x] = mBody.M[y, x] || mHead.M[y, x];
        Smooth(all);

        var belly = new Mask().Capsule(lo + front * 4.6 - u * 1.0, hi + front * 4.8 - u * 0.5, 8.0 + g.Puff, 6.0 + g.Puff);
        // the heart-shaped face: two white lobes round the eyes and a chin, with a blue peak between them on the brow
        var face = new Mask().Ellipse(head + P(1.0, 0), 4.6, 5.4).Ellipse(head + P(7.0, 0), 4.2, 5.2).Ellipse(head + P(3.6, 3.4), 6.6, 4.8);
        c.Paint(all, (x, y) =>
        {
            var inHead = mHead.M[(int)y, (int)x];
            if (inHead && face.M[(int)y, (int)x]) return 'W';
            if (belly.M[(int)y, (int)x] && !(inHead && y < head.Y + 4)) return 'W';
            return 's';
        });
        // soft shade where the white belly meets the ground side
        for (var y = 1; y < 63; y++)
            for (var x = 1; x < 63; x++)
                if (c.P[y, x] == 'W' && !mHead.M[y, x] && c.P[y + 1, x] == 'K') c.P[y, x] = 'S';

        // a curly tuft on the crown
        var tx = (int)Math.Round(head.X) - 1;
        var ty = (int)Math.Round(head.Y - 9.6);
        c.Stamp(tx - 1, ty - 4, ".KK.", "K..K", "..sK", ".sK.");

        // near flipper over the side of the body, with a light leading edge
        var fm = Flipper(T(g.Hi + g.Shoulder), g.Near + g.Tilt, g.NearLen);
        PaintOver(c, fm, 'D', (_, _) => 's');
        for (var y = 1; y < 63; y++)
            for (var x = 1; x < 63; x++)
                if (fm.M[y, x] && !fm.M[y, x + 1]) c.P[y, x] = 'S';

        Features(c, head, g);
        after?.Invoke(c);
    });

    private static void Eye(Canvas c, int x, int y, PgEyes e, bool near)
    {
        switch (e)
        {
            case PgEyes.Open: c.Stamp(x, y, "KWK", "KKK", "KKK"); c.Stamp(x, y - 1, ".K."); break;
            case PgEyes.Wide: c.Stamp(x - 1, y - 1, ".KK.", "KWWK", "KKWK", "KKKK", ".KK."); break;
            case PgEyes.Half: c.Stamp(x, y + 1, "KKK", "KKK"); break;
            case PgEyes.Closed: c.Stamp(x - 1, y + 1, "K..K", ".KK."); break;
            case PgEyes.Happy: c.Stamp(x - 1, y, ".KK.", "K..K"); break;
            case PgEyes.Angry:
                c.Stamp(x - 1, y - 1, near ? "KK.." : "..KK", near ? "..KK" : "KK..");
                c.Stamp(x, y + 1, "KKK", "KKK");
                break;
            case PgEyes.Squeeze: c.Stamp(x - 1, y - 1, near ? "KK.." : "..KK", near ? "..KK" : "KK..", near ? "KK.." : "..KK"); break;
        }
    }

    private static void Features(Canvas c, V head, G g)
    {
        var ex = (int)Math.Round(head.X);
        var ey = (int)Math.Round(head.Y) - 2;
        Eye(c, ex, ey, g.Eyes, true);
        Eye(c, ex + 7, ey, g.Eyes, false);

        // the stubby coral beak, pointing forward between and below the eyes
        var root = head + P(5.6, 2.8);
        var up = new Mask().Capsule(root, root + Dir(g.BeakDeg - g.Open * 18) * 6.2, 2.1, 0.7);
        if (g.Open > 0.15)
        {
            var low = new Mask().Capsule(root + P(-0.3, 2.2), root + P(-0.3, 2.2) + Dir(g.BeakDeg + g.Open * 32) * 4.4, 1.3, 0.7);
            c.Paint(low, (_, _) => 'r');
        }
        c.Paint(up, (_, y) => y > root.Y + 0.9 && g.Open <= 0.15 ? 'r' : 'R');

        if (g.Blush)
        {
            c.Stamp(ex - 3, ey + 4, "PP", "PP");
            c.Stamp(ex + 11, ey + 4, "P");
        }
    }

    // ---- other views -----------------------------------------------------------

    /// <summary>Front view for the turn strip.</summary>
    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
        {
            var foot = new Mask().Ellipse(P(32 + sx * 6, 59.2), 4.2, 2.3);
            c.Paint(foot, (_, _) => 'P');
        }
        foreach (var sx in new[] { -1, 1 })
            c.Paint(Flipper(P(32 + sx * 9, 40), 90 - sx * 20, 14), (_, _) => 's');
        var all = new Mask().Capsule(P(32, 48.5), P(32, 39), 11.6, 10).Ellipse(P(32 + look * 0.5, 30), 10.4, 9.6);
        Smooth(all);
        var white = new Mask().Ellipse(P(32 + look, 49), 8.4, 10).Ellipse(P(28.4 + look, 30), 4.6, 5.4).Ellipse(P(35.6 + look, 30), 4.6, 5.4)
            .Ellipse(P(32 + look, 33.5), 7, 4.8);
        c.Paint(all, (x, y) => white.M[(int)y, (int)x] ? 'W' : 's');
        c.Stamp(30, 16, ".KK.", "K..K", "..sK", ".sK.");
        Eye(c, 27 + look, 28, PgEyes.Open, true);
        Eye(c, 35 + look, 28, PgEyes.Open, false);
        var beak = new Mask().Ellipse(P(32.5 + look, 33.6), 2.8, 2.3);
        c.Paint(beak, (_, y) => y > 34 ? 'r' : 'R');
        c.Stamp(24 + look, 33, "PP", "PP");
        c.Stamp(39 + look, 33, "PP", "PP");
    });

    // ---- strips --------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new G
            {
                Puff = i % 4 is 1 or 2 ? 0.4 : 0,
                Head = P(33, 30 + (i is 3 or 4 ? 0.7 : 0)),
                Near = i is 3 or 4 ? 114 : 107,
                Eyes = i == 6 ? PgEyes.Closed : i is 5 or 7 ? PgEyes.Half : PgEyes.Open,
            });
    }

    /// <summary>The waddle: the whole bird rocks from foot to foot and bobs, flippers held a little out.</summary>
    private static IEnumerable<Canvas> Waddle(double rock, double flipper, Func<int, PgEyes> eyes, Func<int, double> open)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var n = Step(p, 34, 0, 3.5, 2.6); var f = Step(p - 0.5, 27.5, 0, 3.5, 2.6);
            var bob = Math.Abs(Sin(p));
            yield return Stand(new G
            {
                Tilt = rock * Sin(p), Dy = -bob * 1.4, Eyes = eyes(i), Open = open(i),
                Near = flipper + 12 * Sin(p), Far = 180 - flipper + 12 * Sin(p),
                NX = n.X, NL = -n.Y, FX = f.X, FL = -f.Y, NDeg = n.Y < 0 ? 18 : 0, FDeg = f.Y < 0 ? 18 : 0,
            });
        }
    }

    /// <summary>A bit of kicked-up snow behind the slide.</summary>
    private static void Puffs(Canvas c, int i)
    {
        var a = i % 3;
        c.Stamp(7 - a * 2, 57 - a * 3, ".KK.", "KWWK", ".KK.");
        var b = (i + 2) % 3;
        c.Stamp(6 - b * 2, 50 - b * 2, "KK", "KK");
    }

    /// <summary>Flat on the tummy, head up, feet out behind: the run is a slide.</summary>
    private static G Flat(double bounce = 0) => new()
    {
        Lo = P(23, 49.5 + bounce), Hi = P(35, 50 + bounce), Head = P(45, 43 + bounce),
        NA = P(11.5, 52 + bounce), FA = P(13, 47 + bounce), NDeg = 180, FDeg = 195,
        Near = 190, Far = 15, NearLen = 15, FarLen = 14, Shoulder = P(-3, -4),
    };

    private static IEnumerable<Canvas> Slide()
    {
        for (var i = 0; i < 6; i++)
        {
            var b = -Math.Abs(Sin(i / 6.0)) * 2;
            yield return Stand(Flat(b) with
            {
                Eyes = i is 2 or 3 ? PgEyes.Happy : PgEyes.Wide, Open = i % 3 == 0 ? 0.3 : 0.8,
                Near = 193 + 14 * Sin(i / 6.0), NA = P(12, 51 + b + 2.5 * Sin(i / 3.0)), FA = P(13, 47 + b - 2 * Sin(i / 3.0)),
            }, after: c => Puffs(c, i));
        }
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // peeping and flapping
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(new G
                    {
                        Eyes = PgEyes.Happy, Open = up ? 1 : 0.2, BeakDeg = -8, Near = up ? 200 : 120, Far = up ? -20 : 60,
                        Dy = up ? -1.5 : 0,
                    });
                }
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Head = P(35, 33.5 + (i is 1 or 2 ? 1 : 0)), BeakDeg = 35, Near = 98, Far = 84, Blush = false,
                        Eyes = i == 3 ? PgEyes.Closed : PgEyes.Half,
                    });
                break;
            case "sleepy":
            {
                (double Y, PgEyes E)[] nod = [(31, PgEyes.Half), (32, PgEyes.Half), (35, PgEyes.Closed), (32.5, PgEyes.Half)];
                foreach (var (y, eyes) in nod)
                    yield return Stand(new G { Head = P(33 + (y - 31) * 0.5, y), BeakDeg = 8 + (y - 31) * 7, Puff = 0.5, Eyes = eyes });
                break;
            }
            case "excited": // big flipper flaps with little hops
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(new G
                    {
                        Eyes = up ? PgEyes.Wide : PgEyes.Happy, Open = up ? 1 : 0.4, BeakDeg = -12, Dy = up ? -4 : 0,
                        Near = up ? 220 : 130, Far = up ? -40 : 50, NearLen = 15, FarLen = 14,
                    });
                }
                break;
            case "grumpy": // head low, flippers stiff behind
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Tilt = 9, Dx = -1.5, Puff = 0.8, Head = P(33.5 + (i == 2 ? 1 : 0), 31.5), Near = i % 2 == 0 ? 160 : 150, Far = 45,
                        Eyes = PgEyes.Angry, Open = i is 1 or 2 ? 0.6 : 0.2, Blush = false,
                    });
                break;
            case "scared":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Tilt = -9, Dx = (i % 2) * 0.8 - 0.4, Head = P(32.5, 29), Near = 140 + (i % 2) * 10, Far = 30, Eyes = PgEyes.Wide,
                        Open = 0.3, Blush = false,
                    });
                break;
            case "curious":
                yield return Stand(new G { Head = P(34, 29) });
                yield return Stand(new G { Head = P(36, 29), Tilt = 5, Eyes = PgEyes.Wide });
                yield return Stand(new G { Head = P(37, 30), Tilt = 8, Eyes = PgEyes.Wide, Open = 0.3, BeakDeg = 16 });
                yield return Stand(new G { Head = P(33, 28.5), Tilt = -3 });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Stand(Sitting(P(35, 39 + (i is 1 or 2 ? 0.8 : 0))) with
                    {
                        BeakDeg = 30, Blush = false, Eyes = i == 3 ? PgEyes.Closed : PgEyes.Half,
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    /// <summary>Plopped down on its bottom with the feet stuck out in front.</summary>
    private static G Sitting(V head) => new()
    {
        Lo = P(31, 50.5), Hi = P(31.5, 44), Head = head, NA = P(42, 59.4), FA = P(38, 57.5), NDeg = -8, FDeg = -16,
        Near = 112, Far = 68,
    };

    private static G Air(double dy, double near, double far, PgEyes eyes, double open, double tuck, double tilt = 0) => new()
    {
        Dy = dy, Tilt = tilt, Near = near, Far = far, Eyes = eyes, Open = open, NearLen = 15, FarLen = 14,
        NA = P(34 - tuck * 2, 60 + dy - tuck * 3), FA = P(26 - tuck * 2, 59 + dy - tuck * 3), NDeg = 25 + tuck * 20, FDeg = 25 + tuck * 20,
    };

    private static G Hold(double sway, PgEyes eyes, double open, double near, double far, double kick = 0) => new()
    {
        Tilt = sway * 7, Dy = -5, Dx = sway, Near = near, Far = far, Eyes = eyes, Open = open, Blush = false,
        NA = P(35 - sway * 1.5 + kick * 2, 56 - kick), FA = P(27 - sway * 1.5 - kick * 2, 55.5 + kick), NDeg = 55 - kick * 20, FDeg = 55 + kick * 20,
    };

    private static Canvas Climbing(int i)
    {
        var s = Sin(i / 6.0);
        return Stand(new G
        {
            Dx = 11, Dy = -2 - Math.Abs(s), Head = P(33, 29 + s * 0.6), Near = s > 0 ? 235 : 150, Far = s > 0 ? -50 : -5, FarLen = 14,
            Eyes = PgEyes.Open,
            // feet paddling flat against the wall to the right, one up, one down
            NA = P(55.5, 47 + s * 3.5), FA = P(55.5, 53 - s * 3.5), NDeg = -80, FDeg = -80,
        });
    }

    /// <summary>A little silver fish lying at (x, y) = its middle.</summary>
    private static void Fish(Canvas c, int x, int y) => c.Stamp(x - 4, y - 2,
        "...KKK...", "K.KSSSKK.", "KKSSSSKSK", "K.KsssSK.", "...KKK...");

    private static IEnumerable<Canvas> Eat()
    {
        G peck(PgEyes e, double open) => new()
        {
            Dx = -3, Tilt = 14, Head = P(37.5, 41), BeakDeg = 58, Eyes = e, Open = open, Near = 150, Far = 40,
        };
        yield return Stand(new G { Head = P(34, 31), BeakDeg = 30, Eyes = PgEyes.Wide, Open = 0.3 }, after: c => Fish(c, 50, 58));
        yield return Stand(peck(PgEyes.Closed, 1), after: c => Fish(c, 51, 58));
        yield return Stand(new G { Head = P(33, 29), BeakDeg = -35, Eyes = PgEyes.Happy, Open = 1, Near = 135 }, after: c => Fish(c, 49, 26));
        yield return Stand(new G { Head = P(33, 28), BeakDeg = -55, Eyes = PgEyes.Squeeze, Open = 1, Puff = 0.5 },
            after: c => c.Stamp(44, 24, "K..K", "KKKS", "KSSK", ".KK."));
        yield return Stand(new G { Head = P(33, 30.5), Eyes = PgEyes.Happy, Puff = 1.2 });
        yield return Stand(new G { Head = P(33, 30), Eyes = PgEyes.Happy, Open = 0.5, Near = 140 });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Waddle(9, 130, _ => PgEyes.Open, _ => 0),
        "walk_a" => Waddle(10, 150, i => i is 2 or 5 ? PgEyes.Happy : PgEyes.Open, i => i is 2 or 5 ? 0.6 : 0),
        "run_a" => Slide(),
        "held" => Enumerable.Range(0, 4).Select(i => Stand(Hold(i switch { 0 => -0.8, 2 => 0.8, _ => 0 },
            i == 3 ? PgEyes.Half : PgEyes.Wide, i is 0 or 2 ? 0.5 : 0, i % 2 == 0 ? 130 : 118, i % 2 == 0 ? 50 : 62))),
        "idle_a" => // a feather shake, then a contented blink
        [
            Stand(new G { Puff = 0.9, Eyes = PgEyes.Half, Near = 130, Far = 50 }),
            Stand(new G { Puff = 1.3, Tilt = -7, Eyes = PgEyes.Squeeze, Near = 160, Far = 30 }),
            Stand(new G { Puff = 1.3, Tilt = 7, Eyes = PgEyes.Squeeze, Near = 140, Far = 20 }),
            Stand(new G { Eyes = PgEyes.Happy }),
        ],
        "jump_a" =>
        [
            Stand(Air(-5, 160, 20, PgEyes.Wide, 0.6, 0.5)),
            Stand(Air(-9, 215, -35, PgEyes.Happy, 1, 1, 5)),
            Stand(Air(-8, 180, 0, PgEyes.Open, 0.3, 0.8, 8)),
            Stand(Air(-4, 225, -45, PgEyes.Wide, 0, 0.2)),
        ],
        "jump_ant" =>
        [
            Stand(new G { Lo = P(31, 50), Hi = P(32, 43), Head = P(33, 34.5), Near = 130, Far = 55 }),
            Stand(new G { Lo = P(31, 50.5), Hi = P(32.5, 45), Head = P(34, 37), Puff = 0.8, Near = 160, Far = 30, Eyes = PgEyes.Wide }),
        ],
        "land" =>
        [
            Stand(new G { Lo = P(31, 50.5), Hi = P(32, 45), Head = P(33, 36.5), Puff = 0.8, Near = 165, Far = 15, Eyes = PgEyes.Closed }),
            Stand(new G { Lo = P(31, 49.5), Hi = P(32, 41), Head = P(33, 32) }),
        ],
        "land_hard" =>
        [
            Stand(Flat() with { Head = P(45, 49), Near = 218, Far = -35, Eyes = PgEyes.Squeeze, Open = 0.7, Blush = false, BeakDeg = 0 }),
            Stand(Flat() with { Head = P(44, 45), Eyes = PgEyes.Squeeze, Blush = false }),
            Stand(new G { Lo = P(31, 50), Hi = P(32, 43), Head = P(33, 34), Eyes = PgEyes.Half }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(Sitting(P(32.5, 35 + (i is 2 or 3 ? 0.7 : 0))) with
        {
            Puff = i is 2 or 3 ? 0.5 : 0, Eyes = i == 4 ? PgEyes.Closed : PgEyes.Open,
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Stand(Sitting(P(32.5, 35)) with // sitting and wiggling its feet
        {
            NA = P(42, 59.4 - (i is 1 or 2 ? 3 : 0)), FA = P(38, 57.5 - (i is 3 or 4 ? 3 : 0)),
            NDeg = i is 1 or 2 ? -35 : -8, FDeg = i is 3 or 4 ? -40 : -16,
            Eyes = i is 0 or 5 ? PgEyes.Open : PgEyes.Happy, Near = i % 2 == 0 ? 112 : 130,
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Stand(new G // asleep on its feet, head sunk into its shoulders
        {
            Head = P(33, 35.5), Lo = P(31, 48.5), Hi = P(32, 41), BeakDeg = 45, Puff = i is 2 or 3 or 4 ? 1.1 : 0.4,
            Eyes = PgEyes.Closed, Near = 102, Far = 80,
        }, after: c => Zzz(c, 51, 26, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(Flat() with // flat on its tummy, chin down
        {
            Head = P(43, 48), Puff = i is 2 or 3 or 4 ? 0.8 : 0, Eyes = PgEyes.Closed, BeakDeg = 12, Near = 180, NearLen = 13,
        }, after: c => Zzz(c, 52, 32, i / 5.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Stand(Hold(i % 2 == 0 ? -1.3 : 1.3, i % 2 == 0 ? PgEyes.Squeeze : PgEyes.Angry, 1,
            i % 2 == 0 ? 215 : 120, i % 2 == 0 ? 60 : -35, i % 2 == 0 ? 1.3 : -1.3))),
        "fidget_look" =>
        [
            Stand(new G()), Stand(new G { Head = P(35, 29.5), Tilt = 3 }),
            Stand(new G { Head = P(36, 29), Tilt = 6, Eyes = PgEyes.Wide }),
            Stand(new G { Head = P(30, 29.5), Tilt = -5 }),
            Stand(new G { Head = P(34, 29), Eyes = PgEyes.Wide }), Stand(new G { Eyes = PgEyes.Happy }),
        ],
        "fidget_yawn" =>
        [
            Stand(new G { Eyes = PgEyes.Half }),
            Stand(new G { Head = P(32.5, 29), BeakDeg = -12, Eyes = PgEyes.Closed, Open = 0.4 }),
            Stand(new G { Head = P(32, 28.5), BeakDeg = -25, Eyes = PgEyes.Squeeze, Open = 1, Puff = 0.6, Near = 135, Far = 50 }),
            Stand(new G { Head = P(32, 28), BeakDeg = -28, Eyes = PgEyes.Squeeze, Open = 1, Puff = 0.9, Near = 150, Far = 35 }),
            Stand(new G { Head = P(33, 30), Eyes = PgEyes.Closed }),
            Stand(new G { Eyes = PgEyes.Half }),
        ],
        "fidget_stretch" =>
        [
            Stand(new G { Near = 130, Far = 50, Eyes = PgEyes.Half }),
            Stand(new G { Near = 165, Far = 15, Eyes = PgEyes.Closed }),
            Stand(new G { Near = 210, Far = -35, Eyes = PgEyes.Squeeze, Open = 0.8, Tilt = -5, Dy = -1, NearLen = 16, FarLen = 15 }),
            Stand(new G { Near = 225, Far = -50, Eyes = PgEyes.Squeeze, Open = 0.5, Tilt = -5, Dy = -1, NearLen = 16, FarLen = 15 }),
            Stand(new G { Near = 150, Far = 30, Eyes = PgEyes.Happy }),
            Stand(new G { Eyes = PgEyes.Happy }),
        ],
        "grabbed" =>
        [
            Stand(Hold(0, PgEyes.Wide, 1, 200, -20, 1)),
            Stand(Hold(0.6, PgEyes.Wide, 0.3, 120, 60, -1)),
        ],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Stand(Hold(s, i == 3 ? PgEyes.Closed : PgEyes.Half, 0, 100 + s * 6, 78 + s * 6))),
        "thrown" =>
        [
            Stand(Air(-8, 200, -20, PgEyes.Wide, 1, -0.3, -14)),
            Stand(Air(-7, 150, 25, PgEyes.Squeeze, 1, -0.5, -6)),
            Stand(Air(-8, 230, -50, PgEyes.Wide, 1, -0.3, 8)),
            Stand(Air(-7, 165, 10, PgEyes.Squeeze, 0.6, -0.5, 0)),
        ],
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(Climbing),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown penguin animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the flipper flap.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
