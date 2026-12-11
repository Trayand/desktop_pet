// Leopard-gecko-style lizard (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union,
// binary alpha, palette chars). Side view facing RIGHT (facesLeft = false). Long low yellow body with brown spots, a
// pale belly, a big round head with a large dark eye and the signature wide, upturned smile, four splayed legs with
// round toe pads and a thick banded tail that tapers to a point.
// Same 32 strip names, fps and loop flags as the v3 cat; species substitutes: the gecko licks its eye (idle_a), does
// lizard push-ups when excited, waves its tail when scared, basks propped on its front legs (sit_a/sit_b), sprawls
// belly-down to sleep (sleep_a) or curls up with its tail round its front (sleep_b), catches a mealworm (eat) and
// climbs flat against the wall with splayed toes. The happy action is the tail-wag grin (idle_happy, the cat's variant).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum GEyes { Open, Half, Closed, Happy, Wide, Sad, Angry, Squeeze }
internal enum GMouth { Smile, Grin, Flat, Frown, O, Yawn }
internal enum GTongue { None, Flick, Lick, Eye }

public static class GeckoArt
{
    public const string PackDir = "assets/builtin-pack-gecko";
    public const string DisplayName = "Gecko";

    /// <summary>The 32 strips, in the cat's order.</summary>
    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

    private static V Unit(V d)
    {
        var l = Math.Sqrt(d.X * d.X + d.Y * d.Y);
        return l < 1e-9 ? P(0, 1) : P(d.X / l, d.Y / l);
    }

    // ---- face --------------------------------------------------------------

    private sealed record Face(GEyes Eyes = GEyes.Open, GMouth Mouth = GMouth.Smile, GTongue Tongue = GTongue.None, bool Blush = true);

    // Mouth lines relative to the (rounded) head centre: the jaw runs from the snout tip back under the eye and turns
    // up at the corner. That upturn is the gecko's smile.
    private static readonly (int X, int Y)[] SmileLine = [(-4, 0), (-3, 1), (-2, 2), (-1, 3), (0, 3), (1, 4), (2, 4), (3, 4), (4, 4), (5, 4), (6, 3), (7, 3), (8, 2)];
    private static readonly (int X, int Y)[] GrinLow = [(-1, 3), (0, 5), (1, 6), (2, 6), (3, 6), (4, 6), (5, 6), (6, 5), (7, 4), (8, 2)];
    private static readonly (int X, int Y)[] FlatLine = [(-1, 3), (0, 3), (8, 3)];
    private static readonly (int X, int Y)[] FrownLine = [(-2, 5), (-1, 4), (0, 4), (1, 3), (8, 3)];

    private static (int X, int Y)[] Line(GMouth m) => m switch
    {
        GMouth.Flat or GMouth.O => FlatLine,
        GMouth.Frown => FrownLine,
        _ => SmileLine,
    };

    private static double LineY((int X, int Y)[] k, double x)
    {
        if (x <= k[0].X) return k[0].Y;
        for (var i = 1; i < k.Length; i++)
            if (x <= k[i].X) return k[i - 1].Y + (k[i].Y - k[i - 1].Y) * (x - k[i - 1].X) / (k[i].X - k[i - 1].X);
        return k[^1].Y;
    }

    private static void Polyline(Canvas c, int hx, int hy, (int X, int Y)[] k, char col)
    {
        for (var i = 1; i < k.Length; i++)
        {
            var (x0, y0) = k[i - 1]; var (x1, y1) = k[i];
            var n = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            for (var s = 0; s <= n; s++)
                c.Set(hx + (int)Math.Round(x0 + (x1 - x0) * (double)s / Math.Max(1, n)), hy + (int)Math.Round(y0 + (y1 - y0) * (double)s / Math.Max(1, n)), col);
        }
    }

    private static void Eye(Canvas c, int x, int y, GEyes e)
    {
        switch (e)
        {
            case GEyes.Open: c.Stamp(x, y, ".KKK.", "KWWKK", "KWKKK", "KKKKK", "KKKKK", ".KKK."); break;
            case GEyes.Wide: c.Stamp(x - 1, y - 1, ".KKKK.", "KWWKKK", "KWWKKK", "KKKKKK", "KKKKKK", "KKKKWK", ".KKKK."); break;
            case GEyes.Half: c.Stamp(x, y + 2, "KKKKK", "KWKKK", "KKKKK", ".KKK."); break;
            case GEyes.Closed: c.Stamp(x, y + 3, "K...K", ".KKK."); break;
            case GEyes.Happy: c.Stamp(x, y + 2, ".KKK.", "K...K", "K...K"); break;
            case GEyes.Sad: c.Stamp(x, y - 1, "KK...", "..K..", ".KKK.", "KWKKK", "KKKKK", ".KKK."); break;
            case GEyes.Angry: c.Stamp(x, y - 1, "...KK", "..KK.", "KKKKK", "KWKKK", "KKKKK", ".KKK."); break;
            case GEyes.Squeeze: c.Stamp(x, y + 1, "KK...", "..KKK", "KK..."); break;
        }
    }

    private static readonly (double X, double Y)[] HeadSpots = [(-6, -2.5), (-2.5, -5.5), (-6.5, 2)];

