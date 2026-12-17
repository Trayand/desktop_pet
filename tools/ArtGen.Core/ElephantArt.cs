// Little grey-blue elephant (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union, binary
// alpha, palette chars). Side view facing RIGHT (facesLeft = false). A big round body, four pillar legs with pale
// toenails, a domed head with a large fan ear, a small tusk, a curling trunk and a thin tufted tail.
// Same 32 strip names, fps and loop flags as the v3 cat; signature moves: the trunk swing with a lazy ear flap (idle_a),
// the trunk water spray over its own back (idle_happy), trumpeting with flapping ears (idle_excited) and picking bananas
// up with the trunk (eat).
// Legs are always painted before the body and the head, so a stride can never cross the face.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

public static class ElephantArt
{
    public const string PackDir = "assets/builtin-pack-elephant";
    public const string DisplayName = "Elephant";

    /// <summary>The 32 strips, in the cat's order.</summary>
    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

    /// <summary>Rotates a vector clockwise on screen by <paramref name="deg"/>.</summary>
    private static V Turn(V v, double deg)
    {
        double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
        return P(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    /// <summary>Paints a shape over the art: dark outline against empty space, <paramref name="inner"/> over the elephant.</summary>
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

    // ---- trunk shapes, relative to the head centre ---------------------------

    private static V[] Trunk(params double[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => P(xy[i * 2], xy[i * 2 + 1])).ToArray();

    private static readonly V[] Hang = Trunk(6, 0, 11.5, 6, 11, 15, 12.5, 21, 16, 20.5);
    private static readonly V[] SwingOut = Trunk(6, 0, 12, 5, 13.5, 13, 16, 17, 17, 13.5);
    private static readonly V[] SwingIn = Trunk(6, 0, 11, 6, 9, 15, 8, 21, 11.5, 22.5);
    private static readonly V[] Raised = Trunk(6, 0, 13, -1, 15, -9, 12.5, -15, 15.5, -17);
    private static readonly V[] Spray = Trunk(6, 0, 13, -2, 13, -13, 6, -17, 1, -15);
    private static readonly V[] Reach = Trunk(6, 0, 11, 8, 10, 18, 12.5, 23, 15.5, 23);
    private static readonly V[] ToMouth = Trunk(6, 0, 13, 7, 14, 15, 9, 17, 6.5, 12);
    private static readonly V[] Droop = Trunk(5, 1, 9, 9, 8, 18, 9, 23, 12, 24);
    private static readonly V[] Forward = Trunk(6, 0, 12, 2, 15, 7, 16.5, 9, 17.5, 6);

    /// <summary>Catmull-Rom through the control points as tapering capsules.</summary>
    private static Mask Tube(IReadOnlyList<V> cp, double r0, double r1)
    {
        var pts = new List<V>();
        for (var i = 0; i + 1 < cp.Count; i++)
        {
            V p0 = cp[Math.Max(i - 1, 0)], p1 = cp[i], p2 = cp[i + 1], p3 = cp[Math.Min(i + 2, cp.Count - 1)];
            for (var k = 0; k < 5; k++)
            {
                double t = k / 5.0, t2 = t * t, t3 = t2 * t;
                pts.Add((p1 * 2 + (p2 - p0) * t + (p0 * 2 - p1 * 5 + p2 * 4 - p3) * t2 + (p1 * 3 - p0 - p2 * 3 + p3) * t3) * 0.5);
            }
        }
        pts.Add(cp[^1]);
        var m = new Mask();
        for (var i = 0; i + 1 < pts.Count; i++)
            m.Capsule(pts[i], pts[i + 1], r0 + (r1 - r0) * i / (pts.Count - 1), r0 + (r1 - r0) * (i + 1) / (pts.Count - 1));
        return m;
    }

    // ---- the side-view rig -------------------------------------------------

    private enum Legs { Stand, Tucked, Hang, Free }

    private sealed record G
    {
        public double Dx, Dy, Tilt, Low;             // Tilt: nose up, degrees; Low: body crouched toward the ground
        public V Head;                               // head offset from its rest place
        public double Nod;                           // head angle, positive = face down
        public V[] Trunk = Hang;
        public double Flap, Tail, Puff, Kick;        // Flap: 0 = ear flat, 1 = fanned right out
        public GsEyes Eyes = GsEyes.Open;
        public GsBrow Brow = GsBrow.None;
        public bool Mouth;                           // open mouth under the trunk
        public Legs Pose = Legs.Stand;
        public V NF = P(36, 0), FF = P(30, 0), NB = P(13, 0), FB = P(21, 0); // Stand: (x, lift); Free: absolute feet
    }

    private const double FootY = 57.6, LegR = 3.7;

    private static Canvas Pose(G g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var pv = P(25, 42);
        var low = g.Low + (g.Pose == Legs.Tucked ? 7 : 0);
        V T(V p) => pv + Turn(p + P(0, low) - pv, -g.Tilt) + P(g.Dx, g.Dy);

        var h = P(40.5, 29) + g.Head;
        V H(V o) => T(h + Turn(o, g.Nod));

        var hips = new[] { P(30, 47), P(21, 47), P(35, 47), P(13, 47) }; // far front, far back, near front, near back
        var feet = new[] { g.FF, g.FB, g.NF, g.NB };
        void DrawLeg(int i, bool far)
        {
            var hip = T(hips[i]);
            V foot;
            switch (g.Pose)
            {
                case Legs.Stand: foot = P(feet[i].X + g.Dx, FootY + g.Dy - feet[i].Y); break;
                case Legs.Free: foot = feet[i]; break;
                case Legs.Tucked: // kneeling: only the feet poke out forward
                    if (far) return;
                    foot = P(hips[i].X + 7 + g.Dx, FootY + 0.3);
                    hip = foot - P(6, 1.5);
                    break;
                default: foot = hip + P((i % 2 == 0 ? 1.5 : -1) + g.Kick * (i < 2 ? -2 : 2), 11.5 - Math.Abs(g.Kick)); break;
            }
            var up = foot - hip;
            var len = Math.Max(1e-9, Math.Sqrt(up.X * up.X + up.Y * up.Y));
            var dir = up * (1 / len);
            var m = new Mask().Capsule(hip, foot, LegR + 0.3, LegR);
            c.Paint(m, (_, _) => 's');
            if (far) return;
            // three toenails along the front of the foot
            var across = P(dir.Y, -dir.X);
            foreach (var o in new[] { -2.0, 0.4, 2.6 })
            {
                var p = foot + dir * 2.4 + across * o;
                int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y);
                if (x is >= 0 and < 63 && y is >= 0 and < 63 && m.M[y, x]) c.Ink(x, y, 'C');
            }
        }

        // far side: the other ear peeking over the head, far legs, tail
        var farEar = new Mask().Ellipse(H(P(3, -8 - g.Flap * 2)), 6 + g.Flap, 6 + g.Flap);
        c.Paint(farEar, (_, _) => 's');
        DrawLeg(0, true);
        DrawLeg(1, true);
        V t0 = T(P(10, 34)), t1 = T(P(6.5, 39 + g.Tail * 0.4)), t2 = T(P(5.5 - g.Tail * 0.3, 46 + g.Tail));
        c.Paint(new Mask().Capsule(t0, t1, 1.1, 0.9).Capsule(t1, t2, 0.9, 0.8), (_, _) => 's');
        c.Paint(new Mask().Ellipse(t2 + P(0, 1.2), 1.7, 2.4), (_, _) => 'D');
        DrawLeg(2, false);
        DrawLeg(3, false);

        var body = new Mask().Capsule(T(P(19, 39)), T(P(29, 39)), 12.6 + g.Puff, 12 + g.Puff);
        c.Paint(body, (x, y) => !body.M[Math.Max(0, (int)y - 2), (int)x] ? 'S' : 's'); // light along the back

        var head = new Mask().Ellipse(H(P(0, 0)), 11.2, 11.4);
        var trunk = Tube(g.Trunk.Select(H).ToList(), 4.3, 1.9);
        Over(c, head, 'K', (x, y) => !head.M[Math.Max(0, (int)y - 2), (int)x] ? 'S' : 's');
        if (g.Mouth) Over(c, new Mask().Ellipse(H(P(6, 9)), 3, 3), 'K', (_, _) => 'p');
        // the trunk grows out of the face: outlined where it leaves it, smooth where it joins
        var root = H(g.Trunk[0]);
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                if (trunk.M[y, x]) continue;
                var near = (x > 0 && trunk.M[y, x - 1]) || (x < 63 && trunk.M[y, x + 1]) || (y > 0 && trunk.M[y - 1, x]) || (y < 63 && trunk.M[y + 1, x]);
                if (near && !In(x + 0.5, y + 0.5, root, 6.5, 6.5)) c.P[y, x] = 'K';
                else if (near && c.P[y, x] == '.') c.P[y, x] = 'K';
            }
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (trunk.M[y, x]) c.P[y, x] = 's';

        // a short white tusk beside the trunk
        V k0 = H(P(4, 7)), k1 = H(P(7.5, 10.5)), k2 = H(P(11, 10));
        Over(c, new Mask().Capsule(k0, k1, 1.5, 1.1).Capsule(k1, k2, 1.1, 0.5), 'K', (_, _) => 'W');

        // the big fan ear
        var e = H(P(-9 - g.Flap * 3.5, -0.5 - g.Flap * 2.5));
        var ear = new Mask().Ellipse(e, 7 + g.Flap * 1.5, 8.6 + g.Flap)
            .Capsule(e, H(P(-7 - g.Flap * 3, 7 - g.Flap)), 6, 3.6)
            .Capsule(e, H(P(-3, -5)), 6, 4);
        // grey with a pale rim while it lies flat; fanned out it shows the pink inside
        var inner = e + P(0, 0.8);
        var open = g.Flap >= 0.5;
        Over(c, ear, 'K', (x, y) => open && In(x, y, inner, 2.6 + g.Flap * 2, 3.8 + g.Flap * 1.8) ? 'P'
            : In(x, y, inner, 4.8 + g.Flap * 1.5, 6.6 + g.Flap) ? 's' : 'S');

        // wrinkles across the trunk
        for (var i = 1; i < 4; i++)
        {
            V at = H(g.Trunk[i]), d = H(g.Trunk[i + 1]) - H(g.Trunk[i - 1]);
            var across = P(-d.Y, d.X) * (1 / Math.Max(1e-9, Math.Sqrt(d.X * d.X + d.Y * d.Y)));
            for (var k = -1.0; k <= 1; k += 0.5)
            {
                var p = at + across * k;
                int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y);
                if (x is >= 0 and < 64 && y is >= 0 and < 64 && c.P[y, x] == 's') c.P[y, x] = 'K';
            }
        }

        Face(c, H(P(3.5, -3)), g);
        after?.Invoke(c);
    });

    private static void Face(Canvas c, V eye, G g)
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
        c.Ink(ex, ey + 6, 'P'); c.Ink(ex + 1, ey + 6, 'P'); c.Ink(ex + 2, ey + 6, 'P'); // blush
    }

    // ---- front view (turn) ---------------------------------------------------

    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
        {
            c.Paint(new Mask().Capsule(P(32 + sx * 7, 48), P(32 + sx * 7.5, FootY), 4.6, 4.2), (_, _) => 's');
            foreach (var o in new[] { -3, 0, 2 }) c.Ink((int)(32 + sx * 7.5) + o, 60, 'C');
        }
        c.Paint(new Mask().Ellipse(P(32, 43), 13.5, 11.5), (_, _) => 's');
        var h = P(32 + look, 28);
        foreach (var sx in new[] { -1, 1 })
        {
            var e = h + P(sx * 14 - look, 1);
            c.Paint(new Mask().Ellipse(e, 10, 11.5), (x, y) => In(x, y, e + P(sx, 0.5), 5, 7) ? 'P' : In(x, y, e, 8, 9.5) ? 's' : 'S');
        }
        Over(c, new Mask().Ellipse(h, 12, 12), 'K', (_, _) => 's');
        foreach (var sx in new[] { -1, 1 })
            Over(c, new Mask().Capsule(h + P(sx * 4.5, 7), h + P(sx * 6.5, 12), 1.5, 0.7), 'K', (_, _) => 'W');
        Over(c, Tube([h + P(0, 3), h + P(0, 14), h + P(look, 21), h + P(look * 4 + 2, 23)], 3.8, 2.2), 'K', (_, _) => 's');
        foreach (var x in new[] { (int)h.X - 8, (int)h.X + 4 }) c.Stamp(x, (int)h.Y - 3, ".KK.", "KKWK", "KKKK", ".KK.");
        c.Stamp((int)h.X - 9, (int)h.Y + 3, "PPP"); c.Stamp((int)h.X + 6, (int)h.Y + 3, "PPP");
    });

    // ---- props ---------------------------------------------------------------

    private static void Drops(Canvas c, params (int X, int Y)[] at)
    {
        foreach (var (x, y) in at) c.Stamp(x - 2, y - 2, "..s..", ".sWs.", "sWWSs", "sWSSs", ".sss.");
    }

    private static void Banana(Canvas c, V at)
    {
        var m = new Mask().Capsule(at + P(-3.2, -0.8), at + P(0, 0.8), 1.4, 1.8).Capsule(at + P(0, 0.8), at + P(3.2, -1.2), 1.8, 1.0);
        c.Paint(m, (_, y) => y > at.Y + 1 ? 'y' : 'Y');
        c.Set((int)at.X + 4, (int)at.Y - 3, 'B');
    }

    // ---- strips --------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Pose(new G
            {
                Puff = i % 4 is 1 or 2 ? 0.35 : 0, Tail = i % 4 == 2 ? -1.5 : 0, Flap = i is 3 ? 0.3 : i is 4 ? 0.6 : 0,
                Trunk = i is 2 or 3 or 4 ? Lerp(Hang, SwingOut, 0.25) : Hang,
                Eyes = i == 6 ? GsEyes.Closed : i is 5 or 7 ? GsEyes.Half : GsEyes.Open,
            });
    }

    private static V[] Lerp(V[] a, V[] b, double t) => a.Zip(b, (x, y) => V.Lerp(x, y, t)).ToArray();

    private static V[] Sway(double t) => t >= 0 ? Lerp(Hang, SwingOut, t) : Lerp(Hang, SwingIn, -t);

    private static IEnumerable<Canvas> Walk(double half, double lift, Func<int, G> look, double bounce = 1, double sway = 0.7)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            V S(double phase, double home) { var s = Step(phase, home, 0, half, lift); return P(s.X, -s.Y); }
            var bob = Math.Abs(Sin(p));
            var g = look(i);
            yield return Pose(g with
            {
                Dy = g.Dy - bob * bounce, Tail = Sin(p) * 1.5, Flap = g.Flap + bob * 0.25, Head = g.Head + P(0, bob * 0.7),
                Trunk = ReferenceEquals(g.Trunk, Hang) ? Sway(Sin(p) * sway) : g.Trunk,
                NF = S(p, 36), FB = S(p, 20), FF = S(p - 0.5, 30), NB = S(p - 0.5, 13),
            });
        }
    }

    /// <summary>The shower: the trunk sucks up from a puddle, curls over the head and sprays water down its own back.</summary>
    private static IEnumerable<Canvas> Shower()
    {
        void Puddle(Canvas c) => c.Paint(new Mask().Ellipse(P(55.5, 59.8), 6.5, 2.4), (x, _) => x % 5 < 2 ? 'W' : 'S');
        yield return Pose(new G { Trunk = Reach, Head = P(0, 2), Nod = 4, Eyes = GsEyes.Half }, Puddle);
        yield return Pose(new G { Trunk = Raised, Eyes = GsEyes.Happy, Flap = 0.3 }, after: c => Drops(c, (60, 20), (57, 28)));
        yield return Pose(new G { Trunk = Spray, Eyes = GsEyes.Happy, Flap = 0.7, Mouth = true },
            after: c => Drops(c, (35, 10), (31, 6), (27, 12), (37, 5)));
        yield return Pose(new G { Trunk = Spray, Eyes = GsEyes.Happy, Flap = 1, Mouth = true, Dy = -1 },
            after: c => Drops(c, (33, 8), (24, 7), (19, 13), (28, 17), (14, 19), (38, 4)));
        yield return Pose(new G { Trunk = Spray, Eyes = GsEyes.Squeeze, Flap = 0.6, Mouth = true },
            after: c => Drops(c, (25, 14), (16, 10), (8, 18), (20, 22), (31, 8), (11, 27)));
        yield return Pose(new G { Trunk = SwingOut, Eyes = GsEyes.Happy, Flap = 0.2, Tail = -2 },
            after: c => Drops(c, (7, 30), (22, 22), (4, 52)));
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": return Shower();
            case "sad":
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Head = P(0, 6 + (i is 1 or 2 ? 1 : 0)), Nod = 10, Trunk = Droop, Tail = 2, Brow = GsBrow.Sad,
                    Eyes = i == 3 ? GsEyes.Closed : GsEyes.Half,
                }));
            case "sleepy":
                return new (double Y, GsEyes E)[] { (1, GsEyes.Half), (3, GsEyes.Half), (6, GsEyes.Closed), (3.5, GsEyes.Half) }
                    .Select(n => Pose(new G { Head = P(0, n.Y), Nod = n.Y, Trunk = Lerp(Hang, Droop, n.Y / 6), Eyes = n.E, Puff = 0.4 }));
            case "excited": // trumpeting with the trunk up, ears fanning
                return Enumerable.Range(0, 6).Select(i =>
                {
                    var up = i % 2 == 0;
                    return Pose(new G
                    {
                        Dy = up ? -3 : 0, Tilt = up ? 5 : 0, Head = P(-2, 0), Nod = up ? -8 : -3, Trunk = up ? Raised : Lerp(Raised, Forward, 0.35),
                        Flap = up ? 1 : 0.2, Eyes = GsEyes.Happy, Mouth = true, Tail = up ? -3 : 0, NF = P(38, up ? 3 : 0),
                    }, after: c => { if (up) { c.Stamp(61, 8, "K.", ".K"); c.Stamp(61, 16, "KK"); c.Stamp(48, 6, "K", "K"); } });
                });
            case "grumpy": // ears out, head low, foot stamping
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Head = P(i == 2 ? 1 : 0, 4), Nod = 10, Flap = i % 2 == 0 ? 0.8 : 1, Trunk = Lerp(Hang, SwingIn, 0.8), Eyes = GsEyes.Angry,
                    Brow = GsBrow.Angry, NF = P(38, i == 1 ? 4 : 0),
                }, after: c => { if (i == 2) { c.Stamp(45, 57, "K..", ".K."); c.Stamp(24, 6, "K.K", ".K.", "K.K"); } }));
            case "scared":
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Dx = -1 + (i % 2), Low = 1.5, Tilt = 4, Head = P(-2, 0), Nod = -4, Trunk = SwingIn, Flap = i % 2 == 0 ? 0.1 : 0.25,
                    Tail = -3, Eyes = GsEyes.Wide, Brow = GsBrow.Sad,
                }));
            case "curious": // trunk reaching out to sniff
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Head = P(i is 1 or 2 ? 0.5 : 0, i is 1 or 2 ? -1 : 0), Nod = i is 1 or 2 ? -6 : 0,
                    Trunk = i switch { 0 => SwingOut, 1 => Forward, 2 => Lerp(Forward, Raised, 0.3), _ => SwingOut },
                    Flap = i is 1 or 2 ? 0.5 : 0.2, Eyes = i == 0 ? GsEyes.Open : GsEyes.Wide,
                }));
            case "lonely":
                return Enumerable.Range(0, 4).Select(i => Pose(new G
                {
                    Pose = Legs.Tucked, Head = P(0, 2 + (i is 1 or 2 ? 0.8 : 0)), Nod = 8, Trunk = Trunk(5, 1, 9, 8, 9, 14, 13, 16, 17, 15),
                    Brow = GsBrow.Sad, Eyes = i == 3 ? GsEyes.Closed : GsEyes.Half,
                }));
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    /// <summary>Bananas: reach down with the trunk, curl one up to the mouth, munch with happy flapping ears.</summary>
    private static IEnumerable<Canvas> Eat()
    {
        var back = new G { Dx = -2 };
        void Bunch(Canvas c, int n)
        {
            if (n > 1) Banana(c, P(55, 54.5));
            if (n > 0) Banana(c, P(56, 59));
        }
        yield return Pose(back with { Trunk = SwingOut, Eyes = GsEyes.Wide, Flap = 0.3 }, after: c => Bunch(c, 2));
        yield return Pose(back with { Trunk = Reach, Head = P(1, 4), Nod = 8 }, after: c => Bunch(c, 2));
        yield return Pose(back with { Trunk = ToMouth, Mouth = true, Eyes = GsEyes.Happy }, after: c => { Bunch(c, 1); Banana(c, P(49.5, 40)); });
        yield return Pose(back with { Trunk = SwingIn, Mouth = true, Eyes = GsEyes.Happy, Flap = 0.8, Puff = 0.5 },
            after: c => { Bunch(c, 1); c.Stamp(51, 39, "Y.", ".y"); });
        yield return Pose(back with { Trunk = ToMouth, Mouth = true, Eyes = GsEyes.Happy, Flap = 0.2 },
            after: c => { Bunch(c, 0); Banana(c, P(49.5, 40)); });
        yield return Pose(back with { Trunk = SwingOut, Eyes = GsEyes.Happy, Flap = 1, Puff = 0.8, Tail = -2 });
    }

    private static G Hold(double sway, GsEyes eyes, bool mouth = false, double kick = 0, GsBrow brow = GsBrow.Sad) => new()
    {
        Pose = Legs.Hang, Tilt = 24 + sway * 4, Dx = 1 + sway, Dy = -5, Head = P(-3, 2), Nod = 16, Kick = kick, Eyes = eyes,
        Mouth = mouth, Brow = brow, Flap = 0.3 + Math.Abs(sway) * 0.3, Trunk = Sway(-sway * 0.6), Tail = sway * 2,
    };

    private static Canvas Sit(G g) => Pose(g with
    {
        Pose = Legs.Free, Tilt = g.Tilt + 18, Dy = g.Dy + 4, Head = g.Head + P(-3, 1), Nod = g.Nod + 14,
        NF = P(38, FootY), FF = P(32, FootY), NB = P(23, FootY), FB = P(28, FootY),
    });

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(3.5, 3, _ => new G()),
        "walk_a" => Walk(3.5, 3, i => new G { Eyes = i is 2 or 3 ? GsEyes.Happy : GsEyes.Open, Flap = i is 2 or 3 ? 0.5 : 0, Trunk = Forward }),
        "run_a" => Walk(5, 4.5, i => new G
        {
            Eyes = GsEyes.Happy, Mouth = true, Flap = i % 2 == 0 ? 1 : 0.4, Head = P(-2, 0), Trunk = Raised, Tilt = i < 3 ? 3 : -3,
        }, 2.5),
        "idle_a" => // the trunk swings like a pendulum while an ear flaps lazily
            new[] { 0.0, 1, 1.0, 0, -1, -1 }.Select((s, i) => Pose(new G
            {
                Trunk = Sway(s), Flap = i % 3 == 1 ? 1 : i % 3 == 2 ? 0.4 : 0, Tail = s * 1.5,
                Eyes = i is 1 or 2 ? GsEyes.Happy : GsEyes.Open, Head = P(0, Math.Abs(s) * 0.5),
            })),
        "jump_ant" => [Pose(new G { Low = 2, Flap = 0.4 }), Pose(new G { Low = 4, Head = P(0, 2), Eyes = GsEyes.Wide, Flap = 0.6, Trunk = SwingIn })],
        "jump_a" =>
        [
            Air(-4, 10, 0, GsEyes.Wide, 0.5, Forward), Air(-5, 3, 0.6, GsEyes.Happy, 1, Raised), Air(-5, -3, 0.8, GsEyes.Happy, 0.6, Raised),
            Air(-4, -8, 0.4, GsEyes.Wide, 1, Forward),
        ],
        "land" => [Pose(new G { Low = 4, Flap = 1, Eyes = GsEyes.Closed, Trunk = SwingIn, NF = P(39, 0), NB = P(11, 0) }), Pose(new G { Low = 1.5, Flap = 0.3 })],
        "land_hard" =>
        [
            Pose(new G { Pose = Legs.Tucked, Head = P(0, 3), Flap = 1, Eyes = GsEyes.Squeeze, Mouth = true, Brow = GsBrow.Sad, Trunk = Forward },
                after: c => { c.Stamp(2, 55, "KK..", "..KK"); c.Stamp(58, 55, "..KK", "KK.."); }),
            Pose(new G { Pose = Legs.Tucked, Head = P(0, 2), Flap = 0.3, Eyes = GsEyes.Squeeze, Brow = GsBrow.Sad, Trunk = SwingOut }),
            Pose(new G { Low = 2, Eyes = GsEyes.Half }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Sit(new G
        {
            Puff = i is 2 or 3 ? 0.4 : 0, Tail = i % 3 - 1, Trunk = SwingOut, Eyes = i == 4 ? GsEyes.Closed : GsEyes.Open,
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Sit(new G // sitting and fanning its ears
        {
            Flap = i % 2 == 0 ? 0 : 1, Trunk = SwingOut, Eyes = i is 0 or 5 ? GsEyes.Open : GsEyes.Happy,
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Pose(new G
        {
            Pose = Legs.Tucked, Head = P(0, 3), Nod = 6, Trunk = Trunk(5, 1, 9, 9, 9, 15, 13, 17, 17, 16), Eyes = GsEyes.Closed,
            Puff = i is 2 or 3 or 4 ? 0.6 : 0,
        }, after: c => Zzz(c, 55, 20, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Pose(new G // curled up, trunk tucked under the chin
        {
            Pose = Legs.Tucked, Head = P(-1, 6), Nod = 14, Trunk = Trunk(5, 1, 9, 8, 8, 13, 3, 14, 0, 11), Eyes = GsEyes.Closed,
            Puff = i is 2 or 3 or 4 ? 0.6 : 0, Flap = i is 3 ? 0.3 : 0,
        }, after: c => Zzz(c, 55, 22, i / 5.0))),
        "held" => Enumerable.Range(0, 4).Select(i => Pose(Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 }, i == 3 ? GsEyes.Half : GsEyes.Wide,
            i is 0 or 2))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Pose(Hold(i % 2 == 0 ? -1 : 1, i % 2 == 0 ? GsEyes.Squeeze : GsEyes.Wide, true,
            i % 2 == 0 ? 2 : -2, GsBrow.Angry) with { Trunk = i % 2 == 0 ? Forward : SwingIn, Flap = i % 2 == 0 ? 1 : 0.2 })),
        "grabbed" => [Pose(Hold(0, GsEyes.Wide, true, 1.5) with { Trunk = Forward, Flap = 1 }), Pose(Hold(0.5, GsEyes.Wide, false, -1))],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Pose(Hold(s, i == 3 ? GsEyes.Closed : GsEyes.Half, false, s * 0.6))),
        "thrown" => new[] { 1.0, -0.5, 1, -1 }.Select((k, i) => Pose(new G
        {
            Pose = Legs.Hang, Dy = i % 2 == 0 ? -4 : -3, Tilt = k * 6, Kick = k * 2.5, Eyes = i % 2 == 0 ? GsEyes.Wide : GsEyes.Squeeze,
            Mouth = true, Flap = i % 2 == 0 ? 1 : 0.3, Tail = k * 3, Head = P(-2, 0), Trunk = i % 2 == 0 ? Raised : Forward,
        })),
        "fidget_look" =>
        [
            Pose(new G()), Pose(new G { Head = P(0, -1), Nod = -5, Trunk = SwingOut }),
            Pose(new G { Head = P(0, -2), Nod = -10, Trunk = Forward, Eyes = GsEyes.Wide, Flap = 0.7 }),
            Pose(new G { Head = P(-2, 0), Nod = 5, Trunk = SwingIn, Flap = 0.3 }), Pose(new G { Trunk = SwingOut, Eyes = GsEyes.Wide }),
            Pose(new G { Eyes = GsEyes.Happy }),
        ],
        "fidget_yawn" =>
        [
            Pose(new G { Eyes = GsEyes.Half }), Pose(new G { Nod = -4, Trunk = Forward, Eyes = GsEyes.Closed }),
            Pose(new G { Head = P(-2, 0), Nod = -8, Trunk = Raised, Mouth = true, Eyes = GsEyes.Squeeze, Flap = 0.6 }),
            Pose(new G { Head = P(-2, -1), Nod = -10, Trunk = Raised, Mouth = true, Eyes = GsEyes.Squeeze, Flap = 1, Puff = 0.6 }),
            Pose(new G { Trunk = SwingOut, Eyes = GsEyes.Closed }), Pose(new G { Eyes = GsEyes.Half }),
        ],
        "fidget_stretch" => // ears out wide, trunk straight up, then a shake
        [
            Pose(new G { Flap = 0.4, Eyes = GsEyes.Half, Trunk = SwingOut }),
            Pose(new G { Flap = 1, Eyes = GsEyes.Closed, Trunk = Forward, Tilt = -3 }),
            Pose(new G { Flap = 1, Head = P(-2, 0), Trunk = Raised, Eyes = GsEyes.Squeeze, Tilt = 4, NB = P(9, 0) }),
            Pose(new G { Flap = 0, Head = P(-2, 0), Trunk = Raised, Eyes = GsEyes.Squeeze, Tilt = 4, NB = P(9, 0) }),
            Pose(new G { Flap = 1, Trunk = Forward, Eyes = GsEyes.Happy }),
            Pose(new G { Eyes = GsEyes.Happy, Tail = -2 }),
        ],
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown elephant animation: " + name, nameof(name)),
    }).ToList();

    private static Canvas Air(double dy, double tilt, double tuck, GsEyes eyes, double flap, V[] trunk) => Pose(new G
    {
        Dy = dy, Tilt = tilt, Eyes = eyes, Mouth = true, Flap = flap, Tail = -2, Trunk = trunk, Head = P(-2, 0),
        Pose = Legs.Free,
        NF = P(39 + tuck * 2, 56 + dy - tuck * 3 - tilt * 0.3), FF = P(33 + tuck * 2, 55 + dy - tuck * 3 - tilt * 0.3),
        NB = P(11 - tuck, 56 + dy - tuck * 2 + tilt * 0.3), FB = P(19 - tuck, 55 + dy - tuck * 2 + tilt * 0.3),
    });

    /// <summary>The walk pose turned nose up, feet on the wall to the right.</summary>
    private static Canvas Climbing(double p)
    {
        V S(double phase, double home) { var s = Step(phase, home, 0, 3.5, 3); return P(s.X, -s.Y); }
        var c = Pose(new G
        {
            NF = S(p, 36), FB = S(p, 20), FF = S(p - 0.5, 30), NB = S(p - 0.5, 13), Head = P(-1, -1), Nod = -4,
            Trunk = Lerp(Forward, SwingOut, 0.5 + 0.5 * Sin(p)), Flap = Math.Abs(Sin(p)) * 0.5, Tail = Sin(p) * 2,
        });
        c.Rotate(3);
        return c;
    }

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the water shower.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
