// Little tortoise-style turtle (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union,
// binary alpha, palette chars). Side view facing RIGHT (facesLeft = false). A high brown shell with honey-coloured
// scutes and a cream rim, a big round green head on a stretchy neck, four stumpy legs and a tiny tail.
// Same 32 strip names, fps and loop flags as the v3 cat; species substitutes: a very slow, level plod (walk), the long
// head stretch (idle_happy, idle_excited, fidget_stretch), hiding in the shell with only its eyes peeking out when
// scared or thrown (idle_scared, thrown, land_hard), dozing inside the shell (sleep_a) or with its chin on the ground
// (sleep_b), munching a strawberry (eat) and plodding straight up the wall (climb).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum TuEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }
internal enum TuBrow { None, Angry, Sad }

public static class TurtleArt
{
    public const string PackDir = "assets/builtin-pack-turtle";
    public const string DisplayName = "Turtle";

    /// <summary>The 32 strips, in the cat's order.</summary>
    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

    private sealed record Face(TuEyes Eyes = TuEyes.Open, bool Open = false, TuBrow Brow = TuBrow.None, bool Blush = true);

    /// <summary>A foot: where it stands (x) and how far it is lifted; At overrides both with an absolute point.</summary>
    private sealed record Foot(double X, double Lift = 0, V? At = null);

    private sealed record T
    {
        public double Dx, Dy, Tilt, Low;
        public V Head = P(49.5, 40);          // head centre before Dx/Dy
        public Face Face = new();
        public bool Hide;                     // head, legs and tail drawn in; the eyes peek from the opening
        public bool Asleep;                   // with Hide: the eyes in the opening are shut
        public bool Sit;                      // shell on the ground, feet poking out
        public Foot NF = new(39.5), NB = new(17), FF = new(34), FB = new(22.5);
    }

    private const double HeadRx = 7.6, HeadRy = 7.0;
    private static readonly V Pivot = P(27, 51);