    private static void Features(Canvas c, V head, Face f)
    {
        int hx = (int)Math.Round(head.X), hy = (int)Math.Round(head.Y);
        Eye(c, hx, hy - 6, f.Eyes);
        if (f.Blush) { c.Ink(hx - 3, hy, 'P'); c.Ink(hx - 4, hy, 'P'); c.Ink(hx - 4, hy - 1, 'P'); }
        c.Ink(hx + 8, hy - 1, 'K'); // nostril
        switch (f.Mouth)
        {
            case GMouth.Grin:
                for (var x = 0; x <= 7; x++)
                    for (var y = hy + (int)Math.Round(LineY(SmileLine, x)) + 1; y < hy + (int)Math.Round(LineY(GrinLow, x)); y++)
                        c.Set(hx + x, y, 'P');
                Polyline(c, hx, hy, SmileLine, 'K');
                Polyline(c, hx, hy, GrinLow, 'K');
                break;
            case GMouth.Yawn:
            {
                var m = new Mask().Ellipse(P(hx + 4, hy + 3.6), 3.9, 2.4);
                c.Paint(m, (x, y) => y > hy + 4.4 && x > hx + 1.5 && x < hx + 6.5 ? 'P' : 'p');
                break;
            }
            case GMouth.O:
                Polyline(c, hx, hy, FlatLine, 'K');
                c.Stamp(hx + 4, hy + 2, ".K.", "KPK", "KPK", ".K.");
                break;
            default:
                Polyline(c, hx, hy, Line(f.Mouth), 'K');
                break;
        }
        switch (f.Tongue)
        {
            case GTongue.Flick:
                PaintTongue(c, [P(hx + 7.5, hy + 2.5), P(hx + 9.5, hy + 2.5), P(hx + 10.6, hy + 2)]);
                c.Set(hx + 12, hy + 1, 'K'); c.Set(hx + 12, hy + 3, 'K');
                break;
            case GTongue.Lick:
                PaintTongue(c, [P(hx + 7.5, hy + 2.5), P(hx + 10.5, hy + 1.5), P(hx + 10.5, hy - 2)]);
                break;
            case GTongue.Eye:
                PaintTongue(c, [P(hx + 7.5, hy + 2.5), P(hx + 10.5, hy), P(hx + 8.5, hy - 4.5), P(hx + 5.5, hy - 5.5)]);
                break;
        }
    }

    private static void PaintTongue(Canvas c, V[] path)
    {
        var m = new Mask().Path(path, 1.2, 1.0);
        c.Paint(m, (_, _) => 'P');
    }

    // ---- skeleton ----------------------------------------------------------

    /// <summary>A smooth spine through control points (Catmull-Rom), radius per point, with normals and arc length.</summary>
    private sealed class Spine
    {
        public readonly List<V> Pts = [];
        public readonly List<double> R = [];
        public readonly List<V> N = [];
        public readonly List<double> S = [];

        public Spine(IReadOnlyList<V> cp, IReadOnlyList<double> r, int steps = 8)
        {
            for (var i = 0; i + 1 < cp.Count; i++)
            {
                V p0 = cp[Math.Max(i - 1, 0)], p1 = cp[i], p2 = cp[i + 1], p3 = cp[Math.Min(i + 2, cp.Count - 1)];
                for (var k = 0; k < steps; k++)
                {
                    var t = (double)k / steps; double t2 = t * t, t3 = t2 * t;
                    Pts.Add((p1 * 2 + (p2 - p0) * t + (p0 * 2 - p1 * 5 + p2 * 4 - p3) * t2 + (p1 * 3 - p0 - p2 * 3 + p3) * t3) * 0.5);
                    R.Add(r[i] + (r[i + 1] - r[i]) * (3 - 2 * t) * t * t); // eased, so the outline has no kinks at the nodes
                }
            }
            Pts.Add(cp[^1]); R.Add(r[^1]);
            double s = 0;
            for (var i = 0; i < Pts.Count; i++)
            {
                if (i > 0) { var d = Pts[i] - Pts[i - 1]; s += Math.Sqrt(d.X * d.X + d.Y * d.Y); }
                S.Add(s);
                var dir = Unit(i + 1 < Pts.Count ? Pts[i + 1] - Pts[i] : Pts[i] - Pts[i - 1]);
                N.Add(P(-dir.Y, dir.X));
            }
        }

        public double Length => S[^1];

        public void AddTo(Mask m)
        {
            for (var i = 0; i + 1 < Pts.Count; i++) m.Capsule(Pts[i], Pts[i + 1], R[i], R[i + 1]);
        }

        /// <summary>Nearest sample, and the offset across the spine in radii (positive = belly side).</summary>
        public (int I, double V) Nearest(double x, double y)
        {
            var best = 0; var bd = double.MaxValue;
            for (var i = 0; i < Pts.Count; i++)
            {
                var d = (Pts[i].X - x) * (Pts[i].X - x) + (Pts[i].Y - y) * (Pts[i].Y - y);
                if (d < bd) { bd = d; best = i; }
            }
            var o = (x - Pts[best].X) * N[best].X + (y - Pts[best].Y) * N[best].Y;
            return (best, o / R[best]);
        }

        public V At(double frac, double v)
        {
            var i = (int)Math.Round(Math.Clamp(frac, 0, 1) * (Pts.Count - 1));
            return Pts[i] + N[i] * (v * R[i]);
        }
    }

    /// <summary>
    /// A leg: root inside the body, elbow/knee, ankle; the three toes fan out along Dir with round pads. Toe scales the
    /// toe length (the climb's wall feet use long splayed toes).
    /// </summary>
    private sealed record Limb(V Root, V Elbow, V Ankle, V Dir, double Spread = 2.6, double Toe = 1);

    private static V[] Toes(Limb l)
    {
        var d = Unit(l.Dir); var n = P(-d.Y, d.X);
        return [l.Ankle + d * (2.0 * l.Toe) - n * l.Spread, l.Ankle + d * (2.6 * l.Toe), l.Ankle + d * (2.0 * l.Toe) + n * l.Spread];
    }

    private static void AddLimb(Mask m, Limb l, double k)
    {
        m.Capsule(l.Root, l.Elbow, 2.6 * k, 2.1 * k);
        m.Capsule(l.Elbow, l.Ankle, 2.1 * k, 1.7 * k);
        m.Ellipse(l.Ankle, 1.7, 1.7);
        foreach (var t in Toes(l)) { m.Capsule(l.Ankle, t, 0.8, 0.8); m.Ellipse(t, 1.25, 1.25); }
    }

