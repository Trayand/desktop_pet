// White domestic goose (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union, binary
// alpha, palette chars). Side view facing RIGHT (facesLeft = false). A round white body with a perky tail, a long curved
// neck, a round head with a small dark eye, a cheeky brow and a smirk, an orange beak and orange webbed feet, and grey
// shading on the wings.
// Same 32 strip names, fps and loop flags as the v3 cat; species substitutes: a side-to-side waddle (walk), the honk
// with the neck stretched forward and the beak open (idle_happy, idle_excited; the excited honk flaps both wings), the
// hiss with the neck low and wings half up (idle_grumpy), a feather ruffle (idle_a), preening (sit_b), sleeping with the
// head tucked under a wing (sleep_a) or the neck curled on its back (sleep_b), pecking at corn (eat), wings spread when
// jumping and thrown (no spin), a front view with the beak (turn) and flapping up the wall with the feet paddling (climb).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum GsEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }
internal enum GsBrow { Cheeky, Angry, Sad, None }

public static class GooseArt
{
    public const string PackDir = "assets/builtin-pack-goose";
    public const string DisplayName = "Goose";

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

    /// <summary>Rotates a vector clockwise on screen by <paramref name="deg"/>.</summary>
    private static V Turn(V v, double deg)
    {
        double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
        return P(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    /// <summary>Rotates a point about <paramref name="c"/>; positive = counter-clockwise on screen (nose up).</summary>
    private static V Rot(V p, V c, double deg) => c + Turn(p - c, -deg);

    // ---- shared mask helpers (as on the gecko) ----------------------------------

    /// <summary>A smooth spine through control points (Catmull-Rom), radius per point, with normals.</summary>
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
                    R.Add(r[i] + (r[i + 1] - r[i]) * (3 - 2 * t) * t * t);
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

        public Mask AddTo(Mask m)
        {
            for (var i = 0; i + 1 < Pts.Count; i++) m.Capsule(Pts[i], Pts[i + 1], R[i], R[i + 1]);
            return m;
        }

        /// <summary>Nearest sample, its arc fraction, and the offset across the spine in radii (positive = right of travel).</summary>
        public (double F, double V) Nearest(double x, double y)
        {
            var best = 0; var bd = double.MaxValue;
            for (var i = 0; i < Pts.Count; i++)
            {
                var d = (Pts[i].X - x) * (Pts[i].X - x) + (Pts[i].Y - y) * (Pts[i].Y - y);
                if (d < bd) { bd = d; best = i; }
            }
            var o = (x - Pts[best].X) * N[best].X + (y - Pts[best].Y) * N[best].Y;
            return (S[best] / Math.Max(1e-9, Length), o / R[best]);
        }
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

    private static Mask Union(params Mask[] ms)
    {
        var all = new Mask();
        foreach (var m in ms)
            for (var y = 0; y < Mask.N; y++) for (var x = 0; x < Mask.N; x++) all.M[y, x] |= m.M[y, x];
        return all;
    }

    /// <summary>
    /// Paints a shape over the art: its outline is dark where it borders empty space and <paramref name="inner"/> (a softer
    /// line) where it lies over the body, so a wing on the side reads without a heavy line through the bird.
    /// </summary>
    private static void PaintOver(Canvas c, Mask m, char inner, Func<double, double, char> fill)
    {
        const int n = Mask.N;
        var edge = new List<(int, int)>();
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                if (m.M[y, x]) continue;
                if ((x > 0 && m.M[y, x - 1]) || (x < n - 1 && m.M[y, x + 1]) || (y > 0 && m.M[y - 1, x]) || (y < n - 1 && m.M[y + 1, x]))
                    edge.Add((x, y));
            }
        foreach (var (x, y) in edge) c.P[y, x] = c.P[y, x] is '.' or 'K' ? 'K' : inner;
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
                if (m.M[y, x]) c.P[y, x] = fill(x + 0.5, y + 0.5);
    }

    // ---- parts ---------------------------------------------------------------

    private sealed record Face(GsEyes Eyes = GsEyes.Open, double Open = 0, GsBrow Brow = GsBrow.Cheeky, bool Blush = true, bool Smirk = true);

    /// <summary>A wing: folded on the side (Lift raises the tips), or spread out from the shoulder at Angle.</summary>
    private sealed record Wing(bool Spread = false, double Angle = -120, double Lift = 0, double Len = 18);

    private static readonly Wing Folded = new();

    private static Wing Open(double angle, double len = 18) => new(true, angle, 0, len);

    /// <summary>A webbed foot at the ankle, toes pointing along <paramref name="deg"/> (0 = forward, flat on the ground).</summary>
    private static Mask Leg(V hip, V ankle, double deg)
    {
        var m = new Mask().Capsule(hip, ankle, 1.3, 1.05);
        V R(double x, double y) => ankle + Turn(P(x, y), deg);
        m.Triangle(R(-1.2, 1.9), R(5.6, 1.9), R(0.3, -0.7));
        m.Capsule(R(-0.5, 1.15), R(5.0, 1.35), 0.75, 0.75);
        return m;
    }

    private static (Mask M, Func<double, double, char> Col) SpreadWing(V sh, double deg, double len, bool far)
    {
        var d = Dir(deg);
        V n1 = P(-d.Y, d.X), n2 = P(d.Y, -d.X);
        var tr = -n1.X + n1.Y >= -n2.X + n2.Y ? n1 : n2; // the trailing edge faces back / down
        // the leading edge: a gently bowed arm from the shoulder over the wrist to the tip
        var wrist = sh + d * (len * 0.42) - tr * 1.4;
        var tip = sh + d * len + tr * 0.6;
        var arm = new Spine([sh, wrist, tip], [3.3, 3.2, 1.3]);
        var m = arm.AddTo(new Mask());
        // the flight feathers fan out behind it, longest at the hand, each ending in a round tip
        var feathers = new List<(V A, V B)>();
        for (var k = 0; k < 5; k++)
        {
            var t = 0.2 + k * 0.16;
            var a = arm.Pts[(int)Math.Round(t * (arm.Pts.Count - 1))];
            var fd = Unit(tr * (1.15 - t * 0.75) + d * (0.25 + t * 0.9));
            var b = a + fd * (6.2 + t * 1.6);
            feathers.Add((a, b));
            m.Capsule(a, b, 2.2, 1.45);
        }
        Smooth(m);
        int Nearest(double x, double y)
        {
            var best = 0; var bd = double.MaxValue;
            for (var i = 0; i < feathers.Count; i++)
            {
                var (a, b) = feathers[i]; var ab = b - a;
                var t = Math.Clamp(((x - a.X) * ab.X + (y - a.Y) * ab.Y) / (ab.X * ab.X + ab.Y * ab.Y), 0, 1);
                var dx = x - a.X - ab.X * t; var dy = y - a.Y - ab.Y * t;
                if (dx * dx + dy * dy < bd) { bd = dx * dx + dy * dy; best = i; }
            }
            return best;
        }
        char Col(double x, double y)
        {
            var o = (x - sh.X) * tr.X + (y - sh.Y) * tr.Y;
            if (o < 1.4) return far ? 'S' : 'W'; // the white coverts along the leading edge
            // between two feathers: a darker line so each feather reads
            var k = Nearest(x, y);
            if (Nearest(x + 1, y) != k || Nearest(x, y + 1) != k) return 's';
            return far ? 's' : 'S';
        }
        return (m, Col);
    }

    // ---- the standing goose rig ---------------------------------------------

    private sealed record G
    {
        public double Dx, Dy, Tilt, TailUp, Puff, Low;
        public V Head = P(45, 19.5);                 // head centre before Dx/Dy
        public double Bend = 1, BeakDeg = 6;
        public Face Face = new();
        public Wing Near = Folded, Far = Folded;
        public double NX = 34, FX = 27.5, NL, FL, NDeg, FDeg; // feet: ankle x, lift, toe angle
        public V? NA, FA;                             // absolute ankles (air, held, climb)
        public bool Sit, Tuck, HeadOver;              // Sit: legs hidden; Tuck: head under the wing; HeadOver: head drawn over the wing
        public V Shoulder = P(32.5, 41.5);            // spread wings start here (body frame)
    }

    private const double HeadRx = 5.4, HeadRy = 4.8;

    private static Canvas Stand(G g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Draw(c =>
    {
        before?.Invoke(c);
        var low = g.Low + (g.Sit ? 5 : 0);
        var pv = P(29, 47 + low);
        V T(V p) => Rot(p + P(0, low), pv, g.Tilt) + P(g.Dx, g.Dy);

        var body = new Spine(
            [T(P(11, 38.2 - g.TailUp)), T(P(16.5, 42.4 - g.TailUp * 0.4)), T(P(23.5, 46)), T(P(31, 47)), T(P(37.5, 45.3))],
            [1.0, 4.3 + g.Puff * 0.5, 8.3 + g.Puff, 9.1 + g.Puff, 7.4 + g.Puff]);
        var nb = T(P(38.5, 40.5));
        var head = g.Head + P(g.Dx, g.Dy);
        var d = head - nb; var u = Unit(d); var perp = P(u.Y, -u.X);
        var neck = new Spine([nb, V.Lerp(nb, head, 0.36) - perp * (g.Bend * 1.2), V.Lerp(nb, head, 0.72) + perp * (g.Bend * 1.4), head],
            [5.2, 3.8, 3.3, 3.6]);

        // beak: a chunky upper mandible and a slimmer lower one that drops open for the honk
        var bd = Dir(g.BeakDeg);
        var bb = head + bd * 3.6 + P(0, 0.5);
        var tipU = bb + Dir(g.BeakDeg - g.Face.Open * 16) * 6.4;
        var lb = bb + Turn(P(0, 1.1), g.BeakDeg);
        var tipL = lb + Dir(g.BeakDeg + g.Face.Open * 30) * 5.4;
        var mU = new Mask().Capsule(bb - bd * 1.2, tipU, 2.3, 0.95);
        var mL = new Mask().Capsule(lb - bd * 1.0, tipL, 1.5, 0.75);
        var mMouth = g.Face.Open > 0.15 ? new Mask().Triangle(bb + bd * 0.2, V.Lerp(bb, tipU, 0.8), V.Lerp(lb, tipL, 0.8)) : new Mask();
        var mH = new Mask().Ellipse(head, HeadRx, HeadRy);
        var mN = neck.AddTo(new Mask());
        var mB = body.AddTo(new Mask());

        // far side first: the far wing when spread, then the legs (the body covers their tops)
        if (g.Far.Spread)
        {
            var (fm, fc) = SpreadWing(T(g.Shoulder + P(-1.5, -1)), g.Far.Angle, g.Far.Len * 0.95, true);
            c.Paint(fm, fc);
        }
        if (!g.Sit)
        {
            var fa = g.FA ?? P(g.FX + g.Dx, 59.9 + g.Dy - g.FL);
            c.Paint(Leg(T(P(26.5, 51.5)), fa, g.FDeg), (_, _) => 'n');
            var na = g.NA ?? P(g.NX + g.Dx, 59.9 + g.Dy - g.NL);
            c.Paint(Leg(T(P(31, 52)), na, g.NDeg), (x, y) => In(x, y, na + Turn(P(3, 1.3), g.NDeg), 1.4, 0.5) ? 'n' : 'N');
        }

        var headBits = Union(mH, mU, mL, mMouth);
        var all = Union(mB, mN, headBits);
        Smooth(all);
        char Col(double x, double y)
        {
            int cx = (int)x, cy = (int)y;
            if (mU.M[cy, cx]) return 'N';
            if (mL.M[cy, cx]) return 'n';
            if (mMouth.M[cy, cx]) return 'p';
            if (mH.M[cy, cx] || mN.M[cy, cx]) return 'W';
            var (f, v) = body.Nearest(x, y);
            return f < 0.3 && v < -0.45 ? 'S' : v > 0.82 && f > 0.25 ? 'S' : 'W';
        }
        c.Paint(all, Col);

        // the near wing over the side of the body
        if (g.Near.Spread)
        {
            var (wm, wc) = SpreadWing(T(g.Shoulder), g.Near.Angle, g.Near.Len, false);
            PaintOver(c, wm, 's', wc);
        }
        else
        {
            var lift = g.Near.Lift + (g.Tuck ? 1.2 : 0);
            var w = new Spine(
                [T(P(37.2, 43.4 - lift * 0.6)), T(P(30.5, 43.4 - lift * 1.2)), T(P(22.5, 42.6 - lift * 2)), T(P(14.5, 39.8 - g.TailUp * 0.5 - lift * 3))],
                [3.0 + (g.Tuck ? 1 : 0), 5.1 + lift * 0.4, 4.1 + lift * 0.3, 0.9]);
            var wm = w.AddTo(new Mask());
            Smooth(wm);
            PaintOver(c, wm, 's', (x, y) =>
            {
                var (f, v) = w.Nearest(x, y);
                // white coverts in front; grey flight feathers behind a slanted, scalloped edge, with short feather lines
                var edge = 0.42 - v * 0.1 + 0.035 * Math.Sin(v * 7);
                if (f > edge && f < edge + 0.045) return 's';
                if (f > edge + 0.2 && Math.Abs(v - 0.1) < 0.13 && f < 0.9) return 's';
                return f > edge || v < -0.6 ? 'S' : 'W';
            });
        }
        if (g.HeadOver) PaintOver(c, headBits, 'K', Col);
        if (!g.Tuck) Features(c, head, g.BeakDeg, bb, tipU, lb, tipL, g.Face);
        after?.Invoke(c);
    });

    private static void Features(Canvas c, V head, double beakDeg, V bb, V tipU, V lb, V tipL, Face f)
    {
        var s = Math.Cos(beakDeg * Math.PI / 180) >= -0.1 ? 1 : -1; // which way the head looks
        int ex = (int)Math.Round(head.X + 0.9 * s), ey = (int)Math.Round(head.Y - 1.4);
        void St(int x, int y, params string[] rows)
        {
            if (s < 0) rows = rows.Select(r => new string(r.Reverse().ToArray())).ToArray();
            var w = rows.Max(r => r.Length);
            c.Stamp(s > 0 ? x : 2 * ex + 1 - x - w, y, rows);
        }
        void Brow(int x, int y, params string[] rows) // only on the white of the head, never floating above it
        {
            if (s < 0) rows = rows.Select(r => new string(r.Reverse().ToArray())).ToArray();
            var w = rows.Max(r => r.Length);
            var ox = s > 0 ? x : 2 * ex + 1 - x - w;
            for (var j = 0; j < rows.Length; j++)
                for (var i = 0; i < rows[j].Length; i++)
                    if (rows[j][i] != '.' && ox + i is >= 0 and < 64 && y + j is >= 0 and < 64 && c.P[y + j, ox + i] is 'W' or 'S')
                        c.P[y + j, ox + i] = 'K';
        }
        switch (f.Eyes)
        {
            case GsEyes.Open: St(ex - 1, ey - 1, ".KK.", "KKWK", "KKKK", ".KK."); break;
            case GsEyes.Wide: St(ex - 1, ey - 2, ".KK.", "KKWK", "KKKK", "KKKK", ".KK."); break;
            case GsEyes.Half: St(ex - 1, ey, "KKKK", "KKKK", ".KK."); break;
            case GsEyes.Angry: St(ex - 1, ey, "KKKK", "KKWK", ".KK."); break;
            case GsEyes.Closed: St(ex - 1, ey + 1, "K..K", ".KK."); break;
            case GsEyes.Happy: St(ex - 1, ey, ".KK.", "K..K"); break;
            case GsEyes.Squeeze: St(ex - 1, ey - 1, "KK..", "..KK", "KK.."); break;
        }
        var lift = f.Eyes == GsEyes.Wide ? 1 : 0; // the wide eye is a row taller
        switch (f.Brow)
        {
            case GsBrow.Cheeky: Brow(ex - 3, ey - 3 - lift, "KK..", "..K."); break; // a low, smug brow
            case GsBrow.Angry: Brow(ex - 2, ey - 3 - lift, "K..", ".KK"); break;
            case GsBrow.Sad: Brow(ex - 2, ey - 3 - lift, "..K", "KK."); break;
        }
        if (f.Blush) St(ex - 2, ey + 3, "PP");
        // the line between the mandibles; with Smirk its back end turns up into the cheek
        var line = new List<V>();
        if (f.Open <= 0.15)
        {
            var mid = V.Lerp(bb, lb, 0.55);
            if (f.Smirk) line.Add(mid - Dir(beakDeg) * 1.6 + P(0, -1.1));
            line.Add(mid - Dir(beakDeg) * 0.6);
            line.Add(V.Lerp(mid, V.Lerp(tipU, tipL, 0.5), 0.75));
            for (var i = 1; i < line.Count; i++)
            {
                var a = line[i - 1]; var b = line[i];
                var n = (int)Math.Ceiling(Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)));
                for (var k = 0; k <= n; k++)
                {
                    var p = V.Lerp(a, b, (double)k / Math.Max(1, n));
                    c.Ink((int)Math.Round(p.X - 0.5), (int)Math.Round(p.Y - 0.5), 'K');
                }
            }
        }
        var nos = bb + Dir(beakDeg) * 2.4 + Turn(P(0, -1.0), beakDeg);
        c.Ink((int)Math.Floor(nos.X), (int)Math.Floor(nos.Y), 'n');
    }

