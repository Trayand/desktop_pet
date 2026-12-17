// Little green frog (own art, drawn in code with the v3 cat's Mask/Canvas, same method as the goose). Side view facing
// RIGHT (facesLeft = false): a squat round body, two big eye bumps on top of the head, a wide smile, a cream throat,
// folded jumping legs and small splayed toes.
// Same 32 strip names, fps and loop flags as the v3 cat; species moves: a hop (walk, walk_a, run_a), the throat puff
// (idle, idle_a, idle_happy, idle_excited: the ribbit), a long leap (jump_a), a tongue flick at a fly (eat) and sticky
// climbing (climb).
//
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum FgEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }

public static class FrogArt
{
    public const string PackDir = "assets/builtin-pack-frog";
    public const string DisplayName = "Frog";

    private const char Skin = 'V', Shade = 'v', Light = 'M';

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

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

    /// <summary>Draws a quadratic curve of outline pixels, only on top of the art.</summary>
    private static void Curve(Canvas c, V a, V ctrl, V b, char col = 'K')
    {
        for (var k = 0; k <= 40; k++)
        {
            var t = k / 40.0;
            var p = V.Lerp(V.Lerp(a, ctrl, t), V.Lerp(ctrl, b, t), t);
            c.Ink((int)Math.Floor(p.X), (int)Math.Floor(p.Y), col);
        }
    }

    private sealed record Face(FgEyes Eyes = FgEyes.Open, double Open = 0, bool Blush = true);

    // ---- the rig ---------------------------------------------------------------

    private sealed record F
    {
        public double Dx, Dy, Tilt, Low, Puff, Throat, HY;
        public double Leg;                 // hind legs: 0 folded, 1 stretched out behind
        public double ArmX, ArmLift;
        public V? Heel, Toe, Hand;         // absolute positions (held, climb, land)
        public Face Face = new();
    }

