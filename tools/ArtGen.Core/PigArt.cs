// Chubby pink pig (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union, binary alpha,
// palette chars). Side view facing RIGHT (facesLeft = false). A barrel body, a curly tail, a big head with a flat disc
// snout, floppy triangle ears and four short legs with dark trotters.
// Same 32 strip names, fps and loop flags as the v3 cat; signature moves: snuffling with the snout to the ground
// (idle_a), the mud roll with all four trotters in the air (idle_happy) and greedy munching in a pile of apples (eat).
// Legs are always painted before the body and the head, so a stride can never cross the face.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

public static class PigArt
{
    public const string PackDir = "assets/builtin-pack-pig";
    public const string DisplayName = "Pig";

    /// <summary>The 32 strips, in the cat's order.</summary>
    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

    /// <summary>Rotates a vector clockwise on screen by <paramref name="deg"/>.</summary>
    private static V Turn(V v, double deg)
    {
        double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
        return P(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    /// <summary>Paints a shape over the art: dark outline against empty space, <paramref name="inner"/> over the pig.</summary>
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

    // ---- the side-view rig -------------------------------------------------

    private enum Legs { Stand, Tucked, Hang, Up, Free }

    private sealed record G
    {
        public double Dx, Dy, Tilt, Low;             // Tilt: nose up, degrees; Low: body crouched toward the ground
        public V Head;                               // head offset from its rest place
        public double Nod;                           // head angle, positive = snout down
        public V Snout;                              // snout twitch
        public double Ear, Tail, Mouth, Puff;        // Ear: positive = flopped back
        public GsEyes Eyes = GsEyes.Open;
        public GsBrow Brow = GsBrow.None;
        public Legs Pose = Legs.Stand;
        public V NF = P(37, 0), FF = P(31, 0), NB = P(15, 0), FB = P(22, 0); // Stand: (x, lift); Free: absolute feet
        public double Kick;                          // Hang / Up: leg swing
        public bool Mud;                             // caked with mud
    }

    private const double FootY = 58.6, LegR = 2.8;

    private static Canvas Pose(G g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var pv = P(27, 43);
        var low = g.Low + (g.Pose == Legs.Tucked ? 6.5 : 0) + (g.Pose == Legs.Up ? 5.5 : 0);
        V T(V p) => pv + Turn(p + P(0, low) - pv, -g.Tilt) + P(g.Dx, g.Dy);

        var h = P(42.5, 34) + g.Head;
        V H(double x, double y) => T(h + Turn(P(x, y), g.Nod));

        var hips = new[] { P(31, 46), P(22, 47), P(37, 46), P(15, 46) }; // far front, far back, near front, near back
        var feet = new[] { g.FF, g.FB, g.NF, g.NB };
        void DrawLeg(int i, bool far)
        {
            var hip = T(hips[i]);
            V foot;
            switch (g.Pose)
            {
                case Legs.Stand: foot = P(feet[i].X + g.Dx, FootY + g.Dy - feet[i].Y); break;
                case Legs.Free: foot = feet[i]; break;
                case Legs.Tucked: // lying down: just the trotters poking out forward
                    if (far) return;
                    foot = P(hips[i].X + 6.5 + g.Dx, FootY + 0.2);
                    hip = foot - P(5, 1.2);
                    break;
                case Legs.Hang: foot = hip + P((i % 2 == 0 ? 1.5 : -1) + g.Kick * (i < 2 ? -2 : 2), 11.5 - Math.Abs(g.Kick)); break;
                default: // Up: rolled on its back, trotters kicking at the sky
                    var side = i switch { 0 => 1.0, 2 => 0.2, 1 => -0.4, _ => -1.0 };
                    hip = P(hips[i].X + 4 + g.Dx, 45);
                    foot = hip + P(side * 3 + g.Kick * (i % 2 == 0 ? 3 : -3), -15 - (far ? 0 : 1) + (i % 2 == 0 ? g.Kick : -g.Kick) * 2);
                    break;
            }
            var up = foot - hip;
            var len = Math.Max(1e-9, Math.Sqrt(up.X * up.X + up.Y * up.Y));
            var dir = up * (1 / len);
            var m = new Mask().Capsule(hip, foot, LegR + 0.6, LegR);
            c.Paint(m, (x, y) =>
            {
                var along = (x - foot.X) * dir.X + (y - foot.Y) * dir.Y; // past -1 is the trotter
                return along > -0.6 ? 'D' : far ? 'p' : 'P';
            });
        }

        // far side: far ear, far legs, tail
        var farEar = new Mask().Triangle(H(0, -7), H(8.5, -6), H(10.5 - g.Ear * 2, -15 + g.Ear));
        c.Paint(farEar, (_, _) => 'p');
        DrawLeg(0, true);
        DrawLeg(1, true);

        V[] curl = [P(11, 39), P(7, 38.5), P(4.8, 35.5), P(6, 32.6), P(8.8, 33), P(8.6, 35.4), P(6.8, 35.2)];
        var tail = new Mask();
        for (var i = 0; i + 1 < curl.Length; i++)
        {
            V W(int k) => T(curl[k] + P(0, k > 1 ? g.Tail : 0));
            tail.Capsule(W(i), W(i + 1), 0.95, 0.95);
        }
        c.Paint(tail, (_, _) => 'P');

        DrawLeg(2, false);
        DrawLeg(3, false);

        var body = new Mask().Capsule(T(P(20.5, 41)), T(P(30.5, 41.5)), 12.3 + g.Puff, 11.6 + g.Puff);
        c.Paint(body, (x, y) => body.M[Math.Min(63, (int)y + 2), (int)x] ? 'P' : 'p'); // a soft shade along the belly

        var head = new Mask().Ellipse(H(0, 0), 11, 10.6).Capsule(H(2, 2), H(9, 2.5), 7.5, 5);
        Over(c, head, 'p', (_, _) => 'P');

        if (g.Mud)
        {
            var mud = new Mask().Ellipse(T(P(17, 47)), 7, 4.5).Ellipse(T(P(28, 33)), 4, 2.6).Ellipse(T(P(31, 50)), 5, 3)
                .Ellipse(T(P(12, 38)), 3, 2.5).Ellipse(H(-4, 7), 3, 2);
            for (var y = 0; y < 64; y++)
                for (var x = 0; x < 64; x++)
                    if (mud.M[y, x] && c.P[y, x] is 'P' or 'p') c.P[y, x] = 'B';
        }

        // the near ear flops over the forehead
        var ear = new Mask().Triangle(H(-7.5, -6), H(0.5, -10), H(-1.5 - g.Ear * 4, -16.5 + g.Ear * 3))
            .Capsule(H(-4, -8.5), H(-2 - g.Ear * 3.5, -14.5 + g.Ear * 2.5), 2.4, 0.8);
        Over(c, ear, 'K', (x, y) => In(x, y, H(-3.5 - g.Ear, -9.5), 1.8, 1.8) ? 'p' : 'P');

        // the snout: a flat disc with two nostrils
        var sn = H(11.2, 2.5) + g.Snout;
        var disc = new Mask().Ellipse(sn, 3.9, 5.0);
        Over(c, disc, 'K', (x, y) => x < sn.X - 2 ? 'p' : 'P');
        int nx = (int)Math.Round(sn.X), ny = (int)Math.Round(sn.Y);
        foreach (var dy in new[] { -3, 1 })
        {
            c.Ink(nx, ny + dy, 'K'); c.Ink(nx, ny + dy + 1, 'K'); c.Ink(nx + 1, ny + dy, 'p'); c.Ink(nx + 1, ny + dy + 1, 'p');
        }

        Face(c, H(3, -2.5), H(5.5, 7), g);
        after?.Invoke(c);
    });

    private static void Face(Canvas c, V eye, V mouth, G g)
    {
        int ex = (int)Math.Round(eye.X) - 2, ey = (int)Math.Round(eye.Y) - 2;
        switch (g.Eyes)
        {
            case GsEyes.Open: c.Stamp(ex, ey, ".KK.", "KKWK", "KKKK", ".KK."); break;
            case GsEyes.Wide: c.Stamp(ex, ey - 1, ".KK.", "KWWK", "KKWK", "KKKK", ".KK."); break;
            case GsEyes.Half: c.Stamp(ex, ey + 1, "KKKK", "KKKK", ".KK."); break;
            case GsEyes.Angry: c.Stamp(ex, ey + 1, "KKKK", "KKWK", ".KK."); break;
            case GsEyes.Closed: c.Stamp(ex, ey + 2, "K..K", ".KK."); break;
            case GsEyes.Happy: c.Stamp(ex, ey + 1, ".KK.", "K..K"); break;
            case GsEyes.Squeeze: c.Stamp(ex, ey, "KK..", "..KK", "KK.."); break;
        }
        switch (g.Brow)
        {
            case GsBrow.Angry: c.Stamp(ex, ey - 3, "KK...", "..KKK"); break;
            case GsBrow.Sad: c.Stamp(ex - 1, ey - 3, "..KKK", "KK..."); break;
        }
        int mx = (int)Math.Round(mouth.X), my = (int)Math.Round(mouth.Y);
        // blush
        for (var i = -5; i <= -3; i++) { c.Ink(mx + i, my - 3, 'p'); c.Ink(mx + i + 1, my - 2, 'p'); }
        if (g.Mouth > 0.6) c.Stamp(mx - 2, my - 1, "KKKKKK", "KppppK", ".KPPK.", "..KK..");
        else if (g.Mouth > 0.15) c.Stamp(mx - 1, my - 1, "KKKK", "KppK", ".KK.");
        else { c.Stamp(mx - 1, my, "K....", ".KKKK"); }
    }

    // ---- front view (turn) ---------------------------------------------------

    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
            c.Paint(new Mask().Capsule(P(32 + sx * 7, 50), P(32 + sx * 7.5, FootY), 3.6, 3.0), (_, y) => y > 58.5 ? 'D' : 'P');
        c.Paint(new Mask().Ellipse(P(32, 45), 14.5, 11.5), (_, _) => 'P');
        var h = P(32 + look, 32);
        foreach (var sx in new[] { -1, 1 })
        {
            var ear = new Mask().Triangle(h + P(sx * 4, -9), h + P(sx * 12.5, -4), h + P(sx * 15, -14));
            c.Paint(ear, (x, y) => In(x, y, h + P(sx * 11, -8.5), 2, 2) ? 'p' : 'P');
        }
        Over(c, new Mask().Ellipse(h, 13.5, 11.5), 'p', (_, _) => 'P');
        var sn = h + P(look, 4);
        Over(c, new Mask().Ellipse(sn, 6.4, 4.6), 'K', (_, y) => y > sn.Y + 2.5 ? 'p' : 'P');
        int nx = (int)sn.X, ny = (int)sn.Y;
        foreach (var x in new[] { nx - 3, nx + 2 }) c.Stamp(x, ny - 1, "Kp", "Kp", "Kp");
        foreach (var x in new[] { (int)h.X - 9, (int)h.X + 5 }) c.Stamp(x, (int)h.Y - 5, ".KK.", "KKWK", "KKKK", ".KK.");
        c.Stamp(nx - 11, ny, "ppp"); c.Stamp(nx + 8, ny, "ppp");
        c.Stamp(nx - 3, ny + 6, "K....K", ".KKKK.");
    });

    // ---- props ---------------------------------------------------------------

    private static void Puddle(Canvas c, double rx)
    {
        var m = new Mask().Ellipse(P(31, 59.6), rx - 1.5, 3.0);
        PaintSoft(c, m, 'D', (x, y) => y < 58.5 && x % 11 < 3 ? 'C' : 'B');
    }

    private static void Splash(Canvas c, params (int X, int Y)[] at)
    {
        foreach (var (x, y) in at) c.Stamp(x, y, ".KK.", "KBBK", "KBBK", ".KK.");
    }

    private static void Apple(Canvas c, V at)
    {
        c.Paint(new Mask().Ellipse(at, 2.9, 2.7), (x, y) => x < at.X - 0.5 && y < at.Y ? 'W' : y > at.Y + 1.2 ? 'r' : 'R');
        c.Set((int)at.X, (int)at.Y - 4, 'B');
    }

    private static void Sniff(Canvas c, int x, int y, int phase)
    {
        if (phase % 2 == 0) { c.Stamp(x, y, "KK", ".."); c.Stamp(x + 1, y - 3, "K"); }
        else { c.Stamp(x + 1, y - 1, "KK"); c.Stamp(x + 2, y - 4, "K"); }
    }

    // ---- strips --------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Pose(new G
            {
                Puff = i % 4 is 1 or 2 ? 0.4 : 0, Tail = i % 4 == 2 ? -1 : 0, Ear = i == 3 ? 0.35 : 0,
                Snout = P(i is 2 or 3 ? 0.6 : 0, 0),
                Eyes = i == 6 ? GsEyes.Closed : i is 5 or 7 ? GsEyes.Half : GsEyes.Open,
            });
    }

    private static IEnumerable<Canvas> Walk(double half, double lift, Func<int, G> look, double bounce = 1)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            V S(double phase, double home) { var s = Step(phase, home, 0, half, lift); return P(s.X, -s.Y); }
            var bob = Math.Abs(Sin(p));
            var g = look(i);
            yield return Pose(g with
            {
                Dy = g.Dy - bob * bounce, Tail = Sin(p) * 1.2, Ear = g.Ear + Sin(2 * p) * 0.2,
                Head = g.Head + P(0, bob * 0.8),
                NF = S(p, 37), FB = S(p, 21), FF = S(p - 0.5, 31), NB = S(p - 0.5, 15),
            });
        }
    }

    /// <summary>The mud roll: flop into the puddle, over onto the back with trotters kicking, up again caked in mud.</summary>
    private static IEnumerable<Canvas> MudRoll()
    {
        yield return Pose(new G { Pose = Legs.Tucked, Eyes = GsEyes.Happy, Mouth = 0.5 }, after: c => { Puddle(c, 27); Splash(c, (3, 52)); });
        yield return Pose(new G { Pose = Legs.Up, Kick = 1, Eyes = GsEyes.Happy, Mouth = 1, Mud = true, Head = P(0, -1), Nod = -8 },
            after: c => { Puddle(c, 28); Splash(c, (2, 45), (57, 52)); });
        yield return Pose(new G { Pose = Legs.Up, Kick = -0.6, Eyes = GsEyes.Wide, Mouth = 1, Mud = true, Nod = -14, Ear = 0.6 },
            after: c => { Puddle(c, 28); Splash(c, (4, 38), (58, 47)); });
        yield return Pose(new G { Pose = Legs.Up, Kick = 0.4, Eyes = GsEyes.Squeeze, Mouth = 1, Mud = true, Nod = -6, Ear = 0.3, Dx = 1 },
            after: c => { Puddle(c, 28); Splash(c, (2, 50), (56, 54)); });
        yield return Pose(new G { Pose = Legs.Tucked, Eyes = GsEyes.Happy, Mouth = 0.5, Mud = true, Tail = -1 }, after: c => Puddle(c, 27));
        yield return Pose(new G { Pose = Legs.Tucked, Eyes = GsEyes.Closed, Mud = true, Puff = 0.6, Nod = -5 }, after: c => { Puddle(c, 27); Splash(c, (5, 54)); });
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": return MudRoll();
            case "sad":
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Head = P(0, 6 + (i is 1 or 2 ? 1 : 0)), Nod = 18, Ear = 1, Tail = 4, Brow = GsBrow.Sad,
                    Eyes = i == 3 ? GsEyes.Closed : GsEyes.Half,
                }));
            case "sleepy":
                return new (double Y, GsEyes E)[] { (1, GsEyes.Half), (3, GsEyes.Half), (7, GsEyes.Closed), (3.5, GsEyes.Half) }
                    .Select(n => Pose(new G { Head = P(0, n.Y), Nod = n.Y * 2, Ear = 0.4 + n.Y * 0.08, Eyes = n.E, Puff = 0.4 }));
            case "excited": // squealing hops
                return Enumerable.Range(0, 6).Select(i =>
                {
                    var up = i % 2 == 0;
                    return Pose(new G
                    {
                        Dy = up ? -5 : 0, Low = up ? 0 : 1.5, Tilt = up ? 6 : -2, Nod = up ? -14 : -6, Mouth = up ? 1 : 0.5,
                        Eyes = up ? GsEyes.Happy : GsEyes.Wide, Ear = up ? 0.7 : -0.2, Tail = up ? -2 : 1,
                        NF = P(39, up ? 2 : 0), NB = P(13, up ? 2 : 0),
                    });
                });
            case "grumpy": // head down, snorting
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Head = P(i == 2 ? 1 : 0, 6), Nod = 14, Ear = 0.6, Eyes = GsEyes.Angry, Brow = GsBrow.Angry, Tilt = -4,
                    NF = P(39, i == 1 ? 3 : 0),
                }, after: c => { if (i % 2 == 1) { c.Stamp(59, 47, ".KK", "K..", ".KK"); c.Stamp(60, 55, "KK", ".K"); } }));
            case "scared":
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Dx = -2 + (i % 2), Low = 2, Tilt = 5, Head = P(-2, 1), Nod = -4, Ear = 1, Tail = 2, Eyes = GsEyes.Wide,
                    Brow = GsBrow.Sad, Mouth = 0.4,
                }));
            case "curious": // snout up and forward, testing the air
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Head = P(i is 1 or 2 ? 2.5 : 1, i is 1 or 2 ? -3 : -1), Nod = i is 1 or 2 ? -16 : -6, Snout = P(0, i == 2 ? -1 : 0),
                    Eyes = i == 0 ? GsEyes.Open : GsEyes.Wide, Ear = -0.3,
                }, after: c => { if (i is 1 or 2) Sniff(c, 60, 29, i); }));
            case "lonely":
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Pose = Legs.Tucked, Head = P(1, 3 + (i is 1 or 2 ? 0.8 : 0)), Nod = 16, Ear = 0.9, Tail = 3, Brow = GsBrow.Sad,
                    Eyes = i == 3 ? GsEyes.Closed : GsEyes.Half,
                }));
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    /// <summary>Greedy eating: spot the apples, dive in face first, chomp with bits flying, finish with full cheeks.</summary>
    private static IEnumerable<Canvas> Eat()
    {
        var back = new G { Dx = -2 };
        void Pile(Canvas c, int n)
        {
            if (n > 2) Apple(c, P(55, 53.5));
            if (n > 1) Apple(c, P(58, 58.5));
            if (n > 0) Apple(c, P(52, 58.5));
        }
        G dive(double x, GsEyes eyes, double mouth) =>
            back with { Head = P(x, 8), Nod = 24, Low = 1.5, Tilt = -6, Eyes = eyes, Mouth = mouth, Ear = -0.3 };
        yield return Pose(back with { Eyes = GsEyes.Wide, Mouth = 1, Head = P(0, -1), Tail = -2 }, after: c => Pile(c, 3));
        yield return Pose(dive(1, GsEyes.Happy, 1), after: c => { Pile(c, 3); Splash(c); c.Stamp(59, 46, "KRK"); });
        yield return Pose(dive(0, GsEyes.Squeeze, 0.5), after: c => { Pile(c, 2); c.Stamp(58, 45, ".K.", "KRK", ".K."); c.Stamp(45, 58, "KWK"); });
        yield return Pose(dive(1.5, GsEyes.Happy, 1), after: c => { Pile(c, 2); c.Stamp(60, 49, "KK", "KR"); c.Stamp(56, 42, "KWK"); });
        yield return Pose(dive(0.5, GsEyes.Squeeze, 0.5), after: c => { Pile(c, 1); c.Stamp(58, 46, "KRK"); c.Stamp(46, 55, ".K.", "KRK", ".K."); });
        yield return Pose(back with { Eyes = GsEyes.Happy, Puff = 1, Mouth = 0.5, Tail = -2 }, after: c => c.Stamp(52, 60, ".BK", "KK."));
    }

    private static G Hold(double sway, GsEyes eyes, double mouth = 0, double kick = 0, GsBrow brow = GsBrow.Sad) => new()
    {
        Pose = Legs.Hang, Tilt = 32 + sway * 4, Dx = 2 + sway, Dy = -6, Head = P(-2, 2), Nod = 18, Kick = kick, Eyes = eyes,
        Mouth = mouth, Brow = brow, Ear = 0.4 + sway * 0.2, Tail = sway,
    };

    private static Canvas Sit(G g) => Pose(g with
    {
        Pose = Legs.Free, Tilt = g.Tilt + 20, Dy = g.Dy + 3.5, Dx = g.Dx + 1,
        NF = P(39, FootY), FF = P(34, FootY), NB = P(25, FootY), FB = P(29, FootY),
    });

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(3.5, 3, _ => new G()),
        "walk_a" => Walk(3.5, 3, i => new G { Eyes = i is 2 or 3 ? GsEyes.Happy : GsEyes.Open, Head = P(0, 3), Nod = 14 }),
        "run_a" => Walk(5, 4.5, i => new G { Eyes = GsEyes.Happy, Mouth = 1, Ear = 0.8, Head = P(1, 0), Nod = -6, Tilt = i < 3 ? 4 : -4 }, 2.5),
        "idle_a" => // snuffling along the ground
            Enumerable.Range(0, 6).Select(i => Pose(new G
            {
                Head = P(i % 3 - 1, 8), Nod = 26 + (i % 2) * 3, Tilt = -5, Low = 1, Dx = -2, Snout = P(i % 2 == 0 ? 0 : 1, 0),
                Eyes = i is 3 or 4 ? GsEyes.Happy : GsEyes.Closed, Tail = i % 2 == 0 ? -1.5 : 0.5, Ear = -0.2,
            }, after: c => Sniff(c, 58, 57, i))),
        "jump_ant" => [Pose(new G { Low = 2, Ear = 0.2, NF = P(38, 0) }), Pose(new G { Low = 4, Head = P(0, 2), Tilt = -4, Eyes = GsEyes.Wide })],
        "jump_a" =>
        [
            Air(-5, 14, 0, GsEyes.Wide, 0.5), Air(-9, 6, 0.6, GsEyes.Happy, 1), Air(-8, -4, 0.8, GsEyes.Happy, 1), Air(-4, -12, 0.4, GsEyes.Wide, 0.5),
        ],
        "land" => [Pose(new G { Low = 4, Ear = 0.9, Eyes = GsEyes.Closed, NF = P(40, 0), NB = P(12, 0) }), Pose(new G { Low = 1.5 })],
        "land_hard" =>
        [
            Pose(new G { Pose = Legs.Tucked, Low = 0.8, Head = P(1, 4), Nod = 8, Ear = 1, Eyes = GsEyes.Squeeze, Mouth = 1, Brow = GsBrow.Sad },
                after: c => { c.Stamp(2, 55, "KK..", "..KK"); c.Stamp(59, 55, "..KK", "KK.."); }),
            Pose(new G { Pose = Legs.Tucked, Head = P(0, 2), Ear = 0.7, Eyes = GsEyes.Squeeze, Brow = GsBrow.Sad }),
            Pose(new G { Low = 2, Eyes = GsEyes.Half }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Sit(new G { Puff = i is 2 or 3 ? 0.4 : 0, Nod = 12, Head = P(0, 1), Tail = i % 3 - 1,
            Eyes = i == 4 ? GsEyes.Closed : GsEyes.Open })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Sit(new G // sitting, snout up, sniffing for snacks
        {
            Nod = i is 0 or 5 ? 10 : -6, Snout = P(0, i % 2 == 0 ? 0 : -1), Eyes = i is 0 or 5 ? GsEyes.Open : GsEyes.Happy,
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Pose(new G
        {
            Pose = Legs.Tucked, Head = P(1, 4), Nod = 10, Ear = 0.5, Eyes = GsEyes.Closed, Puff = i is 2 or 3 or 4 ? 0.7 : 0,
        }, after: c => Zzz(c, 56, 24, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Pose(new G // flat out, legs stretched, dreaming
        {
            Pose = Legs.Free, Low = 7.5, Head = P(2, 3), Nod = 4, Ear = 0.9, Eyes = GsEyes.Closed, Mouth = i is 3 or 4 ? 0.4 : 0,
            Puff = i is 2 or 3 or 4 ? 0.6 : 0, NF = P(48, 58.6), FF = P(44, 56), NB = P(5.5, 58.6), FB = P(10, 56),
        }, after: c => Zzz(c, 56, 24, i / 5.0))),
        "held" => Enumerable.Range(0, 4).Select(i => Pose(Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 }, i == 3 ? GsEyes.Half : GsEyes.Wide,
            i is 0 or 2 ? 0.4 : 0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Pose(Hold(i % 2 == 0 ? -1 : 1, i % 2 == 0 ? GsEyes.Squeeze : GsEyes.Wide, 1,
            i % 2 == 0 ? 2 : -2, GsBrow.Angry))),
        "grabbed" => [Pose(Hold(0, GsEyes.Wide, 1, 1.5)), Pose(Hold(0.5, GsEyes.Wide, 0.4, -1))],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Pose(Hold(s, i == 3 ? GsEyes.Closed : GsEyes.Half, 0, s * 0.6))),
        "thrown" => new[] { 1.0, -0.5, 1, -1 }.Select((k, i) => Pose(new G
        {
            Pose = Legs.Hang, Dy = i % 2 == 0 ? -8 : -7, Tilt = k * 9, Kick = k * 2.5, Eyes = i % 2 == 0 ? GsEyes.Wide : GsEyes.Squeeze,
            Mouth = 1, Ear = 0.5 + k * 0.4, Tail = k * 2, Nod = -10,
        })),
        "fidget_look" =>
        [
            Pose(new G()), Pose(new G { Head = P(0, -2), Nod = -10 }), Pose(new G { Head = P(1.5, -3), Nod = -18, Eyes = GsEyes.Wide }),
            Pose(new G { Head = P(-3, 0), Nod = 8, Ear = 0.3 }), Pose(new G { Head = P(1, 1), Nod = 6, Eyes = GsEyes.Wide }),
            Pose(new G { Eyes = GsEyes.Happy }),
        ],
        "fidget_yawn" =>
        [
            Pose(new G { Eyes = GsEyes.Half }), Pose(new G { Nod = -10, Mouth = 0.5, Eyes = GsEyes.Closed }),
            Pose(new G { Nod = -20, Head = P(-1, -1), Mouth = 1, Eyes = GsEyes.Squeeze, Ear = 0.6 }),
            Pose(new G { Nod = -24, Head = P(-1, -2), Mouth = 1, Eyes = GsEyes.Squeeze, Ear = 0.9, Puff = 0.6 }),
            Pose(new G { Nod = 2, Mouth = 0.3, Eyes = GsEyes.Closed }), Pose(new G { Eyes = GsEyes.Half }),
        ],
        "fidget_stretch" => // a play bow: front trotters forward, rump up
        [
            Pose(new G { Eyes = GsEyes.Half }),
            Stretch(-7, 3, GsEyes.Closed), Stretch(-12, 6, GsEyes.Squeeze), Stretch(-12, 6.5, GsEyes.Happy),
            Pose(new G { Tilt = 5, Eyes = GsEyes.Closed, NB = P(10, 0) }), Pose(new G { Eyes = GsEyes.Happy, Tail = -2 }),
        ],
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown pig animation: " + name, nameof(name)),
    }).ToList();

    private static Canvas Stretch(double tilt, double low, GsEyes eyes) => Pose(new G
    {
        Tilt = tilt, Head = P(0, low * 0.4), Eyes = eyes, Mouth = eyes == GsEyes.Squeeze ? 0.6 : 0, Tail = -2,
        NF = P(43, 0), FF = P(38, 0),
    });

    private static Canvas Air(double dy, double tilt, double tuck, GsEyes eyes, double mouth) => Pose(new G
    {
        Dy = dy, Tilt = tilt, Eyes = eyes, Mouth = mouth, Ear = 0.7, Tail = -1,
        Pose = Legs.Free,
        NF = P(41 + tuck * 2, 57 + dy - tuck * 3 - tilt * 0.3), FF = P(35 + tuck * 2, 56 + dy - tuck * 3 - tilt * 0.3),
        NB = P(11 - tuck, 57 + dy - tuck * 2 + tilt * 0.3), FB = P(18 - tuck, 56 + dy - tuck * 2 + tilt * 0.3),
    });

    /// <summary>The walk pose turned nose up, trotters on the wall to the right.</summary>
    private static Canvas Climbing(double p)
    {
        V S(double phase, double home) { var s = Step(phase, home, 0, 3.5, 3); return P(s.X, -s.Y); }
        var c = Pose(new G
        {
            NF = S(p, 37), FB = S(p, 21), FF = S(p - 0.5, 31), NB = S(p - 0.5, 15), Head = P(0, -1), Nod = -6,
            Eyes = GsEyes.Open, Tail = Sin(p),
        });
        c.Rotate(3);
        return c;
    }

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the mud roll.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