    // ---- other views -----------------------------------------------------------

    /// <summary>Front view for the turn strip: round white body, the neck up, the head with both eyes and the beak toward us.</summary>
    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var sx in new[] { -1, 1 })
        {
            var a = P(32 + sx * 5, 58.6);
            var leg = new Mask().Capsule(P(32 + sx * 4.5, 52), a, 1.3, 1.1).Triangle(a + P(-3.4, 3.2), a + P(3.4, 3.2), a + P(0, -0.8))
                .Capsule(a + P(-2.8, 2.5), a + P(2.8, 2.5), 0.8, 0.8);
            c.Paint(leg, (x, y) => y > a.Y + 1.4 && Math.Abs(x - a.X) is > 0.9 and < 1.6 ? 'n' : 'N');
        }
        var body = new Mask().Ellipse(P(32, 47), 12.6, 10.8);
        var neck = new Mask().Capsule(P(32, 40), P(32 + look * 0.5, 25), 5.4, 4.2);
        var head = new Mask().Ellipse(P(32 + look, 20.5), 6.8, 6);
        var all = Union(body, neck, head);
        Smooth(all);
        c.Paint(all, (x, y) => body.M[(int)y, (int)x] && !neck.M[(int)y, (int)x] && Math.Abs(x - 32) > 9.8 ? 'S' : 'W');
        // the wings folded on both sides, grey tips
        foreach (var sx in new[] { -1, 1 })
        {
            var w = new Mask().Ellipse(P(32 + sx * 8.4, 49), 3.2, 7.4);
            PaintOver(c, w, 's', (_, y) => y > 51.5 ? 'S' : 'W');
        }
        var bx = 32 + look;
        var beak = new Mask().Ellipse(P(bx, 24.8), 3.8, 3.0);
        PaintOver(c, beak, 'K', (_, y) => y > 25.8 ? 'n' : 'N');
        foreach (var (x, y) in new[] { (-3, 25), (-2, 26), (-1, 26), (0, 26), (1, 26), (2, 26), (3, 25), (4, 24) }) c.Set(bx + x, y, 'K'); // the smirk, up on one side
        c.Set(bx - 1, 23, 'n'); c.Set(bx + 1, 23, 'n');
        foreach (var ex in new[] { bx - 6, bx + 3 }) c.Stamp(ex, 18, ".KK.", "KKWK", "KKKK", ".KK.");
        c.Stamp(bx + 3, 15, ".KK", "K.."); // one raised, cheeky brow
        c.Stamp(bx - 7, 23, "PP"); c.Stamp(bx + 6, 23, "PP");
    });

    // ---- strips --------------------------------------------------------------

    private static G Honk(double open, GsEyes eyes = GsEyes.Happy) => new()
    {
        Head = P(51, 28.5), BeakDeg = -14, Bend = 0.2, Tilt = -3, Dx = -2.5,
        Face = new Face(eyes, open),
    };

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Stand(new G
            {
                Puff = i % 4 is 1 or 2 ? 0.4 : 0, TailUp = i % 4 == 2 ? 0.8 : 0,
                Head = P(45, 19.5 + (i is 3 or 4 ? 0.6 : 0)),
                Face = new Face(i == 6 ? GsEyes.Closed : i is 5 or 7 ? GsEyes.Half : GsEyes.Open),
            });
    }

    /// <summary>The waddle: the body rocks nose-up and nose-down onto the stepping foot and bobs, the tail swings.</summary>
    private static IEnumerable<Canvas> Walk(double half, double lift, Func<int, Face> face, double rock = 5, double headFwd = 0, double lean = 0,
        bool flap = false)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var n = Step(p, 34.5, 0, half, lift); var f = Step(p - 0.5, 28, 0, half, lift);
            var bob = Math.Abs(Sin(p));
            yield return Stand(new G
            {
                Face = face(i), Tilt = rock * Sin(p) - lean, Dy = -bob * 0.9, TailUp = Sin(p) * 1.6,
                Head = P(45 + headFwd + Sin(2 * p) * 0.9, 19.5 + bob * 0.6 + headFwd * 0.6),
                NX = n.X, NL = -n.Y, FX = f.X, FL = -f.Y, NDeg = n.Y < 0 ? 20 : 0, FDeg = f.Y < 0 ? 20 : 0,
                Near = flap ? Open(i % 2 == 0 ? -150 : -120, 15) : Folded, Far = flap ? Open(i % 2 == 0 ? -125 : -100, 15) : Folded,
            });
        }
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // the honk: neck stretched forward, beak open, tail wagging
                for (var i = 0; i < 6; i++)
                {
                    var g = Honk(i is 1 or 2 or 4 ? 1 : 0.1, i is 1 or 4 ? GsEyes.Happy : GsEyes.Open);
                    yield return Stand(g with { TailUp = i % 2 == 0 ? 1.5 : -0.5, Dy = i is 2 or 4 ? -1 : 0, Near = new Wing(Lift: i is 1 or 2 ? 1 : 0.4) });
                }
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Head = P(46.5, 33 + (i is 1 or 2 ? 1 : 0)), BeakDeg = 40, Bend = -0.5, TailUp = -1.5, Tilt = -2,
                        Face = new Face(i == 3 ? GsEyes.Closed : GsEyes.Half, 0, GsBrow.Sad, false, false),
                    });
                break;
            case "sleepy":
            {
                (double Y, GsEyes E)[] nod = [(21, GsEyes.Half), (23, GsEyes.Half), (27, GsEyes.Closed), (24, GsEyes.Half)];
                foreach (var (y, eyes) in nod)
                    yield return Stand(new G { Head = P(45, y), BeakDeg = 6 + (y - 21) * 4, Bend = 1 + (y - 21) * 0.2, Puff = 0.5,
                        Face = new Face(eyes, 0, GsBrow.None) });
                break;
            }
            case "excited": // a honk with both wings flapping and little hops
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 0;
                    yield return Stand(Honk(up ? 1 : 0.5, up ? GsEyes.Wide : GsEyes.Happy) with
                    {
                        Dy = up ? -2 : 0, NL = up ? 0 : 0, Near = Open(up ? -140 : -100, 17), Far = Open(up ? -115 : -80, 16), TailUp = up ? 2 : 0,
                    });
                }
                break;
            case "grumpy": // the hiss: neck low and forward, beak open, wings half up
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Head = P(51 + (i == 2 ? 1 : 0), 39), BeakDeg = 4, Bend = -0.6, Tilt = -6, Dx = -2.5, Puff = 0.6,
                        Near = new Wing(Lift: i % 2 == 0 ? 1.8 : 1.2), TailUp = 1,
                        Face = new Face(GsEyes.Angry, i is 1 or 2 ? 0.7 : 0.4, GsBrow.Angry, false),
                    });
                break;
            case "scared": // neck pulled in tall, leaning back, eyes wide
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Head = P(41 + (i % 2), 18), BeakDeg = 10, Bend = 1.6, Tilt = 6, Dx = -1 + (i % 2) * 0.6, TailUp = -1,
                        Near = new Wing(Lift: 0.6), Face = new Face(GsEyes.Wide, 0.3, GsBrow.Sad, false, false),
                    });
                break;
            case "curious": // neck up and forward, head bobbing
                yield return Stand(new G { Head = P(47, 17), BeakDeg = 0 });
                yield return Stand(new G { Head = P(50, 16), BeakDeg = 10, Bend = 0.4, Face = new Face(GsEyes.Wide) });
                yield return Stand(new G { Head = P(51, 18), BeakDeg = 18, Bend = 0.3, Face = new Face(GsEyes.Wide, 0.3) });
                yield return Stand(new G { Head = P(47, 17.5), BeakDeg = 4, Face = new Face(GsEyes.Open) });
                break;
            case "lonely": // sitting with the neck low and the head down
                for (var i = 0; i < 4; i++)
                    yield return Stand(new G
                    {
                        Sit = true, Head = P(46, 40 + (i is 1 or 2 ? 0.8 : 0)), BeakDeg = 35, Bend = -0.4, Puff = i is 1 or 2 ? 0.5 : 0,
                        Face = new Face(i == 3 ? GsEyes.Closed : GsEyes.Half, 0, GsBrow.Sad, false, false),
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    private static Canvas Air(double dy, Wing near, Wing far, Face face, double tuck, double headY = 21, double beak = 0) => Stand(new G
    {
        Dy = dy, Near = near, Far = far, Face = face, Head = P(47, headY), BeakDeg = beak, Bend = 0.6,
        NA = P(31 - tuck * 2, 59 + dy - tuck * 3.5), FA = P(26 - tuck * 2, 58.5 + dy - tuck * 3.5), NDeg = 25 + tuck * 25, FDeg = 25 + tuck * 25,
    });

    /// <summary>In flight: the neck stretched ahead, the feet trailing under the tail.</summary>
    private static Canvas Aloft(double dy, Wing near, Wing far) => Stand(new G
    {
        Dy = dy, Near = near, Far = far, Head = P(50, 31), BeakDeg = 4, Bend = 0.2,
        NA = P(20, 54 + dy), FA = P(17, 52.5 + dy), NDeg = 165, FDeg = 165,
    });

    private static IEnumerable<Canvas> Thrown()
    {
        // wings spread wide and flapping, legs dangling, honking; upright, no spin
        var f = new Face(GsEyes.Wide, 1, GsBrow.None, false);
        yield return Air(-8, Open(165, 20), Open(-60, 19), f, -0.4, 20, -20);
        yield return Air(-7, Open(-170, 20), Open(-85, 19), f with { Eyes = GsEyes.Squeeze }, -0.6, 21, -15);
        yield return Air(-8, Open(150, 20), Open(-50, 19), f, -0.4, 20, -20);
        yield return Air(-7, Open(-175, 20), Open(-75, 19), f with { Eyes = GsEyes.Squeeze, Open = 0.6 }, -0.6, 21, -10);
    }

    /// <summary>Held up round the middle: the body tips tail-down, the legs dangle, the wings do the rest.</summary>
    private static Canvas Hold(double sway, Face face, Wing near, Wing far, double kick = 0, double headDx = 0) => Stand(new G
    {
        Tilt = 64 + sway * 3, Dx = 4 + sway, Dy = -5, Head = P(38 + headDx + sway, 19), BeakDeg = 8, Bend = 0.5, Face = face, Near = near, Far = far,
        NA = P(39.5 + sway + kick, 56 - kick * 0.8), FA = P(35.5 + sway - kick, 55.5 + kick * 0.8), NDeg = 85 - kick * 12, FDeg = 85 + kick * 12,
        TailUp = -1, Shoulder = P(33, 43),
    });

    private static Canvas Climbing(double p)
    {
        var s = Sin(p);
        var up = s > 0;
        return Stand(new G
        {
            Tilt = 72, Dx = 12, Dy = -1 + Math.Abs(s) * -1.2, Head = P(36.5, 9.5 + s * 0.6), BeakDeg = -8, Bend = 0.7,
            Face = new Face(GsEyes.Open, 0),
            Near = Open(up ? -170 : 165, 17), Far = Open(up ? -130 : -100, 15), Shoulder = P(34, 42),
            // feet paddling flat against the wall to the right, one up, one down
            NA = P(56.8, 46 + s * 3.5), FA = P(56, 53 - s * 3.5), NDeg = -90, FDeg = -90,
        });
    }

    // corn kernels on the ground for the eat strip, bright so they read at 1x
    private static void Corn(Canvas c, params (int X, int Y)[] at)
    {
        foreach (var (x, y) in at) c.Stamp(x - 1, y - 1, ".KK.", "KGGK", "KGgK", ".KK.");
    }

    private static IEnumerable<Canvas> Eat()
    {
        (int, int)[] three = [(49, 59), (54, 59), (59, 59)];
        (int, int)[] two = [(54, 59), (59, 59)];
        (int, int)[] one = [(59, 59)];
        G peck(double hx, double hy) => new() { Head = P(hx, hy), BeakDeg = 75, Bend = -1.2, Tilt = -10, Dx = -3 };
        yield return Stand(new G { Head = P(47, 21), BeakDeg = 25, Face = new Face(GsEyes.Wide) }, c => Corn(c, three));
        yield return Stand(peck(49.4, 48.3) with { Face = new Face(GsEyes.Closed, 0, GsBrow.Cheeky) }, c => Corn(c, two));
        yield return Stand(new G { Head = P(47, 22), BeakDeg = 10, Face = new Face(GsEyes.Happy, 0.4) }, c => Corn(c, two));
        yield return Stand(peck(54.4, 48.3) with { Face = new Face(GsEyes.Closed, 0, GsBrow.Cheeky) }, c => Corn(c, one));
        yield return Stand(new G { Head = P(47, 22), BeakDeg = 10, Face = new Face(GsEyes.Happy, 0.4) }, c => Corn(c, one));
        yield return Stand(new G { Head = P(46, 20), BeakDeg = 4, Face = new Face(GsEyes.Happy) });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(4, 3, _ => new Face()),
        "held" => Enumerable.Range(0, 4).Select(i => Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 },
            new Face(i == 3 ? GsEyes.Half : GsEyes.Wide, i is 0 or 2 ? 0.5 : 0, GsBrow.Sad, false, false),
            new Wing(Lift: 0.6), Folded, i % 2 == 0 ? 0.8 : -0.8)),
        "idle_a" => // a feather ruffle: puffs up, shakes the tail and the wing, settles with a smug blink
        [
            Stand(new G { Puff = 0.8, TailUp = 1.5, Near = new Wing(Lift: 1), Face = new Face(GsEyes.Half) }),
            Stand(new G { Puff = 1.3, TailUp = -1, Tilt = 2, Near = new Wing(Lift: 2), Head = P(44, 20), Face = new Face(GsEyes.Squeeze, 0, GsBrow.None) }),
            Stand(new G { Puff = 1.3, TailUp = 2.5, Tilt = -2, Near = new Wing(Lift: 1.5), Head = P(46, 20), Face = new Face(GsEyes.Squeeze, 0, GsBrow.None) }),
            Stand(new G { Face = new Face(GsEyes.Happy) }),
        ],
        "walk_a" => Walk(4, 3, i => new Face(i is 2 or 5 ? GsEyes.Happy : GsEyes.Open), headFwd: 2),
        "run_a" => Walk(5.5, 4, i => new Face(GsEyes.Wide, i % 3 == 0 ? 0.8 : 0.3, GsBrow.Angry), rock: 3, headFwd: 5, lean: 6, flap: true),
        "fly" =>
        [
            Aloft(-6, Open(-115, 19), Open(-85, 18)), Aloft(-7, Open(-162, 19), Open(-125, 18)),
            Aloft(-9, Open(140, 18), Open(115, 17)), Aloft(-7, Open(-162, 19), Open(-125, 18)),
        ],
        "glide" => [Aloft(-7, Open(-143, 22), Open(-108, 20)), Aloft(-7, Open(-151, 22), Open(-116, 20))],
        "jump_a" =>
        [
            Air(-5, Open(-115), Open(-90), new Face(GsEyes.Wide, 0.6), 0.6, 20, -10),
            Air(-8, Open(-150), Open(-115), new Face(GsEyes.Happy, 1, GsBrow.None), 1, 20, -14),
            Air(-7, Open(-120), Open(-95), new Face(GsEyes.Open), 0.8, 21, 0),
            Air(-4, Open(-160), Open(-130), new Face(GsEyes.Wide), 0.2, 22, 10),
        ],
        "jump_ant" => [Stand(new G { Low = 1.5, Head = P(45, 23), Bend = 1.4, Near = new Wing(Lift: 0.6) }),
            Stand(new G { Low = 3, Head = P(46, 27), Bend = 1.6, Tilt = -4, Near = new Wing(Lift: 1.4), Face = new Face(GsEyes.Wide) })],
        "land" => [Stand(new G { Low = 2.5, Head = P(46, 25), Puff = 0.6, Near = new Wing(Lift: 1), Face = new Face(GsEyes.Closed) }), Stand(new G { Low = 0.8 })],
        "land_hard" =>
        [
            Stand(new G { Sit = true, Low = 0.5, Head = P(50, 46), BeakDeg = 20, Bend = -1, Tilt = -6, Near = Open(-170, 17), Far = Open(-20, 15),
                Face = new Face(GsEyes.Squeeze, 0.5, GsBrow.None, false, false) }),
            Stand(new G { Sit = true, Head = P(48, 35), BeakDeg = 20, Bend = -0.3, Near = new Wing(Lift: 1.5), Face = new Face(GsEyes.Squeeze, 0, GsBrow.Sad, false, false) }),
            Stand(new G { Low = 1, Head = P(45, 22), Face = new Face(GsEyes.Half) }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(new G { Sit = true, Head = P(45, 24 + (i is 2 or 3 ? 0.6 : 0)), Puff = i is 2 or 3 ? 0.5 : 0,
            Face = new Face(i == 4 ? GsEyes.Closed : GsEyes.Open) })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => i is 0 or 5
            ? Stand(new G { Sit = true, Head = P(45, 24), Face = new Face(i == 0 ? GsEyes.Open : GsEyes.Happy) })
            : Stand(new G // preening: the head turned back, nibbling along the wing
            {
                Sit = true, HeadOver = true, Head = P(i % 2 == 0 ? 36 : 34, 35 + (i % 2)), BeakDeg = i % 2 == 0 ? 150 : 165, Bend = -1.2,
                Near = new Wing(Lift: i % 2 == 0 ? 0.6 : 1.2), Face = new Face(GsEyes.Closed, 0, GsBrow.None),
            })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Stand(new G // head tucked under the wing
        {
            Sit = true, Tuck = true, Head = P(36, 37.5), Bend = -0.5, BeakDeg = 170, Puff = i is 2 or 3 or 4 ? 0.6 : 0, Near = new Wing(Lift: 1.5),
        }, after: c => Zzz(c, 50, 30, i / 5.0))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(new G // neck curled back, head resting on its back
        {
            Sit = true, HeadOver = true, Head = P(33, 36.5), Bend = -2.4, BeakDeg = 170, Puff = i is 2 or 3 or 4 ? 0.6 : 0,
            Face = new Face(GsEyes.Closed, 0, GsBrow.None),
        }, after: c => Zzz(c, 50, 30, i / 5.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Hold(i % 2 == 0 ? -1 : 1,
            new Face(i % 2 == 0 ? GsEyes.Squeeze : GsEyes.Wide, 1, GsBrow.Angry, false), Open(i % 2 == 0 ? -170 : 150, 16), Open(i % 2 == 0 ? -100 : -60, 15),
            i % 2 == 0 ? 1.5 : -1.5, i % 2 == 0 ? 1 : -1)),
        "fidget_look" =>
        [
            Stand(new G()), Stand(new G { Head = P(48, 18), BeakDeg = 0, Bend = 0.6 }),
            Stand(new G { Head = P(50, 16), BeakDeg = -6, Bend = 0.3, Face = new Face(GsEyes.Wide) }),
            Stand(new G { Head = P(42, 18), BeakDeg = 12, Bend = 1.6, Face = new Face(GsEyes.Open) }),
            Stand(new G { Head = P(49, 19), BeakDeg = 4, Bend = 0.5, Face = new Face(GsEyes.Wide) }), Stand(new G { Face = new Face(GsEyes.Happy) }),
        ],
        "fidget_yawn" =>
        [
            Stand(new G { Face = new Face(GsEyes.Half) }),
            Stand(new G { Head = P(44, 18), BeakDeg = -10, Face = new Face(GsEyes.Closed, 0.3, GsBrow.None) }),
            Stand(new G { Head = P(43, 17), BeakDeg = -25, Puff = 0.6, Face = new Face(GsEyes.Squeeze, 1, GsBrow.None) }),
            Stand(new G { Head = P(43, 16.5), BeakDeg = -28, Puff = 0.8, Near = new Wing(Lift: 1), Face = new Face(GsEyes.Squeeze, 1, GsBrow.None) }),
            Stand(new G { Head = P(44, 18.5), BeakDeg = 0, Face = new Face(GsEyes.Closed, 0, GsBrow.None) }),
            Stand(new G { Face = new Face(GsEyes.Half) }),
        ],
        "fidget_stretch" =>
        [
            Stand(new G { Near = new Wing(Lift: 1), Face = new Face(GsEyes.Half) }),
            Stand(new G { Head = P(47, 18), Near = Open(-150, 16), Far = Open(-125, 15), Face = new Face(GsEyes.Closed, 0, GsBrow.None) }),
            Stand(new G { Head = P(48, 17), BeakDeg = -8, Near = Open(-125, 19), Far = Open(-100, 18), Tilt = 3, Face = new Face(GsEyes.Squeeze, 0.8, GsBrow.None) }),
            Stand(new G { Head = P(48, 17), BeakDeg = -8, Near = Open(-120, 19), Far = Open(-95, 18), Tilt = 3, Face = new Face(GsEyes.Squeeze, 0.5, GsBrow.None) }),
            Stand(new G { Near = new Wing(Lift: 1.2), Face = new Face(GsEyes.Happy) }),
            Stand(new G { Face = new Face(GsEyes.Happy) }),
        ],
        "grabbed" => [Hold(0, new Face(GsEyes.Wide, 1, GsBrow.None, false), Open(-150, 15), Open(-100, 14), 1),
            Hold(0.5, new Face(GsEyes.Wide, 0.3, GsBrow.Sad, false, false), new Wing(Lift: 1.5), Folded, -1)],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Hold(s, new Face(i == 3 ? GsEyes.Closed : GsEyes.Half, 0, GsBrow.Sad, false, false),
            Folded, Folded, s * 0.4)),
        "thrown" => Thrown(),
        "turn" => [Front(0), Front(1)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown goose animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the honk.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor, PetPack.FlightStrips);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants(), PetPack.FlightStrips);
}