    private static Canvas Stand(F g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var pv = P(28, 51);
        V T(V p) => Rot(p + P(0, g.Low), pv, g.Tilt) + P(g.Dx, g.Dy);
        V G(double x, double y) => P(x + g.Dx, y + g.Dy);

        var rump = T(P(23, 50.5 - g.Low * 0.4));
        var head = T(P(39, 45 - g.Low * 0.2 + g.HY));

        var hip = rump + P(-1, 0);
        var knee = V.Lerp(G(33, 52 + g.Low * 0.5), G(17, 53), g.Leg);
        var heel = g.Heel ?? V.Lerp(G(19, 58.8), G(13.5, 56.5), g.Leg);
        var toe = g.Toe ?? V.Lerp(G(30, 60.3), G(9.5, 60), g.Leg);
        if (g.Heel is not null) knee = V.Lerp(hip, heel, 0.5) + P(4 * (1 - g.Leg), 0);
        var hand = g.Hand ?? G(43 + g.ArmX, 59.8 - g.ArmLift);

        Mask Toes(V at, double dir) => new Mask()
            .Capsule(at, at + P(4.2 * dir, 0.5), 1.3, 1.0)
            .Capsule(at, at + P(3.0 * dir, -1.8), 1.1, 0.9)
            .Ellipse(at + P(4.6 * dir, 0.5), 1.4, 1.3);

        // far limbs, darker and shifted forward
        var off = P(6.5, -0.8);
        c.Paint(new Mask().Capsule(knee + off, heel + off, 2.4, 1.8).Capsule(heel + off, toe + off, 1.8, 1.4), (_, _) => Shade);
        c.Paint(new Mask().Capsule(T(P(42, 49)), hand + off * 0.9, 2.3, 1.7).Ellipse(hand + off * 0.9 + P(1.5, 0.2), 2.4, 1.5), (_, _) => Shade);

        // the far eye bump peeks over the crown
        var farEye = head + P(8.2, -7.6);
        c.Paint(new Mask().Ellipse(farEye, 4.6, 4.6), (_, _) => Skin);
        Eye(c, farEye + P(0.6, 0), g.Face.Eyes, false);

        // body, head and near eye bump as one smooth shape
        var nearEye = head + P(-1.6, -8.2);
        var body = new Mask().Ellipse(rump, 11 + g.Puff, 9 + g.Puff)
            .Capsule(rump, head + P(-2, 1), 9 + g.Puff, 8.5 + g.Puff)
            .Ellipse(head, 11.8, 8.6)
            .Ellipse(nearEye, 6.2, 6.2);
        PaintOver(c, body, 'K', (x, y) =>
        {
            if (In(x, y, head + P(2, 8), 11, 5.6) || In(x, y, head + P(-7, 9.5), 9, 5)) return 'C'; // belly and chin
            return In(x, y, rump + P(-4, -3), 2.4, 1.8) || In(x, y, rump + P(2.5, -6), 1.8, 1.4) ? Shade : Skin;
        });
        Eye(c, nearEye + P(0.6, 0), g.Face.Eyes, true);

        // mouth
        V m0 = head + P(-3.5, 0.6), m1 = head + P(11, -0.4), mc = head + P(4, 6.4);
        if (g.Face.Open > 0.1)
        {
            var mouth = new Mask().Triangle(m0 + P(2, 1.2), m1 + P(0, -0.4), head + P(5, 3 + g.Face.Open * 4.5));
            PaintOver(c, mouth, 'K', (_, y) => y > head.Y + 1 + g.Face.Open * 3 ? 'P' : 'p');
        }
        else
        {
            Curve(c, m0, mc, m1);
            Curve(c, m0 + P(0, -1), m0 + P(0.2, -0.4), m0);
        }
        c.Ink((int)(head.X + 9), (int)(head.Y - 3.4), 'K'); // nostril
        if (g.Face.Blush) { var b = head + P(-4.5, 3); c.Ink((int)b.X, (int)b.Y, 'P'); c.Ink((int)b.X + 1, (int)b.Y, 'P'); c.Ink((int)b.X + 2, (int)b.Y, 'P'); }

        // the throat sac balloons out under the chin
        if (g.Throat > 0.05)
        {
            var t = g.Throat;
            var at = head + P(5 + t * 2.5, 6.5 + t * 1.2);
            var sac = new Mask().Ellipse(at, 4.5 + t * 4.8, 2.4 + t * 4.6);
            PaintOver(c, sac, 'K', (x, y) => In(x, y, at + P(t * 2.2, -t * 1.6), 1.4 + t, 1.1 + t * 0.8) ? 'W' : 'C');
        }

        // near front arm
        var arm = new Mask().Capsule(T(P(36.5, 51)), hand, 2.7, 1.8).Capsule(hand, hand + P(3.6, 0.4), 1.4, 1.1)
            .Capsule(hand, hand + P(-1.8, 0.8), 1.2, 1.0).Ellipse(hand + P(4.2, 0.4), 1.5, 1.4);
        PaintOver(c, arm, Shade, (_, _) => Skin);

        // near hind leg: shin and long foot, then the big thigh on top
        PaintOver(c, new Mask().Capsule(knee, heel, 2.8, 2.0).Capsule(heel, toe, 1.9, 1.5), Shade, (_, _) => Skin);
        PaintOver(c, Toes(toe, toe.X >= heel.X - 1 ? 1 : -1), 'K', (_, _) => Skin);
        var thigh = new Mask().Capsule(hip, knee, 6.2 - g.Leg * 1.6, 3.2);
        PaintOver(c, thigh, Shade, (x, y) => In(x, y, V.Lerp(hip, knee, 0.45) + P(0, -2.2), 3.6, 1.6) ? Light : Skin);
        after?.Invoke(c);
    });

    private static void Eye(Canvas c, V at, FgEyes eyes, bool near)
    {
        int x = (int)Math.Floor(at.X), y = (int)Math.Floor(at.Y);
        if (near && eyes is FgEyes.Open or FgEyes.Wide or FgEyes.Half or FgEyes.Angry)
            PaintOver(c, new Mask().Ellipse(at, 4.3, eyes == FgEyes.Wide ? 4.8 : 4.3), 'K', (_, _) => 'W');
        if (!near && eyes is FgEyes.Open or FgEyes.Wide or FgEyes.Half or FgEyes.Angry)
            PaintOver(c, new Mask().Ellipse(at, 2.8, 2.9), 'K', (_, _) => 'W');
        switch (eyes)
        {
            case FgEyes.Open:
                if (near) c.Stamp(x - 1, y - 2, ".KK.", "KKWK", "KKKK", "KKKK", ".KK."); else c.Stamp(x - 1, y - 1, "KK", "KK", "KK");
                break;
            case FgEyes.Wide:
                if (near) c.Stamp(x - 1, y - 2, ".KK.", "KWKK", "KKKK", ".KK."); else c.Stamp(x, y - 1, "KK", "KK");
                break;
            case FgEyes.Half:
            case FgEyes.Angry:
                // a heavy lid covers the top of the eye; the angry one slants down toward the nose
                var r = near ? 4 : 2;
                for (var i = -r; i <= r; i++)
                {
                    var edge = y - 1 + (eyes == FgEyes.Angry ? (i + r) / 3 : 0);
                    for (var j = y - 5; j <= edge; j++)
                        if (j >= 0 && x + i < 64 && c.P[j, x + i] == 'W') c.P[j, x + i] = Skin;
                    if (x + i < 64 && c.P[edge, x + i] != '.') c.P[edge, x + i] = 'K';
                }
                c.Stamp(x - (near ? 1 : 0), y, near ? ["KKWK", "KKKK", ".KK."] : ["KK", "KK"]);
                break;
            case FgEyes.Closed: c.Stamp(x - 2, y, near ? ["K...K", ".KKK."] : [".K.K", "..K."]); break;
            case FgEyes.Happy: c.Stamp(x - 2, y - 1, near ? [".KKK.", "K...K"] : ["..K.", ".K.K"]); break;
            case FgEyes.Squeeze: c.Stamp(x - 1, y - 2, near ? ["KK..", "..KK", "KK.."] : ["K.", ".K", "K."]); break;
        }
    }

    // ---- other views -------------------------------------------------------------

    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
        {
            PaintOver(c, new Mask().Ellipse(P(32 + sx * 12, 53), 6, 6.5), 'K', (_, _) => Skin);
            PaintOver(c, new Mask().Capsule(P(32 + sx * 12, 58), P(32 + sx * 17, 60.5), 2, 1.6), 'K', (_, _) => Skin);
        }
        var h = P(32 + look, 44);
        var body = new Mask().Ellipse(P(32, 49), 13, 10).Ellipse(h, 13.5, 10)
            .Ellipse(h + P(-7.5, -8), 6.2, 6.2).Ellipse(h + P(7.5, -8), 6.2, 6.2);
        PaintOver(c, body, 'K', (x, y) => In(x, y, P(32 + look * 0.5, 55), 9, 6.5) ? 'C' : Skin);
        foreach (var sx in new[] { -1, 1 })
        {
            var e = h + P(sx * 7.5, -8);
            PaintOver(c, new Mask().Ellipse(e, 4.3, 4.3), 'K', (_, _) => 'W');
            c.Stamp((int)e.X - 2, (int)e.Y - 2, ".KK.", "KKWK", "KKKK", ".KK.");
        }
        Curve(c, h + P(-9, 0), h + P(0, 7.5), h + P(9, 0));
        c.Set((int)h.X - 2, 42, 'K'); c.Set((int)h.X + 2, 42, 'K');
        c.Stamp((int)h.X - 11, 47, "PPP"); c.Stamp((int)h.X + 8, 47, "PPP");
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Capsule(P(32 + sx * 6, 53), P(32 + sx * 6.5, 60), 2.4, 1.8).Ellipse(P(32 + sx * 7, 60.3), 3.2, 1.7), Shade, (_, _) => Skin);
    });

    // ---- strips ------------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new F
            {
                Throat = i is 1 or 3 ? 0.18 : i == 2 ? 0.3 : 0,
                Puff = i is 5 or 6 ? 0.4 : 0,
                Face = new Face(i == 6 ? FgEyes.Closed : FgEyes.Open),
            });
    }

    private static IEnumerable<Canvas> Hop(double height, FgEyes eyes, double open = 0)
    {
        var f = new Face(eyes, open);
        yield return Stand(new F { Low = 2, Face = f });
        yield return Stand(new F { Dy = -height * 0.45, Tilt = 20, Leg = 0.65, ArmLift = 5, ArmX = 2, Face = f });
        yield return Stand(new F { Dy = -height, Tilt = 9, Leg = 1, ArmLift = 7, ArmX = 4, Face = f });
        yield return Stand(new F { Dy = -height * 0.85, Tilt = -7, Leg = 0.75, ArmLift = 2, ArmX = 6, Face = f });
        yield return Stand(new F { Dy = -1, Tilt = -11, Leg = 0.35, ArmX = 3, Face = f });
        yield return Stand(new F { Low = 1.2, Face = f });
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // ribbit, ribbit: the throat balloons, the mouth opens
                for (var i = 0; i < 6; i++)
                {
                    double[] t = [0.2, 0.75, 1, 0.3, 0.9, 0.2];
                    yield return Stand(new F
                    {
                        Throat = t[i], Tilt = 8 * t[i], Dy = 0,
                        Face = new Face(i is 0 or 5 ? FgEyes.Open : FgEyes.Happy, i == 3 ? 0.5 : 0),
                    });
                }
                break;
            case "excited":
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(up
                        ? new F { Dy = -9, Tilt = 10, Leg = 0.85, ArmLift = 8, ArmX = 3, Face = new Face(FgEyes.Happy, 0.8) }
                        : new F { Low = 1.5, Throat = i == 3 ? 1 : 0.7, Face = new Face(FgEyes.Wide) });
                }
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new F
                    {
                        Low = 2, Tilt = -7, HY = i is 1 or 2 ? 2 : 1,
                        Face = new Face(i == 3 ? FgEyes.Closed : FgEyes.Half, 0, false),
                    });
                break;
            case "sleepy":
            {
                (double Y, FgEyes E)[] nod = [(0, FgEyes.Half), (1.5, FgEyes.Half), (3, FgEyes.Closed), (1, FgEyes.Half)];
                foreach (var (y, eyes) in nod)
                    yield return Stand(new F { Low = 1 + y * 0.5, HY = y, Tilt = -y * 2, Face = new Face(eyes) });
                break;
            }
            case "grumpy": // puffed right up, lids low
                for (var i = 0; i < 4; i++)
                    yield return Stand(new F
                    {
                        Puff = 1.2 + (i is 1 or 2 ? 1 : 0), Throat = i is 1 or 2 ? 0.5 : 0.25,
                        Face = new Face(FgEyes.Angry, 0, false),
                    });
                break;
            case "scared":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new F
                    {
                        Low = 3, Dx = i % 2 == 0 ? -0.6 : 0.6, Tilt = -4, Face = new Face(FgEyes.Wide, i % 2 == 0 ? 0 : 0.35, false),
                    });
                break;
            case "curious":
                yield return Stand(new F { Tilt = 10 });
                yield return Stand(new F { Tilt = 22, ArmX = -1, Face = new Face(FgEyes.Wide) });
                yield return Stand(new F { Tilt = 24, ArmX = -1, Throat = 0.3, Face = new Face(FgEyes.Wide) });
                yield return Stand(new F { Tilt = 16, Face = new Face(FgEyes.Open) });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new F
                    {
                        Low = 2.5, Tilt = -5, HY = i is 1 or 2 ? 2.8 : 2, Throat = i == 2 ? 0.25 : 0,
                        Face = new Face(i == 3 ? FgEyes.Closed : FgEyes.Half, 0, false),
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    /// <summary>Held up: the body tips upright and the long legs dangle.</summary>
    private static Canvas Hold(double sway, Face face, double kick = 0, double throat = 0) => Stand(new F
    {
        Tilt = 52 + sway * 3, Dx = 3 + sway, Dy = -9, Face = face, Leg = 0.7, Throat = throat,
        Heel = P(20 + sway * 2 + kick * 3, 56 - kick * 2), Toe = P(27 + sway * 2 + kick * 4, 60.5 - kick * 3),
        Hand = P(48 + sway - kick * 2, 48 + kick * 2),
    });

    private static Canvas Climbing(double p)
    {
        var s = Sin(p);
        var c = Stand(new F
        {
            Dy = -4, Dx = 1, Leg = 0.35 + s * 0.35, ArmX = 2 + s * 4, ArmLift = -2 + Math.Max(0, -s) * 3,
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

    private static void Fly(Canvas c, int x, int y, bool up)
    {
        c.Stamp(x - 2, y - (up ? 3 : 1), up ? ["KK.KK", "KSKSK", ".K.K."] : ["KK.KK", "KSKSK"]);
        c.Stamp(x - 1, y, ".K.", "KDK", ".K.");
    }

    // the tongue: a pink line from the mouth to its sticky round tip
    private static void Tongue(Canvas c, V from, V to)
    {
        PaintOver(c, new Mask().Capsule(from, to, 1.2, 0.9).Ellipse(to, 2.4, 2.4), 'K', (_, _) => 'P');
    }

    private static IEnumerable<Canvas> Eat()
    {
        var mouth = P(46, 46.5);
        yield return Stand(new F { Face = new Face(FgEyes.Wide) }, after: c => Fly(c, 58, 30, true));
        yield return Stand(new F { Tilt = 6, Face = new Face(FgEyes.Wide, 0.8) }, after: c => { Tongue(c, mouth + P(0, -1), P(54, 37)); Fly(c, 58, 30, false); });
        yield return Stand(new F { Tilt = 8, Face = new Face(FgEyes.Wide, 1) }, after: c => { Tongue(c, mouth + P(0, -2), P(57, 32)); Fly(c, 57, 30, true); });
        yield return Stand(new F { Tilt = 3, Face = new Face(FgEyes.Open, 0.8) }, after: c => { Tongue(c, mouth, P(53, 42)); Fly(c, 53, 40, false); });
        yield return Stand(new F { Throat = 0.45, Face = new Face(FgEyes.Happy) });
        yield return Stand(new F { Face = new Face(FgEyes.Happy) });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Hop(8, FgEyes.Open),
        "walk_a" => Hop(6, FgEyes.Happy),
        "run_a" => Hop(11, FgEyes.Wide, 0.5),
        "held" => Enumerable.Range(0, 4).Select(i => Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 },
            new Face(i == 3 ? FgEyes.Half : FgEyes.Wide, 0, false))),
        "idle_a" => // the throat puff
        [
            Stand(new F { Throat = 0.35 }),
            Stand(new F { Throat = 0.75, Tilt = 4 }),
            Stand(new F { Throat = 1, Tilt = 7, Face = new Face(FgEyes.Closed) }),
            Stand(new F { Throat = 0.3, Face = new Face(FgEyes.Happy) }),
        ],
        "jump_a" =>
        [
            Stand(new F { Dy = -6, Tilt = 28, Leg = 0.7, ArmLift = 6, ArmX = 1, Face = new Face(FgEyes.Happy) }),
            Stand(new F { Dy = -11, Tilt = 12, Leg = 1, ArmLift = 9, ArmX = 4, Face = new Face(FgEyes.Happy, 0.8) }),
            Stand(new F { Dy = -10, Tilt = -6, Leg = 0.9, ArmLift = 5, ArmX = 6, Face = new Face(FgEyes.Wide) }),
            Stand(new F { Dy = -5, Tilt = -15, Leg = 0.55, ArmLift = 1, ArmX = 4, Face = new Face(FgEyes.Wide) }),
        ],
        "jump_ant" => [Stand(new F { Low = 2 }), Stand(new F { Low = 3.5, Puff = 0.6, Face = new Face(FgEyes.Wide) })],
        "land" => [Stand(new F { Low = 3.5, Puff = 0.8, ArmX = 3, Face = new Face(FgEyes.Closed) }), Stand(new F { Low = 1 })],
        "land_hard" => // belly flop, legs splayed
        [
            Stand(new F { Low = 4.5, Leg = 0.9, ArmX = 8, Puff = 1.2, Face = new Face(FgEyes.Squeeze, 0.6, false) }),
            Stand(new F { Low = 3.5, Leg = 0.5, ArmX = 4, Puff = 0.6, Face = new Face(FgEyes.Squeeze, 0, false) }),
            Stand(new F { Low = 1.2, Face = new Face(FgEyes.Half) }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(new F
        {
            Tilt = 14, ArmX = -1, Throat = i is 1 or 3 ? 0.18 : i == 2 ? 0.3 : 0, Face = new Face(i == 4 ? FgEyes.Closed : FgEyes.Open),
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Stand(new F // a long blink and a soft croon
        {
            Tilt = 16, ArmX = -1, Throat = i is 2 ? 0.45 : i is 3 ? 0.7 : i is 4 ? 0.35 : 0,
            Face = new Face(i is 0 ? FgEyes.Open : i is 5 ? FgEyes.Happy : FgEyes.Closed),
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Stand(new F
        {
            Low = 2.5, Puff = i is 2 or 3 or 4 ? 0.7 : 0, Face = new Face(FgEyes.Closed),
        }, after: c => Zzz(c, 55, 26, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(new F // flat out, throat slowly filling
        {
            Low = 4, HY = 1.5, Tilt = -4, Throat = i is 1 or 5 ? 0.2 : i is 2 or 4 ? 0.4 : i == 3 ? 0.6 : 0, ArmX = 4,
            Face = new Face(FgEyes.Closed),
        }, after: c => Zzz(c, 55, 28, i / 5.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Hold(i % 2 == 0 ? -1 : 1,
            new Face(i % 2 == 0 ? FgEyes.Squeeze : FgEyes.Angry, 0.8, false), i % 2 == 0 ? 1.4 : -1)),
        "fidget_look" =>
        [
            Stand(new F()), Stand(new F { Tilt = 10 }),
            Stand(new F { Tilt = 20, Face = new Face(FgEyes.Wide) }),
            Stand(new F { Tilt = 20, Face = new Face(FgEyes.Half) }),
            Stand(new F { Tilt = -8, HY = 1, Face = new Face(FgEyes.Wide) }), Stand(new F { Face = new Face(FgEyes.Happy) }),
        ],
        "fidget_yawn" =>
        [
            Stand(new F { Face = new Face(FgEyes.Half) }),
            Stand(new F { Tilt = 6, Face = new Face(FgEyes.Closed, 0.35) }),
            Stand(new F { Tilt = 12, Face = new Face(FgEyes.Squeeze, 0.8) }),
            Stand(new F { Tilt = 14, Puff = 0.8, Face = new Face(FgEyes.Squeeze, 1) }),
            Stand(new F { Tilt = 4, Face = new Face(FgEyes.Closed) }),
            Stand(new F { Face = new Face(FgEyes.Half) }),
        ],
        "fidget_stretch" => // one long stretch of the hind legs
        [
            Stand(new F { Leg = 0.15, Face = new Face(FgEyes.Half) }),
            Stand(new F { Leg = 0.55, Tilt = -6, ArmX = 2, Face = new Face(FgEyes.Closed) }),
            Stand(new F { Leg = 1, Tilt = -11, ArmX = 3, Dy = -1, Face = new Face(FgEyes.Squeeze, 0.5) }),
            Stand(new F { Leg = 1, Tilt = -12, ArmX = 4, Dy = -1, Face = new Face(FgEyes.Squeeze) }),
            Stand(new F { Leg = 0.4, Tilt = -4, Face = new Face(FgEyes.Happy) }),
            Stand(new F { Face = new Face(FgEyes.Happy) }),
        ],
        "grabbed" => [Hold(0, new Face(FgEyes.Wide, 1, false), 1.5), Hold(0.5, new Face(FgEyes.Wide, 0, false), -0.5, 0.5)],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Hold(s, new Face(i == 3 ? FgEyes.Closed : FgEyes.Half, 0, false), s * 0.4)),
        "thrown" =>
        [
            Stand(new F { Dy = -9, Tilt = 30, Leg = 1, ArmLift = 14, ArmX = 2, Face = new Face(FgEyes.Wide, 1, false) }),
            Stand(new F { Dy = -10, Tilt = 8, Leg = 0.6, ArmLift = 8, ArmX = 8, Face = new Face(FgEyes.Squeeze, 0.6, false) }),
            Stand(new F { Dy = -9, Tilt = -20, Leg = 1, ArmLift = 3, ArmX = 6, Face = new Face(FgEyes.Wide, 1, false) }),
            Stand(new F { Dy = -10, Tilt = 5, Leg = 0.4, ArmLift = 12, ArmX = 6, Face = new Face(FgEyes.Squeeze, 0.8, false) }),
        ],
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown frog animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the ribbit.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