    private static V Turn(V v, double deg)
    {
        double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
        return P(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    private static Mask Where(Func<double, double, bool> inside)
    {
        var m = new Mask();
        for (var y = 0; y < Mask.N; y++)
            for (var x = 0; x < Mask.N; x++)
                m.M[y, x] = inside(x + 0.5, y + 0.5);
        return m;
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

    // ---- shell ---------------------------------------------------------------

    // shell coordinates: origin at the middle of the rim, v negative = up
    private static readonly (double U, double V)[] Scutes = [(-9, -11), (1, -13.5), (10.5, -10), (-15, -3), (-5, -3.5), (5, -3.5), (14, -3)];

    private static bool InShell(double u, double v) =>
        (v <= 0 && u * u / (18.0 * 18) + v * v / (19.0 * 19) <= 1) || (Math.Abs(u) <= 17 && v > 0 && v <= 3.4 - u * u / 260);

    private static char ShellColour(double u, double v)
    {
        if (v > -0.6) return v > 0.4 && Math.Abs(((u + 40) % 6) - 3) < 0.55 ? 'g' : v < 0.4 ? 'D' : 'C'; // the marginal rim
        var best = double.MaxValue; var second = double.MaxValue; var k = 0;
        for (var i = 0; i < Scutes.Length; i++)
        {
            var d = Math.Sqrt((u - Scutes[i].U) * (u - Scutes[i].U) + (v - Scutes[i].V) * (v - Scutes[i].V));
            if (d < best) { second = best; best = d; k = i; }
            else if (d < second) second = d;
        }
        if (second - best < 1.1) return 'D';
        var du = u - Scutes[k].U; var dv = v - Scutes[k].V;
        if (du * du / 7.5 + dv * dv / 4.5 <= 1) return du + dv < -1.6 ? 'G' : 'g';
        return 'B';
    }

    // ---- rig -----------------------------------------------------------------

    private static Canvas Stand(T g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var low = g.Low + (g.Sit ? 5 : 0);
        var shift = P(g.Dx, g.Dy + low);
        V At(V p) => Pivot + Turn(p - Pivot, -g.Tilt) + shift;
        V Local(double x, double y) => Pivot + Turn(P(x, y) - shift - Pivot, g.Tilt);

        void Leg(Foot f, V hip, bool far)
        {
            var h = At(hip);
            var foot = f.At ?? (g.Sit ? P(f.X + g.Dx + (f.X > 27 ? 3.5 : -3.5), 58.8 + g.Dy) : P(f.X + g.Dx, 58.6 + g.Dy - f.Lift));
            var m = new Mask().Capsule(h, foot, 3.4, 3.1);
            Over(c, m, 'D', (x, y) => far ? 'v' : y > foot.Y + 1.2 && x > foot.X + 0.4 && ((int)x & 1) == 0 ? 'C' : 'V');
        }

        if (!g.Hide)
        {
            var root = At(P(12, 49));
            c.Paint(new Mask().Capsule(root, At(P(6, 52.5)), 2.6, 0.8), (_, _) => 'V');
            Leg(g.FB, P(21, 50), true);
            Leg(g.FF, P(34, 50), true);
            Leg(g.NB, P(16, 50), false);
            Leg(g.NF, P(37, 50), false);
        }

        var shell = Where((x, y) => { var l = Local(x, y); return InShell(l.X - 27, l.Y - 50); });
        Over(c, shell, 'D', (x, y) => { var l = Local(x, y); return ShellColour(l.X - 27, l.Y - 50); });

        if (g.Hide)
        {
            // an arched opening in the front of the shell, above the rim
            var hole = At(P(37.5, 46.5));
            var arch = Where((x, y) => { var l = Local(x, y); return l.Y < 49.6 && In(l.X, l.Y, P(37.5, 49), 7.2, 6.4); });
            for (var y = 0; y < Mask.N; y++) for (var x = 0; x < Mask.N; x++) arch.M[y, x] &= shell.M[y, x];
            Over(c, arch, 'K', (_, _) => 'D');
            int ex = (int)Math.Round(hole.X) - 2, ey = (int)Math.Round(hole.Y) - 1;
            if (g.Asleep) { c.Stamp(ex - 1, ey + 1, "YY"); c.Stamp(ex + 3, ey + 1, "YY"); }
            else if (g.Face.Eyes == TuEyes.Squeeze) { c.Stamp(ex - 1, ey, "W.", ".W", "W."); c.Stamp(ex + 3, ey, ".W", "W.", ".W"); }
            else { c.Stamp(ex - 1, ey, "WW", "WK"); c.Stamp(ex + 3, ey, "WW", "WK"); }
        }
        else
        {
            var head = P(Math.Min(g.Head.X + g.Dx, 54), g.Head.Y + g.Dy); // the stretch stays inside the frame
            var nb = At(P(40, 49));
            var mid = V.Lerp(nb, head, 0.55) + P(0.5, 1);
            var mH = new Mask().Ellipse(head, HeadRx, HeadRy);
            var all = new Mask().Capsule(nb, mid, 4.3, 3.7).Capsule(mid, head, 3.7, 4.2).Ellipse(head, HeadRx, HeadRy);
            Over(c, all, 'K', (x, y) => !mH.M[(int)y, (int)x] && y > V.Lerp(nb, head, 0.5).Y + 1.5 ? 'v' : 'V');
            Features(c, head, g.Face);
        }
        after?.Invoke(c);
    });

    private static void Features(Canvas c, V head, Face f)
    {
        int ex = (int)Math.Round(head.X + 0.4), ey = (int)Math.Round(head.Y - 2.6);
        switch (f.Eyes)
        {
            case TuEyes.Open: c.Stamp(ex, ey - 1, ".KK.", "KWWK", "KKWK", "KKKK", ".KK."); break;
            case TuEyes.Wide: c.Stamp(ex, ey - 2, ".KK.", "KWWK", "KWKK", "KKKK", "KKKK", ".KK."); break;
            case TuEyes.Half: c.Stamp(ex, ey + 1, "KKKK", "KKWK", ".KK."); break;
            case TuEyes.Angry: c.Stamp(ex, ey, "KK..", "KKKK", "KKWK", ".KK."); break;
            case TuEyes.Closed: c.Stamp(ex, ey + 2, "K..K", ".KK."); break;
            case TuEyes.Happy: c.Stamp(ex, ey, ".KK.", "K..K"); break;
            case TuEyes.Squeeze: c.Stamp(ex, ey, "KK..", "..KK", "KK.."); break;
        }
        if (f.Brow == TuBrow.Angry) c.Stamp(ex - 1, ey - 3, "K...", ".KK.");
        if (f.Brow == TuBrow.Sad) c.Stamp(ex - 1, ey - 3, "..KK", "KK..");
        if (f.Blush) c.Stamp(ex - 2, ey + 5, "PP");
        int mx = (int)Math.Round(head.X + 1.5), my = (int)Math.Round(head.Y + 3.2);
        if (f.Open) c.Stamp(mx, my - 1, "KKKKKK", "KppppK", ".KKKK.");
        else c.Stamp(mx, my - 1, "K.....", ".KKKKK");
        c.Ink((int)Math.Round(head.X + 5.4), (int)Math.Round(head.Y - 0.5), 'v'); // nostril
    }

    // ---- other views -----------------------------------------------------------

    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
            c.Paint(new Mask().Capsule(P(32 + sx * 11, 50), P(32 + sx * 12, 58.6), 3.6, 3.2), (_, y) => y > 60 ? 'C' : 'V');
        var shell = Where((x, y) => InShell((x - 32) * 0.98, y - 50));
        Over(c, shell, 'D', (x, y) => ShellColour(x - 32, y - 50));
        var head = new Mask().Ellipse(P(32 + look, 43), 9, 8.2);
        var neck = new Mask().Capsule(P(32, 52), P(32 + look, 45), 5, 5);
        for (var y = 0; y < Mask.N; y++) for (var x = 0; x < Mask.N; x++) neck.M[y, x] |= head.M[y, x];
        Over(c, neck, 'K', (_, _) => 'V');
        var bx = 32 + look;
        foreach (var ex in new[] { bx - 6, bx + 2 }) c.Stamp(ex, 39, ".KK.", "KWWK", "KKWK", "KKKK", ".KK.");
        c.Stamp(bx - 8, 45, "PP"); c.Stamp(bx + 6, 45, "PP");
        c.Stamp(bx - 3, 46, "K....K", ".KKKK.");
        c.Set(bx - 1, 44, 'v'); c.Set(bx + 1, 44, 'v');
    });