    private static bool OnPad(double x, double y, Limb l) => Toes(l).Any(t => In(x, y, t, 1.3, 1.3));

    private sealed record Rig
    {
        public V[] Torso = [];   // hip .. neck
        public double[] TorsoR = [];
        public V[] Tail = [];    // tip .. hip
        public double[] TailR = [];
        public V Head;
        public Face Face = new();
        public Limb[] Near = [], Far = [];
        public bool TailOver;    // tail drawn on top with its own outline (curled up)
        public bool HeadLeft;    // head turned to face left (climb: looking away from the wall), drawn on top
    }

    private static readonly (double F, double V)[] BackSpots = [(0.04, -0.45), (0.2, -0.05), (0.32, -0.6), (0.48, -0.2), (0.62, -0.62), (0.78, -0.25), (0.92, -0.55)];
    private const double HeadRx = 9, HeadRy = 7.5;

    /// <summary>
    /// Cleans single-pixel bumps and notches off a mask so the painted outline runs smooth: drops pixels with at most one
    /// filled 4-neighbour and fills holes with at least three.
    /// </summary>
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

    private static void Union(Mask into, Mask m)
    {
        for (var y = 0; y < Mask.N; y++) for (var x = 0; x < Mask.N; x++) into.M[y, x] |= m.M[y, x];
    }

