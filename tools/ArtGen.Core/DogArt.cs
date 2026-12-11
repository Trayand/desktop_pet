// Small shiba-like dog (own generic design, drawn in code with the v3 cat's Mask/Canvas/AddLeg). Side view facing RIGHT
// (facesLeft = false), 3/4 head like the cat. Orange coat with white cheeks, muzzle, bib, belly and socks, pointy ears,
// black nose, a tail curled over the back and a red collar. Same 32 strip names, fps and loop flags as the v3 cat;
// the signature tail-wag bounce is idle_happy (and the happy action).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum DEyes { Open, Half, Closed, Happy, Wide, Sad, Angry, Squeeze }
internal enum DMouth { Smile, Open, Tongue, Chew, Flat, Yawn, Frown }

internal sealed record DFace(DEyes Eyes = DEyes.Open, DMouth Mouth = DMouth.Smile, bool EarsBack = false, double Turn = 0.8, bool EarsFlat = false);

public static class DogArt
{
    public const string PackDir = "assets/builtin-pack-dog";
    public const string DisplayName = "Dog";

    /// <summary>The 32 strips, in the cat's order.</summary>
    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);

    // ---- head --------------------------------------------------------------

    private static void Head(Canvas c, V h, DFace f)
    {
        var t = f.Turn;
        var side = t >= 0 ? 1.0 : -1.0;
        void Ear(double sx, char col)
        {
            var baseOut = h + new V(sx * 9.5, -3.5);
            var baseIn = h + new V(sx * 2.0, -8.0);
            var tip = f.EarsBack ? h + new V(sx * 8.0 - side * 5, -13.5) : h + new V(sx * 7.5 + side, -16);
            if (f.EarsFlat) // pinned flat against the back of the skull, tips pointing backwards past the head
            {
                var near = sx == side;
                baseOut = h + (near ? new V(side * 3, -10) : new V(-side * 2, -10.5));
                baseIn = h + (near ? new V(-side * 3, -10) : new V(-side * 8.5, -6.5));
                tip = h + (near ? new V(-side * 11, -16) : new V(-side * 16, -12));
            }
            Fill(c, new Mask().Triangle(baseOut, tip, baseIn), col);
            var mid = (baseOut + tip + baseIn) * (1 / 3.0);
            var inner = new Mask().Triangle(V.Lerp(mid, baseOut, 0.55), V.Lerp(mid, tip, 0.6), V.Lerp(mid, baseIn, 0.55));
            for (var y = 0; y < Mask.N; y++) for (var x = 0; x < Mask.N; x++) if (inner.M[y, x]) c.Set(x, y, 'C');
        }
        Ear(-side, 'O');
        Ear(side, 'o');

        var muzzle = h + new V(t * 9.5, 4.4);
        var skull = new Mask().Ellipse(h, 11.2, 9.8).Ellipse(muzzle, 6.6, 4.3);
        skull.Triangle(h + new V(-side * 10.5, -1), h + new V(-side * 13.5, 6), h + new V(-side * 5, 8.8)); // cheek ruff
        c.Paint(skull, (x, y) =>
        {
            if (In(x, y, muzzle, 6.7, 4.4)) return 'W';
            if (y > h.Y + 2.2 + Math.Abs(x - (h.X + t * 4)) * 0.12) return y > h.Y + 8.2 ? 'C' : 'W';
            return In(x, y, h + new V(side * 1.2, -0.8), 10.6, 9.4) ? 'O' : 'o';
        });

        var fx = h.X + t * 4.2;
        var ey = (int)Math.Round(h.Y) - 2;
        var eyes = new[] { (int)Math.Round(fx - 4.4) - 1, (int)Math.Round(fx + 4.2) - 1 };
        for (var k = 0; k < 2; k++)
        {
            var ex = eyes[k]; var right = k == 1;
            switch (f.Eyes)
            {
                case DEyes.Open: c.Stamp(ex, ey, "KWK", "KKK", "KKK", ".K."); break;
                case DEyes.Wide: c.Stamp(ex - 1, ey - 1, ".KKK.", "KWWKK", "KWKKK", "KKKKK", ".KKK."); break;
                case DEyes.Half: c.Stamp(ex, ey + 1, "KKK", "KKK", ".K."); break;
                case DEyes.Closed: c.Stamp(ex - 1, ey + 2, "K...K", ".KKK."); break;
                case DEyes.Happy: c.Stamp(ex - 1, ey + 1, ".KKK.", "K...K"); break;
                case DEyes.Sad:
                    c.Stamp(ex - 1, ey - 1, right ? "KK..." : "...KK");
                    c.Stamp(ex, ey + 1, "KWK", "KKK", ".K.");
                    break;
                case DEyes.Angry:
                    c.Stamp(ex - 1, ey - 1, right ? "...KK" : "KK...", right ? ".KK.." : "..KK.");
                    c.Stamp(ex, ey + 1, "KKK", "KKK", ".K.");
                    break;
                case DEyes.Squeeze:
                    c.Stamp(ex - 1, ey, right ? "...KK" : "KK...", right ? ".KK.." : "..KK.", right ? "...KK" : "KK...");
                    break;
            }
            if (f.Eyes is DEyes.Open or DEyes.Half or DEyes.Wide) c.Stamp(ex, ey - 3, "WW"); // shiba eyebrow dots
        }

        var nx = (int)Math.Round(muzzle.X + 3.4 * side); var ny = (int)Math.Round(muzzle.Y - 3.2);
        c.Stamp(nx - 2, ny, "KKKK", "KKKK", ".KK.");
        var mx = nx - 1; var my = ny + 3;
        switch (f.Mouth)
        {
            case DMouth.Smile: c.Stamp(mx - 3, my, "...K...", "K.K.K..", ".K.K..."); break;
            case DMouth.Flat: c.Stamp(mx - 2, my, "..K..", ".K.K."); break;
            case DMouth.Frown: c.Stamp(mx - 2, my, "..K..", ".KKK.", "K...K"); break;
            case DMouth.Open: c.Stamp(mx - 3, my, "...K...", "KKKKK..", "KPPPK..", ".KKK..."); break;
            case DMouth.Tongue: c.Stamp(mx - 3, my, "...K...", "KKKKK..", "KPPPK..", ".KPPK..", "..KK..."); break;
            case DMouth.Chew: c.Stamp(mx - 3, my, "...K...", ".KKK...", ".KPK..."); break;
            case DMouth.Yawn: c.Stamp(mx - 3, my, ".KKKKK.", "KKKKKKK", "KKPPPKK", "KPPPPPK", ".KKKKK."); break;
        }
        c.Stamp((int)Math.Round(fx - 8.6), (int)Math.Round(h.Y) + 3, "PP");
    }

    // ---- tail and collar ---------------------------------------------------

    private static List<V> Bezier(V p0, V p1, V p2, V p3)
    {
        var pts = new List<V>();
        for (var i = 0; i <= 16; i++)
        {
            var t = i / 16.0;
            var a = V.Lerp(p0, p1, t); var b = V.Lerp(p1, p2, t); var d = V.Lerp(p2, p3, t);
            pts.Add(V.Lerp(V.Lerp(a, b, t), V.Lerp(b, d, t), t));
        }
        return pts;
    }

    /// <summary>Bushy tail along a curve, orange outside, cream on the side facing <paramref name="inner"/>.</summary>
    private static void Tail(Canvas c, V p0, V p1, V p2, V p3, V inner, double r = 3.4)
    {
        var pts = Bezier(p0, p1, p2, p3);
        var m = new Mask().Path(pts, r, r * 0.7);
        c.Paint(m, (x, y) =>
        {
            var best = 0; var bd = double.MaxValue;
            for (var i = 0; i < pts.Count; i++)
            {
                var d = (pts[i].X - x) * (pts[i].X - x) + (pts[i].Y - y) * (pts[i].Y - y);
                if (d < bd) { bd = d; best = i; }
            }
            var q = pts[best];
            var toward = (x - q.X) * (inner.X - q.X) + (y - q.Y) * (inner.Y - q.Y) > 0.6;
            if (best >= 14) return 'W';
            return toward ? 'C' : best < 3 ? 'o' : 'O';
        });
    }

    /// <summary>Curled-over-the-back tail. wag shifts the curl sideways (-1..1).</summary>
    private static void CurlTail(Canvas c, V root, double wag)
    {
        var w = wag * 6.5;
        Tail(c, root, root + P(-7 + w * 0.3, -6), root + P(-2 + w, -17), root + P(6 + w * 1.2, -8),
            root + P(-1 + w * 0.6, -8));
    }

    /// <summary>Tail hanging low (sad) or tucked under the belly (scared).</summary>
    private static void LowTail(Canvas c, V root, bool tucked, double sway = 0)
    {
        if (tucked) Tail(c, root, root + P(-4, 8), root + P(4, 14), root + P(10 + sway, 12), root + P(4, 6), 3.0);
        else Tail(c, root, root + P(-6, 4), root + P(-9 + sway, 12), root + P(-7 + sway, 18), root + P(-2, 10), 3.1);
    }

    private static void Collar(Canvas c, V a, V b)
    {
        for (var y = 0; y < Mask.N; y++)
            for (var x = 0; x < Mask.N; x++)
            {
                if (c.P[y, x] is '.' or 'K') continue;
                var d = b - a;
                var len = d.X * d.X + d.Y * d.Y;
                var t = Math.Clamp(((x + 0.5 - a.X) * d.X + (y + 0.5 - a.Y) * d.Y) / len, 0, 1);
                var px = a.X + d.X * t - x - 0.5; var py = a.Y + d.Y * t - y - 0.5;
                if (Math.Sqrt(px * px + py * py) < 1.6) c.P[y, x] = (x + 0.5 - a.X) * d.Y - (y + 0.5 - a.Y) * d.X > 0.4 ? 'r' : 'R';
            }
        c.Stamp((int)Math.Round(b.X) - 1, (int)Math.Round(b.Y) + 1, "GG");
    }

    /// <summary>Collar on the neck at the top front of the chest.</summary>
    private static void NeckCollar(Canvas c, Torso t) => Collar(c, t.Chest + P(-2.5, -t.ChestR + 0.5), t.Chest + P(t.ChestR * 0.55, -t.ChestR * 0.35));

    // ---- body --------------------------------------------------------------

    private static void FarLeg(Canvas c, Leg l, double sock) => FarLeg(c, l, (_, y) => y > sock);

    private static void FarLeg(Canvas c, Leg l, Func<double, double, bool> isSock)
    {
        var m = new Mask(); CatParts.AddLeg(m, l, 0.88);
        c.Paint(m, (x, y) => isSock(x, y) ? 'C' : 'o');
        c.Ink((int)Math.Round(l.Paw.X + 2), (int)Math.Round(l.Paw.Y) - 2, 'K');
    }

    /// <summary>
    /// Sock along the leg rather than below a ground line (free poses: run, jump): the lower part of the shin and the paw,
    /// about as long as the standing socks.
    /// </summary>
    private static bool LegSock(Leg l, double x, double y)
    {
        var a = l.Knee; var b = l.Paw + P(0, -2.6);
        var d = b - a;
        var len = d.X * d.X + d.Y * d.Y;
        var t = len < 1e-9 ? 1 : Math.Clamp(((x - a.X) * d.X + (y - a.Y) * d.Y) / len, 0, 1);
        var px = a.X + d.X * t - x; var py = a.Y + d.Y * t - y;
        return (t >= 0.1 && px * px + py * py <= 4.5 * 4.5) || In(x, y, l.Paw + P(1.2, -2.0), 4.2, 2.8);
    }

    private static void Body(Canvas c, Torso t, double sock, params Leg?[] near) => Body(c, t, (_, y) => y > sock, near);

    private static void Body(Canvas c, Torso t, Func<double, double, bool> isSock, params Leg?[] near)
    {
        var m = new Mask();
        m.Ellipse(t.Hip, t.HipR, t.HipR * 0.95);
        m.Ellipse(t.Chest, t.ChestR, t.ChestR);
        m.Capsule(t.Hip, t.Mid, t.HipR * 0.92, t.MidR);
        m.Capsule(t.Mid, t.Chest, t.MidR, t.ChestR * 0.95);
        var torso = (bool[,])m.M.Clone();
        foreach (var l in near) if (l != null) CatParts.AddLeg(m, l, 0.95);
        var belly = Math.Max(t.Hip.Y + t.HipR, t.Chest.Y + t.ChestR);
        var bib = t.Chest + P(t.ChestR * 0.45, t.ChestR * 0.15);
        c.Paint(m, (x, y) =>
        {
            var onTorso = torso[(int)y, (int)x];
            if (!onTorso) return isSock(x, y) ? 'W' : 'O';
            if (In(x, y, bib, t.ChestR * 0.6, t.ChestR * 0.95)) return 'W';
            if (y > belly - 2.5) return 'C';
            if (y > belly - 5.5 + Math.Max(0, t.Hip.X + 4 - x) * 0.35) return 'W';
            return x < t.Hip.X + 2 && !In(x, y, t.Hip + P(1.6, -1.6), t.HipR, t.HipR * 0.95) ? 'o' : 'O';
        });
        foreach (var l in near) if (l != null) c.Ink((int)Math.Round(l.Paw.X + 2), (int)Math.Round(l.Paw.Y) - 2, 'K');
    }

    // ---- standing rig ------------------------------------------------------

    private sealed record Stand
    {
        public double Bob, HeadDx, HeadDy, Breath, Wag;
        public int Tail;          // 0 curl, 1 low, 2 tucked
        public bool NoCollar;     // eat: the head hides the neck, a lone red stripe on the back only adds noise
        public DFace Face = new();
        public double HindNear = 17, HindFar = 25, ForeNear = 38, ForeFar = 44;
        public double HindNearY = 63, HindFarY = 62, ForeNearY = 63, ForeFarY = 62;
    }

    private static readonly Torso StandTorso = new(P(20, 43), 8.8, P(28, 43.5), 8.2, P(36, 42), 9);

    private static Canvas Standing(Stand s) => Draw(c =>
    {
        var t = StandTorso.Move(0, s.Bob);
        t = t with { Mid = t.Mid + P(0, -s.Breath * 0.8), MidR = t.MidR + s.Breath * 0.6, ChestR = t.ChestR + s.Breath * 0.5 };
        var sock = 53 + s.Bob;
        if (s.Tail == 1) LowTail(c, t.Hip + P(-6, -3), false, s.Wag * 2);
        FarLeg(c, Leg.Hind(t.Hip + P(5, 2), s.HindFar, s.HindFarY), sock);
        FarLeg(c, Leg.Fore(t.Chest + P(3, 2), s.ForeFar, s.ForeFarY), sock);
        if (s.Tail == 2) LowTail(c, t.Hip + P(-4, 2), true, s.Wag);
        Body(c, t, sock, Leg.Hind(t.Hip + P(-1, 2), s.HindNear, s.HindNearY), Leg.Fore(t.Chest + P(0, 3), s.ForeNear, s.ForeNearY));
        CatParts.Haunch(c, t.Hip + P(0, 2), 7.5);
        if (s.Tail == 0) CurlTail(c, t.Hip + P(-5, -6), s.Wag);
        if (!s.NoCollar) NeckCollar(c, t);
        Head(c, P(43 + s.HeadDx, 26 + s.Bob * 0.5 + s.HeadDy), s.Face);
    });

    private static IEnumerable<Canvas> Idle()
    {
        double[] wag = [0, 0, 0.2, 0.4, 0.2, 0, -0.2, 0];
        for (var i = 0; i < 8; i++)
            yield return Standing(new Stand
            {
                Breath = i % 4 is 1 or 2 ? 1.4 : 0, HeadDy = i % 4 is 2 ? -1 : 0, Wag = wag[i],
                Face = new DFace(i == 5 ? DEyes.Closed : i is 4 or 6 ? DEyes.Half : DEyes.Open, i is 2 or 3 ? DMouth.Tongue : DMouth.Smile, i == 7),
            });
    }

    private static IEnumerable<Canvas> Walk(bool proud)
    {
        for (var i = 0; i < 8; i++)
        {
            var p = i / 8.0;
            var hn = Step(p, 17, 63, 6, 4); var fn = Step(p - 0.25, 39, 63, 6, 4);
            var hf = Step(p - 0.5, 22, 62, 6, 4); var ff = Step(p - 0.75, 43, 62, 6, 4);
            yield return Standing(new Stand
            {
                Bob = i % 4 is 1 or 2 ? -1.5 : 0, HeadDy = (i % 4 is 2 or 3 ? -1 : 0) - (proud ? 1 : 0),
                Wag = proud ? (i % 2 == 0 ? -1 : 1) : Sin(p * 2) * 0.6,
                HindNear = hn.X, HindNearY = hn.Y, ForeNear = fn.X, ForeNearY = fn.Y,
                HindFar = hf.X, HindFarY = hf.Y, ForeFar = ff.X, ForeFarY = ff.Y,
                Face = proud ? new DFace(i is 4 or 5 ? DEyes.Happy : DEyes.Open, DMouth.Tongue, Turn: 0.7)
                    : new DFace(DEyes.Open, i % 4 < 2 ? DMouth.Tongue : DMouth.Smile),
            });
        }
    }

    private static IEnumerable<Canvas> Wag() // signature: tail going, happy hop on the front paws
    {
        double[] wag = [-1, 1, -1, 1, -1, 1];
        double[] bob = [0, -1, -3, -2, 0, -1];
        double[] fore = [63, 62, 57, 58, 63, 62];
        for (var i = 0; i < 6; i++)
            yield return Standing(new Stand
            {
                Wag = wag[i], Bob = bob[i] * 0.5, HeadDy = bob[i], ForeNearY = fore[i], ForeFarY = fore[i] - 1,
                ForeNear = fore[i] < 60 ? 41 : 38, ForeFar = fore[i] < 60 ? 46 : 44,
                Face = new DFace(i is 2 or 3 ? DEyes.Happy : DEyes.Open, i % 2 == 0 ? DMouth.Tongue : DMouth.Open, Turn: 0.55),
            });
    }

    private static IEnumerable<Canvas> Eat() // head low in front of the chest, munching; the collar hides under the head
    {
        (double Dy, DEyes E, DMouth M)[] munch = [(13, DEyes.Closed, DMouth.Open), (15, DEyes.Closed, DMouth.Chew), (14, DEyes.Happy, DMouth.Tongue), (15, DEyes.Happy, DMouth.Chew)];
        var i = 0;
        foreach (var (dy, e, m) in munch)
            yield return Standing(new Stand { NoCollar = true, HeadDx = 6, HeadDy = dy, Wag = i++ % 2 == 0 ? -0.6 : 0.6, Face = new DFace(e, m, Turn: 0.55) });
    }

    // ---- free pose (run, jump, thrown) --------------------------------------

    private static Canvas Leap(Torso t, V head, V hf, V hn, V ff, V fn, DFace face, double wag = 0, bool haunch = true) => Draw(c =>
    {
        var farHind = Leg.Hind(t.Hip + P(4, 2), hf.X, hf.Y); var farFore = Leg.Fore(t.Chest + P(2, 2), ff.X, ff.Y);
        FarLeg(c, farHind, (x, y) => LegSock(farHind, x, y));
        FarLeg(c, farFore, (x, y) => LegSock(farFore, x, y));
        var nearHind = Leg.Hind(t.Hip + P(-1, 2), hn.X, hn.Y); var nearFore = Leg.Fore(t.Chest + P(-1, 3), fn.X, fn.Y);
        Body(c, t, (x, y) => LegSock(nearHind, x, y) || LegSock(nearFore, x, y), nearHind, nearFore);
        if (haunch) CatParts.Haunch(c, t.Hip + P(0, 1), 7.5);
        CurlTail(c, t.Hip + P(-5, -6), wag);
        NeckCollar(c, t);
        Head(c, head, face);
    });

    private static IEnumerable<Canvas> Run()
    {
        var face = new DFace(DEyes.Open, DMouth.Tongue, true, 0.8);
        yield return Leap(new(P(22, 44), 9.5, P(29, 40), 9, P(36, 46), 8.8), P(45, 34), P(35, 61), P(31, 63), P(29, 59), P(34, 58), face, -1);
        yield return Leap(new(P(20, 45), 9.5, P(29, 42), 8.6, P(39, 41), 8.8), P(46, 27), P(15, 62), P(10, 63), P(50, 53), P(53, 49), face, 0);
        yield return Leap(new(P(19, 37), 8.8, P(29, 38), 7.8, P(39, 35), 8.8), P(47, 24), P(11, 57), P(6, 54), P(54, 57), P(57, 51), face, 1);
        yield return Leap(new(P(19, 39), 9.2, P(28, 42), 8.2, P(37, 46), 8.8), P(46, 34), P(9, 49), P(6, 45), P(48, 62), P(45, 63), face, 0);
        yield return Leap(new(P(22, 40), 9.5, P(29, 40), 8.8, P(36, 47), 8.8), P(46, 37), P(22, 53), P(18, 50), P(35, 62), P(32, 63), face, -1);
        yield return Leap(new(P(23, 41), 9.5, P(29, 37), 9.2, P(36, 43), 8.8), P(46, 32), P(36, 57), P(32, 59), P(30, 54), P(35, 53), face, 1);
    }

    private static Canvas Crouch(double depth, double shake, DFace face) => Draw(c =>
    {
        var t = new Torso(P(19 + shake, 49 + depth * 0.3), 10, P(28 + shake, 49 + depth * 0.5), 9, P(37 + shake, 49 + depth * 0.5), 9);
        CurlTail(c, t.Hip + P(-4, -6), 0);
        FarLeg(c, Leg.Hind(t.Hip + P(4, 3), 27, 62, -6), 55);
        FarLeg(c, Leg.Fore(t.Chest + P(3, 2), 48, 62), 55);
        Body(c, t, 55, Leg.Hind(t.Hip + P(0, 3), 20, 63, -7), Leg.Fore(t.Chest + P(0, 2), 43, 63));
        CatParts.Haunch(c, t.Hip, 8.5);
        NeckCollar(c, t);
        Head(c, P(45 + shake, 35 + depth * 1.4), face);
    });

    /// <summary>
    /// idle_scared: rump low, back hunched, head pulled in below the shoulders with the ears pinned flat, and the tail
    /// clamped down around the rump and tucked forward under the belly (drawn over the haunch so it reads at 1x).
    /// <paramref name="shake"/> trembles the whole dog sideways; <paramref name="ticks"/> adds little shiver marks.
    /// </summary>
    private static Canvas Cower(double shake, DFace face, bool ticks) => Draw(c =>
    {
        var t = new Torso(P(20 + shake, 53), 9.5, P(27 + shake, 47.5), 9.5, P(36 + shake, 51), 8.5);
        FarLeg(c, Leg.Hind(t.Hip + P(4, 3), 29 + shake, 62, -6), 56);
        FarLeg(c, Leg.Fore(t.Chest + P(3, 2), 47 + shake, 62, 2), 56);
        Body(c, t, 56, Leg.Hind(t.Hip + P(1, 3), 24 + shake, 63, -6), Leg.Fore(t.Chest + P(1, 3), 42 + shake, 63, 2));
        CatParts.Haunch(c, t.Hip + P(0, 1), 8.5);
        var r = t.Hip;
        Tail(c, r + P(-8, -4), r + P(-14, 4), r + P(-4, 9.5), r + P(9, 6.5), r + P(-2, 2), 3.2);
        NeckCollar(c, t);
        Head(c, P(45 + shake, 43), face);
        if (!ticks) return;
        Ticks(c, (9, 36), (10, 37), (9, 39), (10, 40));       // shiver marks behind the back
        Ticks(c, (58, 31), (57, 32), (58, 34), (57, 35));     // and in front of the face
    });

    /// <summary>
    /// Motion ticks: light cores with a dark halo on the transparent pixels round them, so they read on both light and
    /// dark desktops (plain outline-coloured ticks vanished on dark ones).
    /// </summary>
    private static void Ticks(Canvas c, params (int X, int Y)[] pts)
    {
        foreach (var (x, y) in pts)
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                if (x + dx is >= 0 and < Canvas.N && y + dy is >= 0 and < Canvas.N && c.P[y + dy, x + dx] == '.') c.P[y + dy, x + dx] = 'K';
        foreach (var (x, y) in pts) c.Set(x, y, 'W');
    }

    private static IEnumerable<Canvas> Jump()
    {
        var air = new DFace(DEyes.Happy, DMouth.Tongue);
        yield return Crouch(3, 0, new DFace(DEyes.Open, DMouth.Smile, true));
        yield return Leap(new(P(20, 47), 9.5, P(27, 40), 8.6, P(35, 33), 8.8), P(44, 21), P(18, 61), P(13, 63), P(49, 38), P(51, 34), air, -1, false);
        yield return Leap(new(P(20, 39), 9.5, P(28, 35), 9, P(37, 39), 8.8), P(45, 27), P(28, 50), P(23, 52), P(46, 50), P(42, 52), air, 1);
        yield return Leap(new(P(20, 31), 9.5, P(28, 37), 8.6, P(35, 44), 8.8), P(45, 35), P(13, 43), P(9, 40), P(49, 60), P(46, 62), new DFace(DEyes.Open, DMouth.Open), 0, false);
    }

    /// <summary>
    /// Thrown: splayed like a little skydiver, all four legs flung out, ears back and tail streaming, flailing between
    /// frames; the body only rocks a little (no quarter-turn spin, so no rotated-pixel artifacts).
    /// </summary>
    private static Canvas Splay(double flail, double rock, double whip, DFace face) => Draw(c =>
    {
        var t = new Torso(P(21, 36 - rock), 9.2, P(29, 35), 8.4, P(37, 34 + rock), 8.6);
        var tail = t.Hip + P(-6, -3);
        Tail(c, tail, tail + P(-3, -6), tail + P(-3 + whip, -13), tail + P(1 + whip * 1.5, -18), tail + P(3, -9), 3.2);
        var farHind = new Leg(t.Hip + P(2, -1), t.Hip + P(-7, -5 - flail * 0.5), t.Hip + P(-14 - flail * 0.5, -4 - flail * 1.5));
        var farFore = new Leg(t.Chest + P(2, 0), t.Chest + P(11, -1 + flail * 0.5), t.Chest + P(19, 1 + flail * 1.5));
        FarLeg(c, farHind, (x, y) => LegSock(farHind, x, y));
        FarLeg(c, farFore, (x, y) => LegSock(farFore, x, y));
        var nearHind = new Leg(t.Hip + P(-1, 3), t.Hip + P(-8, 8 + flail), t.Hip + P(-13 + flail, 17 + flail));
        var nearFore = new Leg(t.Chest + P(0, 3), t.Chest + P(8, 9 - flail), t.Chest + P(13 - flail, 18 - flail));
        Body(c, t, (x, y) => LegSock(nearHind, x, y) || LegSock(nearFore, x, y), nearHind, nearFore);
        CatParts.Haunch(c, t.Hip + P(0, 1), 7.5);
        NeckCollar(c, t);
        Head(c, P(45, 22 + rock * 0.5), face);
    });

    private static IEnumerable<Canvas> Thrown()
    {
        yield return Splay(0, 0, -2, new DFace(DEyes.Wide, DMouth.Open, true, 0.5));
        yield return Splay(3, 1.2, 2, new DFace(DEyes.Squeeze, DMouth.Open, true, 0.5));
        yield return Splay(-1, 0, 3, new DFace(DEyes.Wide, DMouth.Yawn, true, 0.5));
        yield return Splay(2, -1.2, -1, new DFace(DEyes.Squeeze, DMouth.Open, true, 0.5));
    }

    // ---- sitting rig -------------------------------------------------------

    private sealed record Sit
    {
        public double HeadDx, HeadDy, Breath, Slump, Wag;
        public DFace Face = new(Turn: 0.6);
        public double? ScratchY;    // sit_b: near hind leg scratching behind the ear, 1 = stroke up, 0 = down
        public bool LowTail;
    }

    private static Canvas Sitting(Sit s) => Draw(c =>
    {
        var t = new Torso(P(23, 51), 11.5, P(29, 46 + s.Slump), 9.5 + s.Breath * 0.7, P(34, 40 + s.Slump), 8.8 + s.Breath * 0.5);
        FarLeg(c, Leg.Fore(t.Chest + P(5, 4), 43, 62), 52);
        if (s.LowTail) Tail(c, P(14, 55), P(8, 62), P(22, 63), P(34, 61), P(20, 57), 3.0);
        Body(c, t, 52, Leg.Fore(t.Chest + P(1, 5), 37, 63));
        if (s.ScratchY is null)
        {
            CatParts.Haunch(c, P(23, 53), 9.5, -0.7, 0.35);
            Fill(c, new Mask().Ellipse(P(29, 60.4), 6, 2.4), 'W');
            c.Ink(33, 61, 'K');
        }
        if (!s.LowTail) CurlTail(c, P(15, 46), s.Wag);
        NeckCollar(c, t);
        var h = P(39 + s.HeadDx, 25 + s.Slump * 1.3 + s.HeadDy);
        Head(c, h, s.Face);
        if (s.ScratchY is { } sy) ScratchLeg(c, h, sy);
    });

    /// <summary>
    /// sit_b: the near hind leg swings forward and up over the chest so the paw rubs the back of the head behind the ear.
    /// <paramref name="up"/> (0..1) is the scratch stroke: 1 = paw high behind the ear, 0 = paw low on the cheek; the
    /// strip alternates the two with little motion ticks so the scratching reads even at 1x.
    /// </summary>
    private static void ScratchLeg(Canvas c, V head, double up)
    {
        var hip = P(24, 52);
        var paw = head + P(-10.5 + up * 0.5, -1.5 - up * 4);
        var knee = P(37, 47 - up);
        var hock = P(34.5, 38 - up * 1.5);
        var leg = new Mask().Ellipse(hip, 8.5, 8).Capsule(hip + P(2, -1), knee, 5.5, 3.6).Capsule(knee, hock, 3.4, 2.5)
            .Capsule(hock, paw, 2.3, 2.1).Ellipse(paw, 3.0, 2.7);
        c.Paint(leg, (x, y) =>
        {
            if (In(x, y, paw, 3.4, 3.1)) return 'W';
            if (y < hock.Y - 2) return 'W'; // white sock from the hock up to the paw
            return In(x, y, hip + P(-1.5, -1.5), 8.2, 7.6) ? 'O' : x < hip.X ? 'o' : 'O';
        });
        c.Ink((int)Math.Round(paw.X) - 1, (int)Math.Round(paw.Y) - 2, 'K');
        c.Ink((int)Math.Round(paw.X) + 1, (int)Math.Round(paw.Y) - 2, 'K');
        // scratch ticks above and behind the paw
        var px = (int)Math.Round(paw.X); var py = (int)Math.Round(paw.Y);
        if (up > 0.5) Ticks(c, (px - 6, py - 4), (px - 5, py - 5), (px - 7, py), (px - 6, py - 1));
        else Ticks(c, (px - 6, py - 2), (px - 5, py - 3), (px - 6, py + 3), (px - 7, py + 2));
    }

    // ---- lying, curled and play bow ----------------------------------------

    private static Canvas Lying(double breath, double z, DFace face, bool zzz = true) => Draw(c =>
    {
        var t = new Torso(P(20, 53), 8.8, P(29, 54 - breath * 0.6), 7.6 + breath * 0.5, P(38, 54), 8);
        Tail(c, t.Hip + P(-6, 1), P(6, 56), P(6, 63), P(20, 61.5), P(14, 56), 3.2);
        var far = new Mask().Capsule(t.Chest + P(3, 2), P(55, 58.5), 2.7, 2.2).Ellipse(P(56, 58.6), 3.1, 1.8);
        Fill(c, far, 'C');
        Body(c, t, 70);
        CatParts.Haunch(c, t.Hip + P(1, 1), 7, -0.6, 0.15);
        Fill(c, new Mask().Ellipse(P(26, 60.5), 5.5, 2.2), 'W');
        c.Ink(30, 61, 'K');
        NeckCollar(c, t);
        Head(c, P(46, 49 + breath * 0.3), face);
        var near = new Mask().Capsule(t.Chest + P(3, 4), P(53, 61), 2.9, 2.3).Ellipse(P(54.5, 61), 3.4, 1.9);
        Fill(c, near, 'W');
        c.Ink(57, 61, 'K');
        if (zzz) Zzz(c, 54, 28, z);
    });

    private static Canvas Donut(double breath, double z, bool ear) => Draw(c =>
    {
        var body = new Mask().Ellipse(P(30, 52 - breath * 0.5), 19 + breath * 0.3, 10 + breath * 0.6).Ellipse(P(24, 55), 14, 8);
        c.Paint(body, (x, y) =>
        {
            if (y > 58.5) return 'C';
            if (y > 55 && x > 28) return 'W';
            return In(x, y, P(31, 50), 18, 9) ? 'O' : 'o';
        });
        CatParts.Haunch(c, P(21, 53), 8.5, -0.6, -0.05);
        Head(c, P(42, 52 - breath * 0.3), new DFace(DEyes.Closed, DMouth.Flat, !ear, 0.35));
        Tail(c, P(12, 51), P(6, 62), P(34, 63), P(51, 56), P(30, 56), 2.9);
        Zzz(c, 52, 28, z);
    });

    private static Canvas Bow(double k, DFace face, double wag) => Draw(c =>
    {
        var hip = V.Lerp(P(20, 44), P(18, 35), k);
        var chest = V.Lerp(P(36, 43), P(35, 53), k);
        var t = new Torso(hip, 9.2, V.Lerp(hip, chest, 0.5) + P(0, k), 7.8, chest, 8);
        var paw = 39 + 17 * k;
        FarLeg(c, Leg.Hind(hip + P(4, 3), 25, 62), 53);
        FarLeg(c, new Leg(chest + P(3, 2), V.Lerp(P(43, 54), P(48, 58), k), P(paw, 61)), 53);
        Body(c, t, 53, Leg.Hind(hip + P(-1, 3), 17, 63), new Leg(chest + P(0, 3), V.Lerp(P(39, 55), P(45, 59), k), P(paw - 4, 63)));
        CatParts.Haunch(c, hip + P(0, 2), 7.5);
        CurlTail(c, hip + P(-5, -6), wag);
        NeckCollar(c, t);
        Head(c, V.Lerp(P(43, 27), P(45, 39), k), face);
    });

    // ---- held under the front legs -----------------------------------------

    private static Canvas Hang(double kick, double wag, DFace face) => Draw(c =>
    {
        var chest = P(35, 33); var hip = P(33 + kick * 0.5, 47);
        var low = P(28 + kick * 0.6, 59);
        Tail(c, hip + P(-5, 3), P(24 + wag * 3, 55), P(20 + wag * 5, 57), P(17 + wag * 6, 52), P(22, 54), 3.0);
        FarLeg(c, new Leg(hip + P(4, 2), hip + P(6, 8), P(39 - kick, 62)), 53);
        FarLeg(c, new Leg(chest + P(4, -1), chest + P(9, -3), P(48, 26)), 99);
        var t = new Torso(hip, 8.5, V.Lerp(hip, chest, 0.5), 7.2, chest, 8);
        Body(c, t, 53, new Leg(hip + P(-2, 3), hip + P(-3, 9), low), new Leg(chest + P(2, 1), chest + P(8, 1), P(47, 31)));
        CatParts.Haunch(c, hip, 7, -0.35, 0.25);
        Collar(c, P(30, 27), P(37, 31));
        Head(c, P(37, 19), face);
    });

    private static IEnumerable<Canvas> Held()
    {
        yield return Hang(-2, -1, new DFace(DEyes.Wide, DMouth.Open, true, 0.6));
        yield return Hang(1, 1, new DFace(DEyes.Open, DMouth.Smile, false, 0.6));
        yield return Hang(3, -1, new DFace(DEyes.Open, DMouth.Tongue, false, 0.6));
        yield return Hang(0, 1, new DFace(DEyes.Happy, DMouth.Tongue, false, 0.6));
    }

    // ---- wall climb --------------------------------------------------------

    private static void WallLimb(Canvas c, V root, V knee, V paw, bool near)
    {
        var m = new Mask();
        m.Capsule(root, knee, near ? 3.8 : 3.4, 2.5);
        m.Capsule(knee, paw, 2.5, 2.1);
        m.Ellipse(paw, 2.3, 3.1);
        c.Paint(m, (_, _) => near ? 'W' : 'C');
        c.Ink((int)Math.Round(paw.X) + 1, (int)Math.Round(paw.Y), 'K');
    }

    /// <summary>Upright on a wall to the right, same convention and gait as the cat's climb.</summary>
    private static Canvas Climbing(double p) => Draw(c =>
    {
        var s = Sin(p);
        var bob = 0.8 * Sin(2 * p + 0.25);
        var hip = P(43, 48 + bob); var mid = P(44, 40 + bob); var chest = P(46, 32 + bob);
        var sway = Sin(p + 0.25);
        Tail(c, hip + P(-5, 2), P(31, 50 + sway * 2), P(26 + sway * 3, 41), P(33 + sway * 3, 38), P(32, 46), 3.1);
        var foreFar = P(56, 23 + 5 * s); var hindFar = P(56, 54 - 3 * s);
        var foreNear = P(57, 23 - 5 * s); var hindNear = P(57, 55 + 3 * s);
        V Knee(V root, V paw, double dx, double dy) => V.Lerp(root, paw, 0.5) + P(dx, dy);
        WallLimb(c, chest + P(2, 0), Knee(chest + P(2, 0), foreFar, 1, 2), foreFar, false);
        WallLimb(c, hip + P(5, 0), P(hip.X + 10, hip.Y - 5 + (54 - hindFar.Y) * 0.5), hindFar, false);
        var body = new Mask().Ellipse(hip, 9, 9.5).Ellipse(chest, 8.5, 8.5).Capsule(hip, mid, 8.5, 8).Capsule(mid, chest, 8, 8.2);
        c.Paint(body, (x, y) =>
        {
            if (x > mid.X + 4 - (y - 40) * 0.1) return x > mid.X + 7 ? 'C' : 'W';
            return (x - hip.X + 2) * (x - hip.X + 2) / 40 + (y - hip.Y) * (y - hip.Y) / 60 <= 1 || x > mid.X - 4 ? 'O' : 'o';
        });
        var h = P(41, 20 + bob * 0.5);
        Collar(c, h + P(-4, 8), h + P(3, 12));
        Head(c, h, new DFace(DEyes.Open, DMouth.Smile, false, 0.7));
        var knee = P(hip.X + 9, hip.Y - 4 + (hindNear.Y - 55) * 0.5);
        var thigh = new Mask().Ellipse(hip + P(3, 1), 6, 7.5).Capsule(hip + P(4, 0), knee, 4.5, 3.2).Capsule(knee, hindNear, 2.8, 2.3)
            .Ellipse(hindNear, 2.4, 3.2);
        c.Paint(thigh, (x, y) => y < hip.Y + 2 && x < hip.X + 6 ? 'O' : 'W');
        c.Ink((int)Math.Round(hindNear.X) + 1, (int)Math.Round(hindNear.Y), 'K');
        WallLimb(c, chest + P(1, 1), Knee(chest + P(1, 1), foreNear, 1, 2), foreNear, true);
    });

    // ---- front view (turn) -------------------------------------------------

    private static Canvas Front(double turn) => Draw(c =>
    {
        Tail(c, P(38, 50), P(50, 50), P(52, 36), P(45, 34), P(46, 42), 3.2);
        var body = new Mask().Ellipse(P(32, 46), 10.5, 11);
        CatParts.AddLeg(body, new Leg(P(27, 48), P(26, 55), P(25, 63)));
        CatParts.AddLeg(body, new Leg(P(37, 48), P(38, 55), P(38, 63)));
        c.Paint(body, (x, y) => In(x, y, P(32, 47), 6, 10) || y > 53 ? 'W' : 'O');
        for (var y = 56; y < 62; y++) c.Ink(32, y, 'K');
        Collar(c, P(25, 37), P(32, 39));
        Collar(c, P(39, 37), P(32, 39));
        Head(c, P(32, 26), new DFace(Turn: turn));
    });

    // ---- emotions ----------------------------------------------------------

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy":
                foreach (var f in Wag()) yield return f;
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Standing(new Stand
                    {
                        Tail = 1, Wag = i == 2 ? 1 : 0, HeadDy = i is 1 or 2 ? 9 : 7, HeadDx = 1,
                        Face = new DFace(i == 3 ? DEyes.Closed : DEyes.Sad, DMouth.Frown, true, 0.7),
                    });
                break;
            case "sleepy":
            {
                (double Dy, DEyes Ey, DMouth M)[] nod = [(0, DEyes.Half, DMouth.Flat), (2, DEyes.Half, DMouth.Flat), (5, DEyes.Closed, DMouth.Flat), (1, DEyes.Half, DMouth.Open)];
                foreach (var (dy, ey, m) in nod)
                    yield return Sitting(new Sit { HeadDy = dy, Slump = 2, Face = new DFace(ey, m, dy > 3, 0.6) });
                break;
            }
            case "excited": // play bow, then bounce
                yield return Bow(0.9, new DFace(DEyes.Wide, DMouth.Tongue, false, 0.6), -1);
                yield return Bow(1, new DFace(DEyes.Wide, DMouth.Open, false, 0.6), 1);
                yield return Standing(new Stand { Wag = -1, Bob = -3, HeadDy = -2, ForeNearY = 56, ForeFarY = 55, ForeNear = 42, ForeFar = 47, Face = new DFace(DEyes.Happy, DMouth.Tongue, Turn: 0.5) });
                yield return Standing(new Stand { Wag = 1, Bob = -1, HeadDy = -1, ForeNearY = 60, ForeFarY = 59, ForeNear = 40, ForeFar = 45, Face = new DFace(DEyes.Happy, DMouth.Open, Turn: 0.5) });
                yield return Bow(0.6, new DFace(DEyes.Wide, DMouth.Tongue, false, 0.6), -1);
                yield return Standing(new Stand { Wag = 1, Face = new DFace(DEyes.Open, DMouth.Tongue, Turn: 0.5) });
                break;
            case "grumpy":
                for (var i = 0; i < 4; i++)
                    yield return Sitting(new Sit
                    {
                        Slump = 2, LowTail = true, HeadDx = i == 2 ? -1 : 0,
                        Face = new DFace(DEyes.Angry, i == 1 ? DMouth.Frown : DMouth.Flat, true, i == 3 ? 0.9 : 0.25),
                    });
                break;
            case "scared":
                for (var i = 0; i < 4; i++)
                    yield return Cower(i % 2 == 0 ? 0 : 1, new DFace(DEyes.Wide, DMouth.Flat, true, 0.5, EarsFlat: true), i % 2 == 1);
                break;
            case "curious":
            {
                (double Dx, double Dy, double Turn, DEyes E)[] peek = [(1, 0, 0.6, DEyes.Open), (3, 3, 0.9, DEyes.Wide), (4, 4, 0.9, DEyes.Wide), (1, -2, 0.4, DEyes.Open)];
                foreach (var (dx, dy, turn, eyes) in peek)
                    yield return Standing(new Stand
                    {
                        HeadDx = dx, HeadDy = dy, Wag = dx > 2 ? 0.5 : 0, ForeNear = dx > 2 ? 42 : 38, ForeNearY = dx > 2 ? 60 : 63,
                        Face = new DFace(eyes, DMouth.Smile, false, turn),
                    });
                break;
            }
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Lying(i is 1 or 2 ? 1 : 0, 0, new DFace(i == 3 ? DEyes.Closed : DEyes.Sad, DMouth.Flat, true, i < 2 ? 0.2 : 0.45), false);
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    // ---- strip table -------------------------------------------------------

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(false),
        "held" => Held(),
        "idle_a" =>
        [
            Standing(new Stand { Face = new DFace(Turn: 0.3) }),
            Standing(new Stand { Wag = 0.5, Breath = 1.2, Face = new DFace(DEyes.Open, DMouth.Smile, Turn: 0.1) }),
            Standing(new Stand { Wag = -0.5, Face = new DFace(DEyes.Happy, DMouth.Tongue, Turn: 0.1) }),
            Standing(new Stand { Wag = 0.5, Breath = 1.2, Face = new DFace(DEyes.Closed, DMouth.Tongue, true, 0.3) }),
        ],
        "walk_a" => Walk(true),
        "run_a" => Run(),
        "jump_a" => Jump(),
        "jump_ant" => [Crouch(2, 0, new DFace(DEyes.Open, DMouth.Smile, true)), Crouch(4, 0, new DFace(DEyes.Wide, DMouth.Open, true))],
        "land" => [Crouch(5, 0, new DFace(DEyes.Closed, DMouth.Flat, true)), Crouch(2, 0, new DFace())],
        "land_hard" => [Crouch(7, 0, new DFace(DEyes.Squeeze, DMouth.Open, true)), Crouch(6, 0, new DFace(DEyes.Squeeze, DMouth.Frown, true)), Crouch(2, 0, new DFace(DEyes.Half, DMouth.Flat, true))],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Sitting(new Sit
        {
            Breath = i is 2 or 3 ? 1.5 : 0, Wag = i switch { 3 => 0.5, 4 => -0.5, _ => 0 },
            Face = new DFace(i == 1 ? DEyes.Closed : DEyes.Open, i is 3 or 4 ? DMouth.Tongue : DMouth.Smile, Turn: 0.6),
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Sitting(new Sit // scratches behind the ear with a hind leg
        {
            ScratchY = i % 2 == 0 ? 1 : 0, HeadDx = 2, HeadDy = i % 2 == 0 ? 4 : 5,
            Face = new DFace(i % 3 == 2 ? DEyes.Squeeze : DEyes.Happy, i % 2 == 0 ? DMouth.Tongue : DMouth.Open, false, 0.6),
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Lying(i is 2 or 3 or 4 ? 1.5 : 0, i / 5.0, new DFace(DEyes.Closed, DMouth.Flat, i != 5, 0.45))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Donut(i is 2 or 3 or 4 ? 1.5 : 0, i / 5.0, i == 5)),
        "struggle_a" => new[] { -3.0, 3, -2, 4, -3, 2 }.Select((k, i) =>
            Hang(k, i % 2 == 0 ? -1 : 1, new DFace(i % 3 == 0 ? DEyes.Squeeze : DEyes.Happy, i % 2 == 0 ? DMouth.Open : DMouth.Tongue, i % 2 == 0, 0.6))),
        "fidget_look" => new[] { 0.8, 0.3, -0.5, -0.8, -0.8, -0.3, 0.3, 0.8 }.Select((turn, i) => Standing(new Stand
        {
            HeadDx = turn < 0 ? -3 : 0, HeadDy = i is >= 2 and <= 4 ? -1 : 0, Wag = i % 2 * 0.3,
            Face = new DFace(DEyes.Open, DMouth.Smile, i is 3 or 4, turn),
        })),
        "fidget_yawn" =>
        [
            Sitting(new Sit { Face = new DFace(DEyes.Half, DMouth.Flat, Turn: 0.4) }),
            Sitting(new Sit { HeadDy = -1, Face = new DFace(DEyes.Closed, DMouth.Open, Turn: 0.4) }),
            Sitting(new Sit { HeadDy = -2, Breath = 1.5, Face = new DFace(DEyes.Squeeze, DMouth.Yawn, true, 0.4) }),
            Sitting(new Sit { HeadDy = -3, Breath = 2, Face = new DFace(DEyes.Squeeze, DMouth.Yawn, true, 0.4) }),
            Sitting(new Sit { HeadDy = -2, Breath = 1.5, Face = new DFace(DEyes.Squeeze, DMouth.Yawn, true, 0.4) }),
            Sitting(new Sit { Face = new DFace(DEyes.Half, DMouth.Tongue, Turn: 0.4) }),
        ],
        "fidget_stretch" =>
        [
            Bow(0.35, new DFace(DEyes.Half, DMouth.Flat), 0),
            Bow(0.75, new DFace(DEyes.Closed, DMouth.Flat), 0),
            Bow(1, new DFace(DEyes.Squeeze, DMouth.Open, true, 0.8), -0.5),
            Bow(1, new DFace(DEyes.Squeeze, DMouth.Yawn, true, 0.8), 0.5),
            Bow(1, new DFace(DEyes.Happy, DMouth.Smile), 0),
            Bow(0.4, new DFace(DEyes.Happy, DMouth.Tongue), 0),
        ],
        "grabbed" => [Hang(-1, 0, new DFace(DEyes.Wide, DMouth.Open, true, 0.6)), Hang(2, 1, new DFace(DEyes.Wide, DMouth.Frown, true, 0.6))],
        "dangling" => new[] { -2.0, 0, 2, 0 }.Select((k, i) => Hang(k * 0.5, k * 0.4, new DFace(i == 3 ? DEyes.Closed : DEyes.Half, DMouth.Flat, true, 0.6))),
        "thrown" => Thrown(),
        "turn" => [Front(0), Front(0.5)],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown dog animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants; happy and idle_happy are the tail-wag bounce.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