    private static void Berry(Canvas c, int bites)
    {
        if (bites >= 3) return;
        string[] berry = bites switch
        {
            0 => ["..KWK..", ".KCKCK.", "KRRRRRK", "KRCRRRK", "KRRRCrK", ".KRRrK.", "..KKK.."],
            1 => ["....WK.", "...KCK.", "..KRRRK", "..KPRRK", ".KPRCrK", ".KRRrK.", "..KKK.."],
            _ => [".......", ".......", "....KK.", "...KRRK", "..KPRrK", "..KRrK.", "...KK.."],
        };
        c.Stamp(54, 56, berry);
    }

    // ---- strips --------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new T
            {
                Head = P(49.5, 40 + (i is 3 or 4 ? 0.8 : 0)),
                Face = new Face(i == 6 ? TuEyes.Closed : i is 5 or 7 ? TuEyes.Half : TuEyes.Open),
            });
    }

    /// <summary>The plod: short steps, one diagonal pair at a time, the shell stays level.</summary>
    private static IEnumerable<Canvas> Walk(double half, double lift, Func<int, Face> face, double headX = 0, double headY = 0)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            Foot F(double phase, double home) { var s = Step(phase, home, 0, half, lift); return new Foot(s.X, -s.Y); }
            yield return Stand(new T
            {
                Face = face(i), Dy = -Math.Abs(Sin(p)) * 0.5,
                Head = P(49.5 + headX + Sin(p) * 0.8, 40 + headY),
                NF = F(p, 39.5), NB = F(p - 0.5, 17), FF = F(p - 0.5, 34), FB = F(p, 22.5),
            });
        }
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // the long head stretch up, with a happy chirp
                for (var i = 0; i < 6; i++)
                {
                    var up = i switch { 0 => 0.0, 1 => 0.5, 5 => 0.5, _ => 1 };
                    yield return Stand(new T
                    {
                        Head = P(49.5 + up * 2 + (i == 3 ? 1 : 0), 40 - up * 17),
                        Face = new Face(i is 0 or 5 ? TuEyes.Open : TuEyes.Happy, i is 2 or 4),
                    });
                }
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new T
                    {
                        Head = P(48.5, 49 + (i is 1 or 2 ? 1 : 0)), Low = 1,
                        Face = new Face(i == 3 ? TuEyes.Closed : TuEyes.Half, false, TuBrow.Sad, false),
                    });
                break;
            case "sleepy":
            {
                (double Y, TuEyes E)[] nod = [(41, TuEyes.Half), (44, TuEyes.Half), (49, TuEyes.Closed), (44, TuEyes.Half)];
                foreach (var (y, eyes) in nod)
                    yield return Stand(new T { Head = P(48.5, y), Face = new Face(eyes) });
                break;
            }
            case "excited": // neck stretched high, stamping the front feet
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(new T
                    {
                        Head = P(50 + (up ? 0 : 1.5), up ? 24 : 27), Face = new Face(up ? TuEyes.Wide : TuEyes.Happy, true),
                        NF = new Foot(41, up ? 4 : 0), FF = new Foot(34, up ? 0 : 3), Tilt = up ? 4 : 0,
                    });
                }
                break;
            case "grumpy": // head low and forward, frowning, half drawn in
                for (var i = 0; i < 4; i++)
                    yield return Stand(new T
                    {
                        Head = P(i is 1 or 2 ? 50 : 47, 45), Low = 0.5,
                        Face = new Face(TuEyes.Angry, i == 2, TuBrow.Angry, false),
                    });
                break;
            case "scared": // into the shell, trembling; the eyes peek out
                for (var i = 0; i < 4; i++)
                    yield return Stand(new T
                    {
                        Hide = true, Low = 6, Dx = i % 2 == 0 ? -0.7 : 0.7,
                        Face = new Face(i == 2 ? TuEyes.Squeeze : TuEyes.Wide),
                    });
                break;
            case "curious": // the neck reaches out and up
                yield return Stand(new T { Head = P(51, 34) });
                yield return Stand(new T { Head = P(54, 30), Face = new Face(TuEyes.Wide) });
                yield return Stand(new T { Head = P(55, 34), Face = new Face(TuEyes.Wide, true) });
                yield return Stand(new T { Head = P(51, 35) });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new T
                    {
                        Sit = true, Head = P(49, 52 + (i is 1 or 2 ? 0.8 : 0)),
                        Face = new Face(i == 3 ? TuEyes.Closed : TuEyes.Half, false, TuBrow.Sad, false),
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    private static Canvas Air(double dy, double tilt, Face face, double tuck, V head) => Stand(new T
    {
        Dy = dy, Tilt = tilt, Face = face, Head = head,
        NF = new Foot(0, 0, P(41 + tuck * 2, 58 + dy - tuck * 3)), NB = new Foot(0, 0, P(14 - tuck, 58 + dy - tuck * 3)),
        FF = new Foot(0, 0, P(37 + tuck, 56 + dy - tuck * 3)), FB = new Foot(0, 0, P(21 - tuck, 56 + dy - tuck * 3)),
    });

    private static IEnumerable<Canvas> Thrown()
    {
        // all drawn in: a flying shell rocking through the air
        var f = new Face(TuEyes.Wide);
        yield return Stand(new T { Hide = true, Dy = -9, Tilt = 22, Face = f });
        yield return Stand(new T { Hide = true, Dy = -11, Face = f with { Eyes = TuEyes.Squeeze } });
        yield return Stand(new T { Hide = true, Dy = -9, Tilt = -22, Face = f });
        yield return Stand(new T { Hide = true, Dy = -11, Face = f with { Eyes = TuEyes.Squeeze } });
    }

    /// <summary>Held up: the shell tips nose-up and the head and feet dangle.</summary>
    private static Canvas Hold(double sway, Face face, double kick = 0, V? head = null) => Stand(new T
    {
        Tilt = 24 + sway * 4, Dx = sway - 1, Dy = -5, Face = face, Head = (head ?? P(49, 29)) + P(sway, 0),
        NF = new Foot(0, 0, P(42 + sway + kick * 3, 50 - kick * 2)), FF = new Foot(0, 0, P(38 + sway - kick * 3, 52 + kick * 2)),
        NB = new Foot(0, 0, P(16 + sway - kick * 3, 58 - kick)), FB = new Foot(0, 0, P(23 + sway + kick * 3, 58 + kick)),
    });

    private static Canvas Climbing(int i)
    {
        var p = i / 6.0;
        Foot F(double phase, double home) { var s = Step(phase, home, 0, 3.5, 3); return new Foot(s.X, -s.Y); }
        var c = Stand(new T { Head = P(48.5 + Sin(p), 41), NF = F(p, 39.5), NB = F(p - 0.5, 17), FF = F(p - 0.5, 34), FB = F(p, 22.5) });
        c.Rotate(3); // head up, feet flat on the wall to the right
        return c;
    }

    private static IEnumerable<Canvas> Eat()
    {
        V bite = P(49, 52.5);
        yield return Stand(new T { Head = P(48, 40), Face = new Face(TuEyes.Wide) }, after: c => Berry(c, 0));
        yield return Stand(new T { Head = bite, Face = new Face(TuEyes.Closed, true) }, after: c => Berry(c, 0));
        yield return Stand(new T { Head = P(48, 43), Face = new Face(TuEyes.Happy, true) }, after: c => Berry(c, 1));
        yield return Stand(new T { Head = bite, Face = new Face(TuEyes.Closed, true) }, after: c => Berry(c, 1));
        yield return Stand(new T { Head = P(48, 43), Face = new Face(TuEyes.Happy) }, after: c => Berry(c, 2));
        yield return Stand(new T { Head = P(49.5, 39), Face = new Face(TuEyes.Happy, true) });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(2.5, 2, _ => new Face()),
        "walk_a" => Walk(2.5, 2.5, i => new Face(i is 2 or 3 ? TuEyes.Happy : TuEyes.Open), 2, -7),
        "run_a" => Walk(4, 3, i => new Face(TuEyes.Open, i % 3 == 0, TuBrow.Angry), 4, 3), // its best sprint: neck out
        "held" => Enumerable.Range(0, 4).Select(i => Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 },
            new Face(i == 3 ? TuEyes.Half : TuEyes.Wide, false, TuBrow.Sad, false))),
        "idle_a" => // peekaboo: pulls its head into the shell and pops it out again
        [
            Stand(new T { Head = P(45, 44), Face = new Face(TuEyes.Half) }),
            Stand(new T { Hide = true, Low = 5 }),
            Stand(new T { Head = P(46, 43), Face = new Face(TuEyes.Wide) }),
            Stand(new T { Head = P(51, 36), Face = new Face(TuEyes.Happy, true) }),
        ],
        "jump_a" =>
        [
            Air(-6, 14, new Face(TuEyes.Wide, true), 0.4, P(50, 30)),
            Air(-10, 6, new Face(TuEyes.Happy, true), 1, P(52, 27)),
            Air(-9, 0, new Face(TuEyes.Open), 0.8, P(52, 30)),
            Air(-5, -10, new Face(TuEyes.Wide), 0.1, P(50, 36)),
        ],
        "jump_ant" => [Stand(new T { Low = 2, Head = P(48, 44) }), Stand(new T { Low = 4, Head = P(47, 47), Face = new Face(TuEyes.Wide) })],
        "land" => [Stand(new T { Low = 4, Head = P(48, 48), Face = new Face(TuEyes.Closed) }), Stand(new T { Low = 1.5, Head = P(49, 42) })],
        "land_hard" =>
        [
            Stand(new T { Hide = true, Low = 6, Face = new Face(TuEyes.Squeeze) }),
            Stand(new T { Hide = true, Low = 6, Dx = 1 }),
            Stand(new T { Sit = true, Head = P(47, 47), Face = new Face(TuEyes.Half) }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(new T
        {
            Sit = true, Head = P(49.5, 43 + (i is 2 or 3 ? 0.8 : 0)), Face = new Face(i == 4 ? TuEyes.Closed : TuEyes.Open),
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Stand(new T // sunbathing with the chin up
        {
            Sit = true, Head = P(i is 0 or 5 ? 49.5 : 51, i is 0 or 5 ? 42 : 31 - (i is 2 or 3 ? 1 : 0)),
            Face = new Face(i == 0 ? TuEyes.Open : i == 5 ? TuEyes.Happy : TuEyes.Closed),
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Stand(new T
        {
            Hide = true, Asleep = true, Low = 6, Dy = i is 2 or 3 or 4 ? -0.6 : 0,
        }, after: c => Zzz(c, 49, 32, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(new T // chin on the ground
        {
            Sit = true, Head = P(49.5, 55 - (i is 2 or 3 or 4 ? 0.7 : 0)), Face = new Face(TuEyes.Closed),
        }, after: c => Zzz(c, 50, 34, i / 5.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Hold(i % 2 == 0 ? -1 : 1,
            new Face(i % 2 == 0 ? TuEyes.Squeeze : TuEyes.Wide, true, TuBrow.Angry, false), i % 2 == 0 ? 1 : -1)),
        "fidget_look" =>
        [
            Stand(new T()), Stand(new T { Head = P(52, 35) }),
            Stand(new T { Head = P(54.5, 34), Face = new Face(TuEyes.Wide) }),
            Stand(new T { Head = P(47, 31) }),
            Stand(new T { Head = P(50, 28), Face = new Face(TuEyes.Wide) }), Stand(new T { Face = new Face(TuEyes.Happy) }),
        ],
        "fidget_yawn" =>
        [
            Stand(new T { Face = new Face(TuEyes.Half) }),
            Stand(new T { Head = P(49.5, 36), Face = new Face(TuEyes.Closed, true) }),
            Stand(new T { Head = P(49, 32), Face = new Face(TuEyes.Squeeze, true) }),
            Stand(new T { Head = P(49, 31), Face = new Face(TuEyes.Squeeze, true) }),
            Stand(new T { Head = P(49.5, 38), Face = new Face(TuEyes.Closed) }),
            Stand(new T { Face = new Face(TuEyes.Half) }),
        ],
        "fidget_stretch" => // the whole neck, then a back leg
        [
            Stand(new T { Head = P(50, 37), Face = new Face(TuEyes.Half) }),
            Stand(new T { Head = P(52, 30), Face = new Face(TuEyes.Closed) }),
            Stand(new T { Head = P(54, 23), Face = new Face(TuEyes.Squeeze) }),
            Stand(new T { Head = P(54, 22), Face = new Face(TuEyes.Squeeze, true), NB = new Foot(0, 0, P(7, 56)) }),
            Stand(new T { Head = P(52, 30), Face = new Face(TuEyes.Happy), NB = new Foot(0, 0, P(9, 57)) }),
            Stand(new T { Face = new Face(TuEyes.Happy) }),
        ],
        "grabbed" => [Hold(0, new Face(TuEyes.Wide, true, TuBrow.Sad, false), 1, P(47, 33)),
            Hold(0.5, new Face(TuEyes.Squeeze, false, TuBrow.Sad, false), -1, P(45, 37))],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Hold(s,
            new Face(i == 3 ? TuEyes.Closed : TuEyes.Half, false, TuBrow.Sad, false), 0, P(49, 33))),
        "thrown" => Thrown(),
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(Climbing),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown turtle animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the head stretch.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
