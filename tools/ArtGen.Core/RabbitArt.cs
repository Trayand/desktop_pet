// Soft grey rabbit (own art, drawn in code with the v3 cat's Mask/Canvas, same method as the goose). Side view facing
// RIGHT (facesLeft = false): a round haunch with a white cotton tail, a big round head with a puffy muzzle, two long
// upright ears with pink insides, white socks and a white chest.
// Same 32 strip names, fps and loop flags as the v3 cat; species moves: a hop (walk, walk_a, run_a), ear twitches (idle,
// idle_a), the binky (idle_happy, idle_excited), a hind-foot thump (idle_grumpy), standing up to look (idle_curious,
// fidget_look), washing its nose (sit_b), sleeping as a loaf (sleep_a) or flopped flat (sleep_b) and nibbling a carrot (eat).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum RbEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }

public static class RabbitArt
{
    public const string PackDir = "assets/builtin-pack-rabbit";
    public const string DisplayName = "Rabbit";

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

    /// <summary>Screen direction: 0 = right, positive turns clockwise on screen (down), -90 = up.</summary>
    private static V Dir(double deg) => P(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));

    /// <summary>Rotates a point about <paramref name="c"/>; positive = counter-clockwise on screen (nose up).</summary>
    private static V Rot(V p, V c, double deg)
    {
        double co = Math.Cos(-deg * Math.PI / 180), s = Math.Sin(-deg * Math.PI / 180);
        var v = p - c;
        return c + P(v.X * co - v.Y * s, v.X * s + v.Y * co);
    }

    /// <summary>Paints a shape over the art: dark outline against empty space, a softer <paramref name="inner"/> line over the body.</summary>
    private static void PaintOver(Canvas c, Mask m, char inner, Func<double, double, char> fill)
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

    private sealed record Face(RbEyes Eyes = RbEyes.Open, bool Mouth = false, bool Blush = true);

    // ---- the rig ---------------------------------------------------------------

    private sealed record R
    {
        public double Dx, Dy, Tilt, Low, Stretch, Puff, HX, HY;
        public double EarA = -106, EarB = -78, BendA, BendB, EarLen = 17;   // near and far ear: angle and tip bend
        public double HindX, HindLift, HindDeg, FrontX, FrontLift;
        public V? Heel, Paw;      // absolute hind heel / front paw (held, air)
        public bool Sit;          // front paws tucked under the chest
        public bool Wash;         // both front paws up at the nose
        public Face Face = new();
    }

    private static Canvas Stand(R g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var pv = P(28, 50);
        V T(V p) => Rot(p + P(0, g.Low), pv, g.Tilt) + P(g.Dx, g.Dy);

        var haunch = T(P(22 - g.Stretch, 49.5 - g.Low * 0.4));
        var chest = T(P(33 + g.Stretch * 0.6, 49.5 - g.Low * 0.2));
        var head = T(P(41.5 + g.Stretch + g.HX, 36.5 + g.HY));

        V heel = g.Heel ?? P(16.5 + g.HindX + g.Dx, 59.6 + g.Dy - g.HindLift);
        V paw = g.Paw ?? P(37.5 + g.FrontX + g.Dx, 59.8 + g.Dy - g.FrontLift);

        void Ear(V root, double a, double bend, bool far)
        {
            var mid = root + Dir(a) * (g.EarLen * 0.55);
            var tip = mid + Dir(a + bend) * (g.EarLen * 0.45);
            var m = new Mask().Capsule(root, mid, 2.3, 3.2).Capsule(mid, tip, 3.2, 1.7);
            PaintOver(c, m, 'K', (_, _) => far ? 's' : 'S');
            var inner = new Mask().Capsule(V.Lerp(root, mid, 0.55), mid, 0.9, 1.3).Capsule(mid, V.Lerp(mid, tip, 0.6), 1.3, 0.6);
            for (var y = 0; y < 64; y++)
                for (var x = 0; x < 64; x++)
                    if (inner.M[y, x] && c.P[y, x] is 'S' or 's') c.P[y, x] = 'P';
        }

        // far side: far front paw and far hind foot, a shade darker
        if (!g.Sit && !g.Wash)
            c.Paint(new Mask().Capsule(T(P(34, 52)), paw + P(-3.6, -0.6), 2.2, 1.9).Ellipse(paw + P(-2.8, -0.3), 2.6, 1.7), (_, _) => 's');
        c.Paint(new Mask().Capsule(heel + P(3.5, -1.0), heel + P(3.5, -1.0) + Dir(g.HindDeg) * 9, 2.2, 1.8), (_, _) => 's');

        // cotton tail
        var tail = haunch + P(-11.2, -3.5);
        c.Paint(new Mask().Ellipse(tail, 4.3, 4.3), (x, y) => y > tail.Y + 1.6 ? 'S' : 'W');

        // body
        var body = new Mask().Ellipse(haunch, 11 + g.Puff, 10 + g.Puff)
            .Capsule(haunch + P(2, 0.5), chest, 9 + g.Puff, 7.8 + g.Puff)
            .Ellipse(chest, 8 + g.Puff, 8.4 + g.Puff)
            .Capsule(chest, head + P(-2, 3), 6.5, 5.5);
        PaintOver(c, body, 's', (x, y) =>
            In(x, y, chest + P(5.5, 0.5), 6, 8) ? 'W' : In(x, y, haunch + P(-1, -1), 13, 11.5) && !In(x, y, haunch + P(2, -2), 11.5, 10) ? 's' : 'S');

        // the thigh: a soft round line on the haunch
        var thigh = new Mask().Ellipse(haunch + P(1.5, 2.5), 7.6, 6.8);
        PaintOver(c, thigh, 's', (_, _) => 'S');

        // near hind foot (long, white sock); a short leg joins it to the haunch when it leaves the ground
        var toe = heel + Dir(g.HindDeg) * 10.5;
        if (g.Heel is not null || g.HindLift > 2 || Math.Abs(g.HindX) > 2)
            PaintOver(c, new Mask().Capsule(haunch + P(0, 4), heel, 3.6, 2.4), 's', (_, _) => 'S');
        PaintOver(c, new Mask().Capsule(heel, toe, 2.3, 2.1), 's', (_, _) => 'W');

        // near front leg
        if (g.Sit && !g.Wash)
            PaintOver(c, new Mask().Ellipse(T(P(38, 57.6 - g.Low)), 4.2, 2.4), 'K', (_, _) => 'W');
        else if (!g.Wash)
        {
            var hip = T(P(36.5, 51));
            var leg = new Mask().Capsule(hip, paw, 2.6, 2.0).Ellipse(paw + P(1.0, 0.1), 3.0, 1.9);
            PaintOver(c, leg, 's', (x, y) => In(x, y, paw + P(0.5, 0), 4, 3) ? 'W' : 'S');
        }

        // far ear behind the head, then the head, then the near ear
        Ear(head + P(1.5, -5.5), g.EarB, g.BendB, true);
        var skull = new Mask().Ellipse(head, 9.2, 8.2).Ellipse(head + P(4.8, 2.6), 5.2, 4.4);
        PaintOver(c, skull, 's', (x, y) => In(x, y, head + P(5.6, 4.0), 5.2, 3.9) ? 'W' : 'S');
        Ear(head + P(-4, -5), g.EarA, g.BendA, false);
        Features(c, head, g.Face);

        if (g.Wash)
            foreach (var dx in new[] { 6.0, 1.0 })
            {
                var w = paw + P(dx - 3, 0);
                PaintOver(c, new Mask().Capsule(T(P(41, 49.5)), w, 2.6, 1.9).Ellipse(w, 2.5, 2.2), 'K', (x, y) => In(x, y, w, 3, 3) ? 'W' : 'S');
            }
        after?.Invoke(c);
    });

    private static void Features(Canvas c, V head, Face f)
    {
        int ex = (int)Math.Round(head.X + 1.8), ey = (int)Math.Round(head.Y - 1.6);
        switch (f.Eyes)
        {
            case RbEyes.Open: c.Stamp(ex - 1, ey - 2, ".KK.", "KKWK", "KKKK", "KKKK", ".KK."); break;
            case RbEyes.Wide: c.Stamp(ex - 2, ey - 3, ".KKK.", "KKWWK", "KKWKK", "KKKKK", "KKKKK", ".KKK."); break;
            case RbEyes.Half: c.Stamp(ex - 1, ey, "KKKK", "KKWK", ".KK."); break;
            case RbEyes.Angry: c.Stamp(ex - 2, ey - 2, "K....", ".KKKK", ".KKWK", "..KK."); break;
            case RbEyes.Closed: c.Stamp(ex - 2, ey, "K...K", ".KKK."); break;
            case RbEyes.Happy: c.Stamp(ex - 2, ey - 1, ".KKK.", "K...K"); break;
            case RbEyes.Squeeze: c.Stamp(ex - 1, ey - 2, "KK..", "..KK", "KK.."); break;
        }
        // pink nose at the tip of the muzzle and the little split mouth under it
        int nx = (int)Math.Round(head.X + 7.6), ny = (int)Math.Round(head.Y + 0.8);
        c.Stamp(nx, ny, "PP", "PP");
        c.Ink(nx, ny + 2, 'K');
        if (f.Mouth) c.Stamp(nx - 2, ny + 3, "KKKK", "KppK", ".KK.");
        else { c.Ink(nx - 1, ny + 3, 'K'); c.Ink(nx + 1, ny + 3, 'K'); c.Ink(nx - 2, ny + 3, 'K'); }
        if (f.Blush) { c.Ink(ex - 2, ey + 5, 'P'); c.Ink(ex - 1, ey + 5, 'P'); c.Ink(ex, ey + 5, 'P'); }
    }

    // ---- other views -------------------------------------------------------------

    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
        {
            var root = P(32 + look + sx * 4.5, 27);
            var tip = root + P(sx * 3, -16);
            c.Paint(new Mask().Capsule(root, tip, 3.4, 2.4), (_, _) => 'S');
            var inner = new Mask().Capsule(V.Lerp(root, tip, 0.2), V.Lerp(root, tip, 0.9), 1.4, 0.8);
            for (var y = 0; y < 64; y++) for (var x = 0; x < 64; x++) if (inner.M[y, x]) c.P[y, x] = 'P';
        }
        foreach (var sx in new[] { -1, 1 })
            c.Paint(new Mask().Ellipse(P(32 + sx * 9, 59.5), 5.5, 2.6), (_, _) => 'W');
        PaintOver(c, new Mask().Ellipse(P(32, 49), 11.5, 10.5), 'K', (x, y) => In(x, y, P(32, 50), 7, 8.5) ? 'W' : 'S');
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Ellipse(P(32 + sx * 3.8, 58.5), 3, 2.8), 's', (_, _) => 'W');
        var h = P(32 + look, 34);
        PaintOver(c, new Mask().Ellipse(h, 11, 9.4), 'K', (x, y) => In(x, y, h + P(0, 5), 6.5, 4.2) ? 'W' : 'S');
        int bx = (int)h.X;
        foreach (var ex in new[] { bx - 7, bx + 3 }) c.Stamp(ex, 30, ".KK.", "KKWK", "KKKK", "KKKK", ".KK.");
        c.Stamp(bx - 1, 36, "PP", "PP");
        c.Stamp(bx - 2, 38, "K..K", ".KK.");
        c.Stamp(bx - 9, 37, "PP"); c.Stamp(bx + 7, 37, "PP");
    });

    // ---- strips ------------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new R
            {
                Puff = i % 4 is 1 or 2 ? 0.4 : 0,
                BendA = i == 5 ? -35 : 0, EarA = i == 5 ? -112 : -106, // one ear flicks
                Face = new Face(i == 3 ? RbEyes.Closed : RbEyes.Open),
            });
    }

    /// <summary>The hop: crouch, push off, fly (ears streaming back), reach, land on the front paws, gather.</summary>
    private static IEnumerable<Canvas> Hop(double height, double reach, Face face)
    {
        yield return Stand(new R { Low = 2.2, EarA = -110, Face = face });
        yield return Stand(new R
        {
            Tilt = 14, Dy = -height * 0.35, Stretch = reach * 0.3, EarA = -124, EarB = -100,
            HindX = -1, HindDeg = 22, FrontLift = 5, FrontX = 1, Face = face,
        });
        yield return Stand(new R
        {
            Tilt = 6, Dy = -height, Stretch = reach, EarA = -146, EarB = -130, BendA = -8,
            HindX = -5, HindLift = 4, HindDeg = 18, FrontLift = 4, FrontX = 5, Face = face,
        });
        yield return Stand(new R
        {
            Tilt = -7, Dy = -height * 0.85, Stretch = reach * 0.6, EarA = -124, EarB = -100,
            HindX = -2, HindLift = 5, HindDeg = 8, FrontLift = 1, FrontX = 5, Face = face,
        });
        yield return Stand(new R { Tilt = -8, Dy = -1, EarA = -94, EarB = -66, HindX = 2, HindLift = 4, FrontX = 3, Face = face });
        yield return Stand(new R { Low = 1.4, EarA = -100, BendA = 10, HindX = 2, Face = face });
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // the binky: a joyful leap with a mid-air kick and ear flip
            {
                var f = new Face(RbEyes.Happy, true);
                yield return Stand(new R { Low = 2.5, EarA = -112, Face = new Face(RbEyes.Happy) });
                yield return Stand(new R { Dy = -6, Tilt = 16, HindDeg = 30, FrontLift = 5, FrontX = 2, EarA = -130, Face = f });
                yield return Stand(new R { Dy = -9, Tilt = -10, HindX = -5, HindLift = 9, HindDeg = -30, FrontLift = 3, FrontX = 3, EarA = -70, EarB = -45, BendA = 30, Face = f });
                yield return Stand(new R { Dy = -8, Tilt = 12, HindX = 2, HindLift = 3, HindDeg = 35, FrontLift = 8, EarA = -145, EarB = -125, BendA = -25, Face = f });
                yield return Stand(new R { Dy = -3, Tilt = -5, FrontX = 3, HindLift = 2, EarA = -95, Face = f });
                yield return Stand(new R { Low = 2, EarA = -100, BendA = 20, BendB = 15, Face = new Face(RbEyes.Happy) });
                break;
            }
            case "excited": // quick little binkies on the spot
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 1;
                    var twist = i % 4 == 1 ? 1 : -1;
                    yield return Stand(up
                        ? new R { Dy = -8, Tilt = 13 * twist, HindX = -3, HindLift = 4, HindDeg = 25 * twist, FrontLift = 6, EarA = -120 - 25 * twist, EarB = -95 - 25 * twist, Face = new Face(RbEyes.Happy, true) }
                        : new R { Low = 2, EarA = -96, EarB = -70, Face = new Face(RbEyes.Wide) });
                }
                break;
            case "sad": // ears hanging down the back
                for (var i = 0; i < 4; i++)
                    yield return Stand(new R
                    {
                        HY = 5 + (i is 1 or 2 ? 1 : 0), Low = 1.5, EarA = -178, EarB = -165, BendA = -35, BendB = -30,
                        Face = new Face(i == 3 ? RbEyes.Closed : RbEyes.Half, false, false),
                    });
                break;
            case "sleepy":
            {
                (double Y, RbEyes E, double Ear)[] nod = [(1, RbEyes.Half, -125), (3, RbEyes.Half, -145), (6, RbEyes.Closed, -168), (3.5, RbEyes.Half, -140)];
                foreach (var (y, eyes, ear) in nod)
                    yield return Stand(new R { Sit = true, Low = 1.5, HY = y, EarA = ear, EarB = ear + 22, BendA = -20, Face = new Face(eyes) });
                break;
            }
            case "grumpy": // the thump: the hind foot lifts and slaps the ground
                for (var i = 0; i < 4; i++)
                    yield return Stand(new R
                    {
                        EarA = -148, EarB = -130, HY = 2, HindLift = i % 2 == 1 ? 5 : 0, HindDeg = i % 2 == 1 ? -15 : 0,
                        Tilt = i % 2 == 1 ? -3 : 0, Face = new Face(RbEyes.Angry, false, false),
                    });
                break;
            case "scared": // flattened and trembling
                for (var i = 0; i < 4; i++)
                    yield return Stand(new R
                    {
                        Low = 3, Dx = i % 2 == 0 ? -0.5 : 0.5, EarA = -174, EarB = -160, HY = 3, HX = -2,
                        Face = new Face(RbEyes.Wide, i % 2 == 1, false),
                    });
                break;
            case "curious": // stands up on its hind feet to look
                yield return Stand(new R { Tilt = 14, FrontLift = 8, EarA = -100, EarB = -80 });
                yield return Stand(new R { Tilt = 28, Dx = 2, FrontLift = 14, FrontX = 1, EarA = -92, EarB = -74 });
                yield return Stand(new R { Tilt = 28, Dx = 2, FrontLift = 14, FrontX = 1, EarA = -92, EarB = -60, BendB = 45, Face = new Face(RbEyes.Wide) });
                yield return Stand(new R { Tilt = 22, Dx = 1, FrontLift = 11, EarA = -96, EarB = -76, Face = new Face(RbEyes.Wide) });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new R
                    {
                        Sit = true, Low = 1.5, HY = 7 + (i is 1 or 2 ? 0.8 : 0), EarA = -172, EarB = -150, BendA = -30, Puff = i is 1 or 2 ? 0.5 : 0,
                        Face = new Face(i == 3 ? RbEyes.Closed : RbEyes.Half, false, false),
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    private static Canvas Air(double dy, double tilt, double ear, Face face, double kick) => Stand(new R
    {
        Dy = dy, Tilt = tilt, Stretch = 2, EarA = ear, EarB = ear + 22, Face = face,
        HindX = -4 - kick, HindLift = 4 + kick, HindDeg = 15 + kick * 5, FrontLift = 5, FrontX = 4,
    });

    /// <summary>Held up: the body tips upright and the feet dangle.</summary>
    private static Canvas Hold(double sway, Face face, double ear, double kick = 0) => Stand(new R
    {
        Tilt = 48 + sway * 3, Dx = 3 + sway, Dy = -5, HX = -3, HY = 3, EarA = ear + sway * 6, EarB = ear + 26 + sway * 6, Face = face,
        Heel = P(21 + sway + kick * 2, 57.5 - kick * 2), HindDeg = 40 - kick * 20,
        Paw = P(45 + sway - kick * 2, 47 + kick * 2),
    });

    private static Canvas Climbing(double p)
    {
        var s = Sin(p);
        var c = Stand(new R
        {
            Dx = -1, Dy = -3, EarA = -160, EarB = -140, Stretch = s,
            FrontX = 2 + s * 3, FrontLift = -1 + Math.Max(0, -s) * 3, HindX = -s * 3, HindLift = Math.Max(0, s) * 3,
        });
        return OnWall(c);
    }

    /// <summary>Turns the side view nose-up and presses it against the right wall (feet on the wall).</summary>
    private static Canvas OnWall(Canvas c)
    {
        c.Rotate(3);
        int right = 0, low = 0, top = 63;
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (c.P[y, x] != '.') { right = Math.Max(right, x); low = Math.Max(low, y); top = Math.Min(top, y); }
        int dx = 62 - right, dy = Math.Max(1 - top, 60 - low);
        var r = new Canvas();
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (c.P[y, x] != '.') r.Set(x + dx, y + dy, c.P[y, x]);
        return r;
    }

    // a carrot on the ground, shorter with every bite
    private static void Carrot(Canvas c, int len)
    {
        const double x = 50.5;
        var m = new Mask().Capsule(P(x + len, 60), P(x + 1.5, 59.5), 0.6, 2.4);
        c.Paint(m, (_, y) => y > 60.3 ? 'o' : 'O');
        c.Stamp((int)x - 3, 54, "gg.g.", ".g.gg", "gggg.", "..gg.", "...gg");
    }

    private static IEnumerable<Canvas> Eat()
    {
        R bite(double hy, bool mouth) => new() { Tilt = -7, Dx = -3, HY = hy, EarA = -120, EarB = -92, Face = new Face(RbEyes.Happy, mouth) };
        yield return Stand(new R { Dx = -3, HY = 3, Face = new Face(RbEyes.Wide) }, after: c => Carrot(c, 11));
        yield return Stand(bite(12.5, true), after: c => Carrot(c, 10));
        yield return Stand(bite(10, false), after: c => Carrot(c, 9));
        yield return Stand(bite(12.5, true), after: c => Carrot(c, 7));
        yield return Stand(bite(10, false), after: c => Carrot(c, 6));
        yield return Stand(new R { Dx = -3, Face = new Face(RbEyes.Happy) }, after: c => Carrot(c, 5));
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Hop(6, 2, new Face()),
        "walk_a" => Hop(5, 1.5, new Face(RbEyes.Happy)),
        "run_a" => Hop(8, 3.5, new Face(RbEyes.Wide, true)),
        "held" => Enumerable.Range(0, 4).Select(i => Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 },
            new Face(i == 3 ? RbEyes.Half : RbEyes.Wide, false, false), -150)),
        "idle_a" => // ear twitches: one tip flops, then the other, then both perk up
        [
            Stand(new R { EarA = -112, BendA = -55 }),
            Stand(new R { EarA = -100, BendA = 0, BendB = 55 }),
            Stand(new R { EarA = -128, BendA = -20, EarB = -60, BendB = 20, Face = new Face(RbEyes.Closed) }),
            Stand(new R { EarA = -94, EarB = -80, Face = new Face(RbEyes.Happy) }),
        ],
        "jump_a" => // binky jump
        [
            Air(-5, 18, -130, new Face(RbEyes.Happy), 0),
            Air(-9, 8, -148, new Face(RbEyes.Happy, true), 1),
            Air(-9, -10, -80, new Face(RbEyes.Happy, true), 2),
            Air(-4, -8, -105, new Face(RbEyes.Wide), 0),
        ],
        "jump_ant" => [Stand(new R { Low = 1.8, EarA = -118, EarB = -92 }), Stand(new R { Low = 3.5, EarA = -140, EarB = -116, Face = new Face(RbEyes.Wide) })],
        "land" => [Stand(new R { Low = 3, EarA = -80, EarB = -55, BendA = 45, BendB = 45, Puff = 0.6, Face = new Face(RbEyes.Closed) }), Stand(new R { Low = 1 })],
        "land_hard" =>
        [
            Stand(new R { Low = 4, HY = 9, EarA = -18, EarB = -40, BendA = 20, Puff = 0.8, HindX = -3, FrontX = 6, Face = new Face(RbEyes.Squeeze, true, false) }),
            Stand(new R { Low = 3, HY = 4, EarA = -165, EarB = -30, BendA = -30, Face = new Face(RbEyes.Squeeze, false, false) }),
            Stand(new R { Low = 1, EarA = -108, EarB = -70, BendB = 35, Face = new Face(RbEyes.Half) }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(new R
        {
            Sit = true, Low = 1.5, Puff = i is 2 or 3 ? 0.5 : 0, BendB = i == 4 ? 40 : 0, Face = new Face(i == 3 ? RbEyes.Closed : RbEyes.Open),
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => i is 0 or 5
            ? Stand(new R { Sit = true, Low = 1.5, Face = new Face(i == 0 ? RbEyes.Open : RbEyes.Happy) })
            : Stand(new R // washing the nose with both paws
            {
                Low = 1.5, Wash = true, HY = 2, Paw = P(48 + (i % 2), 45 + (i % 2) * 2), EarA = -112 - (i % 2) * 6,
                Face = new Face(RbEyes.Closed, false, false),
            })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Stand(new R // loaf, ears laid back
        {
            Sit = true, Low = 2.5, HY = 5, HX = -2, EarA = -168, EarB = -152, BendA = -12, Puff = i is 2 or 3 or 4 ? 0.6 : 0,
            Face = new Face(RbEyes.Closed),
        }, after: c => Zzz(c, 53, 30, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(new R // flopped flat, chin on the ground, one ear flung forward
        {
            Sit = true, Low = 3.5, HY = 11.5, HX = 2, EarA = -172, EarB = -38, BendA = -8, BendB = 25, HindX = -4, Puff = i is 2 or 3 or 4 ? 0.6 : 0,
            Face = new Face(RbEyes.Closed),
        }, after: c => Zzz(c, 53, 36, i / 5.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Hold(i % 2 == 0 ? -1 : 1,
            new Face(i % 2 == 0 ? RbEyes.Squeeze : RbEyes.Angry, true, false), i % 2 == 0 ? -170 : -115, i % 2 == 0 ? 2 : -1)),
        "fidget_look" =>
        [
            Stand(new R()), Stand(new R { Tilt = 14, FrontLift = 8, EarA = -98 }),
            Stand(new R { Tilt = 28, Dx = 2, FrontLift = 14, EarA = -92, EarB = -70, Face = new Face(RbEyes.Wide) }),
            Stand(new R { Tilt = 28, Dx = 2, FrontLift = 14, EarA = -122, EarB = -92, BendA = -35, Face = new Face(RbEyes.Open) }),
            Stand(new R { Tilt = 14, FrontLift = 8, EarA = -100, Face = new Face(RbEyes.Wide) }), Stand(new R { Face = new Face(RbEyes.Happy) }),
        ],
        "fidget_yawn" =>
        [
            Stand(new R { Face = new Face(RbEyes.Half) }),
            Stand(new R { Tilt = 5, EarA = -125, Face = new Face(RbEyes.Closed, true) }),
            Stand(new R { Tilt = 10, HY = -1, EarA = -150, EarB = -128, Face = new Face(RbEyes.Squeeze, true) }),
            Stand(new R { Tilt = 11, HY = -1, EarA = -160, EarB = -140, Puff = 0.6, Face = new Face(RbEyes.Squeeze, true) }),
            Stand(new R { Tilt = 3, EarA = -120, Face = new Face(RbEyes.Closed) }),
            Stand(new R { Face = new Face(RbEyes.Half) }),
        ],
        "fidget_stretch" => // front paws walk forward, the haunch stays up
        [
            Stand(new R { FrontX = 3, HY = 2, Face = new Face(RbEyes.Half) }),
            Stand(new R { Tilt = -8, FrontX = 7, HY = 4, Stretch = 2, EarA = -128, Face = new Face(RbEyes.Closed) }),
            Stand(new R { Tilt = -13, FrontX = 10, HY = 6, Stretch = 3, EarA = -145, EarB = -122, Face = new Face(RbEyes.Squeeze, true) }),
            Stand(new R { Tilt = -13, FrontX = 10, HY = 6, Stretch = 3.4, EarA = -150, EarB = -128, Face = new Face(RbEyes.Squeeze) }),
            Stand(new R { Tilt = -5, FrontX = 4, HY = 2, Face = new Face(RbEyes.Happy) }),
            Stand(new R { Face = new Face(RbEyes.Happy) }),
        ],
        "grabbed" => [Hold(0, new Face(RbEyes.Wide, true, false), -100, 1.5), Hold(0.5, new Face(RbEyes.Wide, false, false), -150, -0.5)],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Hold(s, new Face(i == 3 ? RbEyes.Closed : RbEyes.Half, false, false), -165, s * 0.4)),
        "thrown" =>
        [
            Stand(new R { Dy = -7, Tilt = 24, EarA = -165, EarB = -135, HindLift = 6, HindDeg = 40, HindX = -3, FrontLift = 10, FrontX = 4, Face = new Face(RbEyes.Wide, true, false) }),
            Stand(new R { Dy = -8, Tilt = 6, EarA = -180, EarB = -150, HindLift = 9, HindDeg = 0, HindX = -5, FrontLift = 5, FrontX = 8, Face = new Face(RbEyes.Squeeze, true, false) }),
            Stand(new R { Dy = -7, Tilt = -18, EarA = -135, EarB = -105, HindLift = 10, HindDeg = -30, HindX = -4, FrontLift = 0, FrontX = 6, Face = new Face(RbEyes.Wide, true, false) }),
            Stand(new R { Dy = -8, Tilt = 0, EarA = -90, EarB = -55, BendA = 30, HindLift = 7, HindDeg = 20, HindX = -5, FrontLift = 7, FrontX = 7, Face = new Face(RbEyes.Squeeze, false, false) }),
        ],
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown rabbit animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the binky.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