    private static Canvas Render(Rig r, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var torso = new Spine(r.Torso, r.TorsoR);
        var tail = new Spine(r.Tail, r.TailR);
        foreach (var l in r.Far)
        {
            var fm = new Mask(); AddLimb(fm, l, 0.9);
            c.Paint(fm, (x, y) => OnPad(x, y, l) ? 'C' : 'y');
        }
        var mT = new Mask(); torso.AddTo(mT);
        // the neck flares smoothly into the back of the head, so head and body read as one shape
        var neck = r.Torso[^1];
        var toHead = Unit(r.Head - neck);
        mT.Capsule(neck, r.Head - toHead * 3.5, r.TorsoR[^1], HeadRy - 1.2);
        var mTail = new Mask(); tail.AddTo(mTail);
        var mH = new Mask().Ellipse(r.Head, HeadRx, HeadRy);
        var mL = new Mask(); foreach (var l in r.Near) AddLimb(mL, l, 1);
        var all = new Mask();
        if (r.HeadLeft) mH = new Mask();
        foreach (var m in r.TailOver ? new[] { mT, mH, mL } : new[] { mT, mH, mL, mTail }) Union(all, m);
        Smooth(all);
        var spots = BackSpots.Select(s => torso.At(s.F, s.V)).ToArray();
        int hx = (int)Math.Round(r.Head.X), hy = (int)Math.Round(r.Head.Y);
        var line = Line(r.Face.Mouth);

        char TailCol(double x, double y)
        {
            var (i, v) = tail.Nearest(x, y);
            var fromHip = tail.Length - tail.S[i];
            if (v > 0.55) return 'C';
            if (fromHip > tail.Length - 2.5) return 'y';
            return fromHip > 3 && (fromHip - 3) % 6.5 < 2.4 ? 'B' : 'Y';
        }

        c.Paint(all, (x, y) =>
        {
            int cx = (int)x, cy = (int)y;
            if (mH.M[cy, cx]) return HeadCol(cx, cy, hx, hy, line);
            if (mT.M[cy, cx])
            {
                var (_, v) = torso.Nearest(x, y);
                if (v > 0.5) return 'W';
                if (v > 0.28) return 'C';
                return spots.Any(s => In(x, y, P(Math.Round(s.X), Math.Round(s.Y)), 1.65, 1.65)) ? 'B' : 'Y';
            }
            if (!r.TailOver && mTail.M[cy, cx]) return TailCol(x, y);
            return r.Near.Any(l => OnPad(x, y, l)) ? 'C' : 'Y';
        });
        if (r.TailOver) c.Paint(mTail, TailCol);
        if (r.HeadLeft) LeftHead(c, r.Head, r.Face, all);
        else Features(c, r.Head, r.Face);
        after?.Invoke(c);
    });

    /// <summary>Head skin: pale lower jaw under the mouth line, yellow above with a few brown spots.</summary>
    private static char HeadCol(int cx, int cy, int hx, int hy, (int X, int Y)[] line)
    {
        var dx = cx - hx; var dy = cy - hy;
        if (dx >= line[0].X && dy > Math.Round(LineY(line, dx)) + 1) return 'W';
        if (dx > line[^1].X && dy > line[^1].Y + 1) return 'W';
        return HeadSpots.Any(s => In(cx + 0.5, cy + 0.5, P(hx + Math.Round(s.X), hy + Math.Round(s.Y)), 1.2, 1.2)) ? 'B' : 'Y';
    }

    /// <summary>
    /// The head turned to face LEFT, centred on <paramref name="head"/>, with its own outline over whatever is below:
    /// drawn facing right on a scratch canvas at the mirrored spot, then flipped into place. Where the head's outline
    /// would cross the inside of <paramref name="body"/> (the climb's neck) it is left out, so the neck flows into the
    /// head without a seam.
    /// </summary>
    private static void LeftHead(Canvas c, V head, Face f, Mask body)
    {
        var mirrored = P(Mask.N - head.X, head.Y);
        var t = new Canvas();
        int hx = (int)Math.Round(mirrored.X), hy = (int)Math.Round(mirrored.Y);
        var line = Line(f.Mouth);
        var hm = new Mask().Ellipse(mirrored, HeadRx, HeadRy);
        t.Paint(hm, (x, y) => HeadCol((int)x, (int)y, hx, hy, line));
        Features(t, mirrored, f);
        for (var y = 0; y < Mask.N; y++)
            for (var x = 0; x < Mask.N; x++)
            {
                var mx = Mask.N - 1 - x;
                if (t.P[y, mx] == '.') continue;
                if (!hm.M[y, mx] && body.M[y, x]) continue; // the head's outline over the neck
                c.P[y, x] = t.P[y, mx];
            }
    }

    // ---- the standing / walking lizard -------------------------------------

    private sealed record G
    {
        public double Dx, Dy, Low, FrontUp, HeadUp, HeadDx, Breath, TailUp, TailCurl, TailWag, Long;
        public Face Face = new();
        public double HN = 18, HF = 23, FN = 42.5, FF = 46.5;  // ankle x: near/far hind, near/far fore
        public double HNL, HFL, FNL, FFL;                       // lift off the ground
        public bool Sprawl;                                     // legs flat out to the sides (lying down)
        public bool Air;                                        // legs spread in the air
        public double Reach, Flail;                             // air: legs reach down (0..1) or fling up (0..1)
    }

    private static Rig Build(G g)
    {
        // long, slim and low: a gently arched back, a neck that flows into a rounder-than-wide head, and a long tail that
        // tapers to a fine point near the left edge of the frame
        var by = 51.5 + g.Low + g.Dy;
        var hip = P(23 - g.Long * 1.2 + g.Dx, by);
        var mid = P(31 + g.Dx, by - 0.8 - g.FrontUp * 0.35);
        var sh = P(38.5 + g.Long * 1.2 + g.Dx, by - 0.7 - g.FrontUp * 0.8);
        var neck = P(43 + g.Long * 1.6 + g.Dx + g.HeadDx * 0.4, by - 2.8 - g.FrontUp - g.HeadUp * 0.4);
        var head = P(48.5 + g.Long * 1.7 + g.Dx + g.HeadDx, by - 7.5 - g.FrontUp - g.HeadUp);
        var b = g.Breath;
        var tail = new[]
        {
            P(3.5 - g.Long * 0.3 + g.Dx + g.TailCurl * 1.5, by - 1 - g.TailUp - g.TailCurl * 2.5 + g.TailWag),
            P(6.5 - g.Long * 0.6 + g.Dx, by + 2.2 - g.TailUp * 0.7 + g.TailWag * 0.6),
            P(11.5 - g.Long * 0.9 + g.Dx, by + 3.4 - g.TailUp * 0.35 + g.TailWag * 0.25),
            P(17 - g.Long * 1.1 + g.Dx, by + 2 - g.TailUp * 0.1),
            hip,
        };
        var ground = 62 + g.Dy;
        Limb Leg(V root, double ax, double lift, bool fore, double k)
        {
            if (g.Sprawl)
            {
                var a = P(ax, 59.6);
                var e = (root + a) * 0.5 + P(0, -2.2);
                return new Limb(root, e, a, fore ? P(1, 0.35) : P(-1, 0.35), 2.4);
            }
            if (g.Air)
            {
                var a = root + (fore ? P(7.5 - g.Reach * 2 + g.Flail * 2.5, 4.5 + g.Reach * 3 + g.Flail) : P(-7.5 + g.Reach * 2 - g.Flail * 3, 4.5 + g.Reach * 3 - g.Flail * 2)) * k;
                var e = (root + a) * 0.5 + P(0, -1.5);
                return new Limb(root, e, a, fore ? P(0.8, 0.6 + g.Reach) : P(-0.8, 0.6 + g.Reach), 2.4);
            }
            // elbows and knees stick out sideways-up like a real lizard's; a lifted foot swings with its toes leading
            var an = P(ax, ground - 3.6 - lift);
            var el = (root + an) * 0.5 + P(fore ? -3.2 : 3.2, -0.4 - lift * 0.3 - g.Low * 0.3);
            return new Limb(root, el, an, lift > 0.5 ? P(fore ? 0.6 : -0.6, 1) : P(0, 1));
        }
        var dx = g.Dx;
        return new Rig
        {
            Torso = [hip, mid, sh, neck],
            TorsoR = [4.9 + b * 0.3, 5.4 + b * 0.5, 5.0 + b * 0.3, 4.2],
            Tail = tail,
            TailR = [0.9, 1.9, 2.9, 3.9, 4.7 + b * 0.3],
            Head = head,
            Face = g.Face,
            Near = [Leg(hip + P(1, 2.5), g.HN + dx, g.HNL, false, 1), Leg(sh + P(0, 2.5), g.FN + dx, g.FNL, true, 1)],
            Far = [Leg(hip + P(2.5, 0.5), g.HF + dx, g.HFL, false, 0.85), Leg(sh + P(2, 0.5), g.FF + dx, g.FFL, true, 0.85)],
        };
    }

    private static Canvas Stand(G g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Render(Build(g), before, after);

    // ---- other rigs ----------------------------------------------------------

    /// <summary>Held up by the middle: body hangs down under the head, legs splay out, the tail dangles.</summary>
    private static Canvas Hang(double sway, Face face, V fore, V foreFar, V hind, V hindFar, double tailWag = 0) => Draw(c =>
    {
        // slim like the side view: a narrow body under the head and a long tail that tapers to a fine point as it
        // swings out and curls up at the bottom of the frame
        var head = P(35, 13);
        var neck = P(33.5, 20); var sh = P(32.5, 25.5); var mid = P(32 + sway * 0.3, 31.5); var hip = P(32 + sway * 0.6, 37.5);
        var rig = new Rig
        {
            Torso = [hip, mid, sh, neck],
            TorsoR = [4.4, 4.7, 4.3, 3.7],
            Tail = [P(47 + sway + tailWag * 2, 54 - tailWag), P(44 + sway * 0.9 + tailWag, 59.5), P(37.5 + sway * 0.8, 58.5), P(33.5 + sway * 0.7, 50), hip],
            TailR = [0.9, 1.9, 2.8, 3.6, 4.2],
            Head = head,
            Face = face,
            Near = [HangLimb(sh + P(1.5, 1), fore), HangLimb(hip + P(1.5, 0), hind)],
            Far = [HangLimb(sh + P(-1.5, 0), foreFar), HangLimb(hip + P(-1.5, -1), hindFar)],
        };
        var canvas = Render(rig);
        c.P = canvas.P;
    });

    private static Limb HangLimb(V root, V off)
    {
        var a = root + off * 1.4;
        var e = (root + a) * 0.5 + P(0, -1.8);
        return new Limb(root, e, a, Unit(off + P(0, 2)), 2.4);
    }

    private static Canvas Held(int i) => i switch
    {
        0 => Hang(-1, new Face(GEyes.Wide, GMouth.O), P(7, 4), P(-7, 3), P(6, 6), P(-6, 5), -0.5),
        1 => Hang(0, new Face(GEyes.Wide, GMouth.Flat), P(7, 2), P(-7, 5), P(6, 5), P(-6, 6), 0),
        2 => Hang(1, new Face(GEyes.Wide, GMouth.O), P(7, 5), P(-7, 2), P(6, 6), P(-6, 4), 0.5),
        _ => Hang(0, new Face(GEyes.Half, GMouth.Smile), P(6, 5), P(-6, 5), P(5, 6), P(-5, 6), 0),
    };

    /// <summary>Curled up on the belly with the tail wrapped round the front.</summary>
    private static Canvas Curl(double breath, double z) => Draw(c =>
    {
        var by = 55.5;
        var rig = new Rig
        {
            Torso = [P(22, by), P(29, by - 0.6 - breath * 0.3), P(36, by - 0.4), P(41, by - 1.5)],
            TorsoR = [5.0 + breath * 0.3, 5.5 + breath * 0.5, 5.1, 4.4],
            Tail = [P(44, 60.4), P(34, 61), P(24, 61), P(16, 59.8), P(14, 56.8), P(17.5, 54.5)],
            TailR = [1.4, 2.4, 3.2, 3.8, 4.2, 4.4],
            Head = P(46, 51),
            Face = new Face(GEyes.Closed, GMouth.Smile),
            TailOver = true,
            Near = [new Limb(P(38, 58), P(42, 58), P(46.5, 59.6), P(1, 0.3), 2.2)],
            Far = [],
        };
        var canvas = Render(rig, after: k => Zzz(k, 54, 33, z));
        c.P = canvas.P;
    });

    /// <summary>
    /// Front view for the turn strip, matching the slim side view: a smooth, gently wedge-shaped head no wider than the
    /// splayed front legs, eyes set high on its sides, the wide U smile, a narrow chest and the long tail tapering off
    /// to one side.
    /// </summary>
    private static Canvas Front(int look) => Draw(c =>
    {
        // splayed front legs behind, then the long tail curling out to one side and tapering to a point
        foreach (var s in new[] { -1, 1 })
        {
            var l = new Limb(P(32 + s * 4, 52), P(32 + s * 9.5, 53), P(32 + s * 13, 58.4), P(s * 0.35, 1), 2.4);
            var lm = new Mask(); AddLimb(lm, l, 1);
            Smooth(lm);
            c.Paint(lm, (x, y) => OnPad(x, y, l) ? 'C' : 'Y');
        }
        var tail = new Spine([P(54, 49), P(56, 55.5), P(51, 60), P(42, 60.5), P(35, 58.5)], [0.8, 1.5, 2.4, 3.1, 3.6]);
        var tm = new Mask(); tail.AddTo(tm);
        Smooth(tm);
        c.Paint(tm, (x, y) =>
        {
            var (i, _) = tail.Nearest(x, y);
            var fromBody = tail.Length - tail.S[i];
            return fromBody > 3 && (fromBody - 3) % 6 < 2.2 ? 'B' : 'Y';
        });
        var hc = P(32, 41); const double hrx = 11.5, hry = 8.6;
        // narrow chest with a pale belly, then the head over it with its own outline so the chin line reads
        var body = new Mask().Ellipse(P(32, 54), 6.8, 6);
        c.Paint(body, (x, y) => In(x, y, P(32, 57), 3.6, 4.5) ? 'W' : In(x, y, P(27.5, 54), 1.2, 1.2) || In(x, y, P(36.5, 54), 1.2, 1.2) ? 'B' : 'Y');
        var m = new Mask().Ellipse(hc, hrx, hry).Ellipse(P(32, 36.5), 8.5, 5.5);
        Smooth(m);
        c.Paint(m, (x, y) =>
        {
            if (y > 46.6 && In(x, y, P(32, 49), 8, 3)) return 'W'; // pale lower jaw, as on the side view
            return In(x, y, P(32, 33.5), 1.3, 1.2) || In(x, y, P(27.5, 35), 1, 1) || In(x, y, P(36.5, 35), 1, 1) ? 'B' : 'Y';
        });
        foreach (var ex in new[] { 21, 38 }) c.Stamp(ex + look, 35, ".KKK.", "KWWKK", "KWKKK", "KKKKK", ".KKK.");
        c.Set(30, 41, 'K'); c.Set(34, 41, 'K');
        // the wide U smile, corners turned up
        (int, int)[] smile = [(22, 42), (23, 43), (24, 44), (25, 44), (26, 45), (27, 45), (28, 46), (29, 46), (30, 46), (31, 46),
            (32, 46), (33, 46), (34, 46), (35, 46), (36, 45), (37, 45), (38, 44), (39, 44), (40, 43), (41, 42)];
        foreach (var (x, y) in smile) c.Set(x, y, 'K');
        c.Stamp(23, 41, "PP"); c.Stamp(39, 41, "PP");
    });

    // ---- strips --------------------------------------------------------------

    private static readonly double[] Wag8 = [0, 0.6, 1, 0.6, 0, -0.6, -1, -0.6];

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new G
            {
                Breath = i % 4 is 1 or 2 ? 1 : 0, TailWag = Wag8[i] * 0.8,
                Face = new Face(i == 6 ? GEyes.Closed : i is 5 or 7 ? GEyes.Half : GEyes.Open),
            });
    }

    private static IEnumerable<Canvas> Walk(double half, double lift, Func<int, Face> face, double low = 0, double tailUp = 0, double headUp = 0)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var hn = Step(p, 17, 62, half, lift); var ff = Step(p, 45, 62, half, lift);
            var hf = Step(p - 0.5, 22, 62, half, lift); var fn = Step(p - 0.5, 41, 62, half, lift);
            yield return Stand(new G
            {
                Face = face(i), Low = low, TailUp = tailUp, HeadUp = headUp + (i % 3 == 1 ? 0.6 : 0), Dy = i % 3 == 1 ? -0.6 : 0,
                TailWag = Sin(p) * 1.6,
                HN = hn.X, HNL = 62 - hn.Y, FF = ff.X, FFL = 62 - ff.Y, HF = hf.X, HFL = 62 - hf.Y, FN = fn.X, FNL = 62 - fn.Y,
            });
        }
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // tail wag and curl with a big grin
                for (var i = 0; i < 6; i++)
                    yield return Stand(new G
                    {
                        Dy = i % 2 == 1 ? -1.5 : 0, TailWag = i % 2 == 0 ? -2.5 : 2.5, TailCurl = i % 3 == 2 ? 2 : 1, TailUp = 1.5,
                        Face = new Face(GEyes.Happy, i == 3 ? GMouth.Smile : GMouth.Grin), HeadUp = i % 2 == 1 ? 1 : 0,
                    });
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G { HeadUp = i is 1 or 2 ? -3.5 : -3, Low = 1.5, TailUp = -0.5, Breath = i == 2 ? 0.8 : 0,
                        Face = new Face(i == 3 ? GEyes.Closed : GEyes.Sad, GMouth.Frown, Blush: false) });
                break;
            case "sleepy":
            {
                (double Up, GEyes E)[] nod = [(0, GEyes.Half), (-1, GEyes.Half), (-3.5, GEyes.Closed), (-1.5, GEyes.Half)];
                foreach (var (up, eyes) in nod)
                    yield return Stand(new G { HeadUp = up, Low = 1, Face = new Face(eyes, up < -3 ? GMouth.Flat : GMouth.Smile) });
                break;
            }
            case "excited": // lizard push-ups, tail swishing
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(new G
                    {
                        FrontUp = up ? 4 : 0.5, Low = up ? 1 : 0, HeadUp = up ? 0.5 : 0, TailWag = i % 4 < 2 ? -2 : 2, TailUp = 1,
                        FN = up ? 40 : 41, FF = up ? 44 : 45, Face = new Face(up ? GEyes.Wide : GEyes.Happy, GMouth.Grin),
                    });
                }
                break;
            case "grumpy": // puffed up, flat mouth, tail raised stiffly
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G { Breath = i == 1 ? 2 : 1.5, TailUp = 2.5, HeadDx = i == 2 ? -1 : 0, Low = -0.5,
                        Face = new Face(GEyes.Angry, GMouth.Flat, Blush: false) });
                break;
            case "scared": // flattened, eyes wide, tail raised and waving
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G { Low = 2, Dx = i % 2 == 0 ? 0 : -1, TailUp = 6, TailWag = i % 2 == 0 ? -2.5 : 2.5, TailCurl = 1,
                        Face = new Face(GEyes.Wide, GMouth.O, Blush: false) });
                break;
            case "curious":
                yield return Stand(new G { HeadUp = 1, Face = new Face(GEyes.Open, GMouth.Smile, GTongue.Flick) });
                yield return Stand(new G { FrontUp = 3, HeadUp = 2, HeadDx = 1, Face = new Face(GEyes.Wide) });
                yield return Stand(new G { FrontUp = 3, HeadUp = 2, HeadDx = 1, Face = new Face(GEyes.Wide, GMouth.Smile, GTongue.Flick) });
                yield return Stand(new G { HeadUp = 1, HeadDx = 1, Face = new Face(GEyes.Open) });
                break;
            case "lonely": // lying flat, chin down
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G { Sprawl = true, Low = 4, HeadUp = -3.5, Breath = i is 1 or 2 ? 0.6 : 0, HN = 13, HF = 17, FN = 46, FF = 49,
                        Face = new Face(i == 3 ? GEyes.Closed : GEyes.Sad, GMouth.Flat, Blush: false) });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    private static Canvas Sleep(double breath, double z) => Stand(new G
    {
        Sprawl = true, Low = 4, HeadUp = -3.5, Breath = breath, HN = 13, HF = 17, FN = 46, FF = 49, TailCurl = 0.5,
        Face = new Face(GEyes.Closed, GMouth.Smile),
    }, after: c => Zzz(c, 56, 30, z));

    /// <summary>Basking: propped up on straight front legs, belly and tail on the ground.</summary>
    private static Canvas Bask(Face face, double breath = 0, double tailCurl = 0) =>
        Stand(new G { Low = 2.5, FrontUp = 5, HeadUp = 1, FN = 40, FF = 44, Breath = breath, TailCurl = tailCurl, Face = face });

    private static Canvas Leap(double dy, double reach, double headUp, Face face, double tailUp, double flail = 0, double tailCurl = 0) =>
        Stand(new G { Air = true, Dy = dy, Reach = reach, Flail = flail, HeadUp = headUp, TailUp = tailUp, TailCurl = tailCurl, Long = 0.3, Face = face });

    private static IEnumerable<Canvas> Thrown()
    {
        // splayed like a little skydiver, legs flailing up and down and the tail whipping; upright, no full spin
        yield return Leap(-9, 0, 1, new Face(GEyes.Wide, GMouth.O, Blush: false), 4, 1, 1);
        yield return Leap(-8, 0.6, 2, new Face(GEyes.Squeeze, GMouth.O, Blush: false), -1, 0, 0);
        yield return Leap(-9, 0, 1, new Face(GEyes.Wide, GMouth.O, Blush: false), 5, 0.8, 2);
        yield return Leap(-8, 0.6, 0, new Face(GEyes.Squeeze, GMouth.O, Blush: false), 0, 0, 0);
    }

    /// <summary>
    /// The climb: body flat against the wall to the right (belly on the wall), toes splayed on the wall, diagonal legs
    /// stepping together, the tail trailing down. The head turns away from the wall to face out (left), so the big eye
    /// and the smile stay visible.
    /// </summary>
    private static Canvas Climbing(double p)
    {
        var s = Sin(p);
        var bob = 0.8 * Sin(2 * p + 0.25);
        var hip = P(48, 47 + bob); var mid = P(49, 39 + bob); var sh = P(49, 31 + bob); var neck = P(47.5, 25 + bob);
        var wag = Sin(p + 0.25);
        // wall feet: long toes splayed in a fan pressed flat on the wall, each ending in a round pad
        Limb WallLeg(V root, V ankle, double up, double knee) =>
            new(root, (root + ankle) * 0.5 + P(0.5, knee), ankle, P(0.25, up * 2.4), 3.3, 1.9);
        var rig = new Rig
        {
            Torso = [hip, mid, sh, neck],
            TorsoR = [4.9, 5.4, 5.0, 4.2],
            Tail = [P(35 + wag * 2.5, 61), P(39.5 + wag * 1.2, 59.5), P(43.5, 56.5), P(46.5, 52.5), hip],
            TailR = [0.9, 1.9, 2.9, 3.9, 4.7],
            Head = P(41.5, 17.5 + bob * 0.5),
            Face = new Face(GEyes.Open, GMouth.Smile),
            HeadLeft = true,
            // near fore and far hind step together, then the other diagonal
            Near = [WallLeg(sh + P(2, -1), P(56.5, sh.Y - 6 - 3 * s), -0.5, 2), WallLeg(hip + P(2, 1), P(56.5, hip.Y + 3 + 3 * s), 0.5, -3)],
            Far = [WallLeg(sh + P(1.5, 1), P(56, sh.Y - 1 + 3 * s), -0.4, 2), WallLeg(hip + P(1.5, 2), P(56, hip.Y + 8 - 3 * s), 0.4, -3)],
        };
        return Render(rig);
    }

    // mealworm for the eat strip: fat and bright golden with darker segment bands and a white highlight, so it reads at 1x
    private static void Worm(Canvas c, V a, V b)
    {
        var m = new Mask().Capsule(a, b, 2.2, 1.9);
        var d = b - a;
        c.Paint(m, (x, y) => ((x - a.X) * d.X + (y - a.Y) * d.Y) / Math.Max(1e-6, d.X * d.X + d.Y * d.Y) * 5 % 1 < 0.3 ? 'g' : In(x, y, V.Lerp(a, b, 0.35) + P(0, -1), 2.2, 0.7) ? 'W' : 'G');
    }

    private static IEnumerable<Canvas> Eat()
    {
        yield return Stand(new G { HeadUp = -2, HeadDx = 0.5, Face = new Face(GEyes.Wide, GMouth.Smile, GTongue.Flick) },
            after: c => Worm(c, P(51.5, 59.2), P(59.2, 59.8)));
        yield return Stand(new G { HeadUp = -4.5, HeadDx = 2, Long = 0.3, Face = new Face(GEyes.Squeeze, GMouth.Grin) },
            after: c => Worm(c, P(51.5, 59.2), P(59.2, 59.8)));
        yield return Stand(new G { HeadUp = 0, Face = new Face(GEyes.Happy, GMouth.Smile) },
            after: c => Worm(c, P(55, 49), P(59.5, 52.5)));
        yield return Stand(new G { HeadUp = 0.5, Breath = 0.6, Face = new Face(GEyes.Happy, GMouth.Smile) },
            after: c => Worm(c, P(55, 48.5), P(57.5, 50)));
        yield return Stand(new G { HeadUp = 0.5, Face = new Face(GEyes.Happy, GMouth.Grin) });
        yield return Stand(new G { HeadUp = 0.5, Face = new Face(GEyes.Happy, GMouth.Smile, GTongue.Lick) });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(4.5, 3.2, _ => new Face()),
        "held" => Enumerable.Range(0, 4).Select(Held),
        "idle_a" => // licks its own eye, as geckos do
        [
            Stand(new G { Face = new Face(GEyes.Open, GMouth.Smile, GTongue.Flick) }),
            Stand(new G { HeadUp = 0.5, Face = new Face(GEyes.Half, GMouth.Smile, GTongue.Eye) }),
            Stand(new G { HeadUp = 0.5, Face = new Face(GEyes.Closed, GMouth.Smile, GTongue.Eye) }),
            Stand(new G { Face = new Face(GEyes.Happy) }),
        ],
        "walk_a" => Walk(4.5, 3.2, i => new Face(GEyes.Open, GMouth.Smile, i is 1 or 4 ? GTongue.Flick : GTongue.None), headUp: 0.5),
        "run_a" => Walk(5.5, 4, i => new Face(GEyes.Open, i % 3 == 0 ? GMouth.Grin : GMouth.Smile), low: -0.5, tailUp: 3),
        "jump_a" =>
        [
            Leap(-5, 0, 2, new Face(GEyes.Wide, GMouth.Grin), 2),
            Leap(-8, 0, 1, new Face(GEyes.Happy, GMouth.Grin), 1),
            Leap(-7, 0.5, 0, new Face(GEyes.Open, GMouth.Smile), 0),
            Leap(-4, 1, -1, new Face(GEyes.Wide, GMouth.Smile), -1),
        ],
        "jump_ant" => [Stand(new G { Low = 1.5, TailUp = 1 }), Stand(new G { Low = 3, TailUp = 2, HeadUp = -1, Face = new Face(GEyes.Wide) })],
        "land" => [Stand(new G { Low = 3, Face = new Face(GEyes.Closed) }), Stand(new G { Low = 1 })],
        "land_hard" =>
        [
            Stand(new G { Sprawl = true, Low = 4, HeadUp = -3, HN = 12, HF = 16, FN = 47, FF = 50, Face = new Face(GEyes.Squeeze, GMouth.O, Blush: false) }),
            Stand(new G { Sprawl = true, Low = 3.5, HeadUp = -2, HN = 13, HF = 17, FN = 46, FF = 49, Face = new Face(GEyes.Squeeze, GMouth.Flat, Blush: false) }),
            Stand(new G { Low = 1, Face = new Face(GEyes.Half, GMouth.Smile) }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Bask(new Face(i == 4 ? GEyes.Closed : GEyes.Open), i is 2 or 3 ? 0.8 : 0)),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Bask(new Face(i is 2 or 3 ? GEyes.Happy : GEyes.Closed, GMouth.Smile, i == 3 ? GTongue.Lick : GTongue.None),
            i is 1 or 2 ? 0.6 : 0, i is 2 or 3 or 4 ? 1.5 : 0.5)),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Sleep(i is 2 or 3 or 4 ? 1 : 0, i / 5.0)),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Curl(i is 2 or 3 or 4 ? 1 : 0, i / 5.0)),
        "struggle_a" => new[] { -2.0, 2, -2, 2, -2, 1 }.Select((s, i) => Hang(s, new Face(i % 2 == 0 ? GEyes.Squeeze : GEyes.Wide, GMouth.O, Blush: false),
            i % 2 == 0 ? P(8, 0) : P(6, 7), i % 2 == 0 ? P(-6, 7) : P(-8, 0), i % 2 == 0 ? P(7, 3) : P(4, 8), i % 2 == 0 ? P(-4, 8) : P(-7, 3), s / 2)),
        "fidget_look" =>
        [
            Stand(new G()), Stand(new G { HeadUp = 1.5, FrontUp = 1 }),
            Stand(new G { HeadUp = 3, FrontUp = 2.5, Face = new Face(GEyes.Wide) }),
            Stand(new G { HeadUp = 3, FrontUp = 2.5, Face = new Face(GEyes.Wide, GMouth.Smile, GTongue.Flick) }),
            Stand(new G { HeadUp = 1.5, FrontUp = 1, Face = new Face(GEyes.Open) }), Stand(new G { Face = new Face(GEyes.Happy) }),
        ],
        "fidget_yawn" =>
        [
            Stand(new G { Face = new Face(GEyes.Half) }),
            Stand(new G { HeadUp = 1, Face = new Face(GEyes.Closed, GMouth.Flat) }),
            Stand(new G { HeadUp = 2, Breath = 0.8, Face = new Face(GEyes.Squeeze, GMouth.Yawn) }),
            Stand(new G { HeadUp = 2.5, Breath = 1, Face = new Face(GEyes.Squeeze, GMouth.Yawn) }),
            Stand(new G { HeadUp = 1, Face = new Face(GEyes.Closed, GMouth.Smile, GTongue.Lick) }),
            Stand(new G { Face = new Face(GEyes.Half) }),
        ],
        "fidget_stretch" =>
        [
            Stand(new G { Long = 0.5, HN = 15, FN = 43, Face = new Face(GEyes.Half) }),
            Stand(new G { Long = 1, Low = 1, HN = 13, HF = 18, FN = 45, FF = 49, Face = new Face(GEyes.Closed, GMouth.Smile) }),
            Stand(new G { Long = 1.4, Low = 1.5, HN = 12, HF = 17, FN = 46, FF = 50, HeadUp = 1, Face = new Face(GEyes.Squeeze, GMouth.Yawn) }),
            Stand(new G { Long = 1.4, Low = 1.5, HN = 12, HF = 17, FN = 46, FF = 50, HeadUp = 1, Face = new Face(GEyes.Squeeze, GMouth.Grin) }),
            Stand(new G { Long = 0.5, HN = 15, FN = 43, Face = new Face(GEyes.Happy, GMouth.Smile, GTongue.Lick) }),
            Stand(new G { Face = new Face(GEyes.Happy) }),
        ],
        "grabbed" => [Hang(0, new Face(GEyes.Wide, GMouth.O, Blush: false), P(8, 0), P(-8, 1), P(7, 3), P(-7, 4), 0),
            Hang(1, new Face(GEyes.Wide, GMouth.Flat), P(7, 3), P(-7, 3), P(6, 5), P(-6, 6), 0.5)],
        "dangling" => new[] { -1.5, 0, 1.5, 0 }.Select((s, i) => Hang(s, new Face(i == 3 ? GEyes.Closed : GEyes.Half, GMouth.Flat),
            P(5, 6), P(-5, 6), P(4, 7), P(-4, 7), s / 1.5)),
        "thrown" => Thrown(),
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown gecko animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the tail-wag grin.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
