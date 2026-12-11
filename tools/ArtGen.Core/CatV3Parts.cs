// Anatomy of the v3 cat (own art, drawn in code). Side view, facing RIGHT (facesLeft = false); the head is a 3/4 view
// whose "turn" goes from 1 (looking ahead, right) through 0 (at the viewer) to -1 (looking back).
namespace ArtGen.Core;

internal enum Eyes { Open, Half, Closed, Happy, Wide, Tiny, Angry, Sad, Squeeze, Sparkle }
internal enum Mouth { Normal, Smile, Frown, Open, Yawn, Hiss, Tongue }
internal enum Ears { Up, Back, Flat, Droop, Twitch }

internal sealed record Face(Eyes Eyes = Eyes.Open, Mouth Mouth = Mouth.Normal, Ears Ears = Ears.Up, double Turn = 1, int Look = 0);

/// <summary>Torso as three circles: hip (rear), middle (spine arch) and chest (front).</summary>
internal sealed record Torso(V Hip, double HipR, V Mid, double MidR, V Chest, double ChestR)
{
    public Torso Move(double dx, double dy) =>
        this with { Hip = Hip + new V(dx, dy), Mid = Mid + new V(dx, dy), Chest = Chest + new V(dx, dy) };
}

/// <summary>A leg from its joint inside the torso over a knee to the paw (Paw.Y = underside of the paw).</summary>
internal sealed record Leg(V Root, V Knee, V Paw)
{
    public static Leg Fore(V root, double pawX, double pawY = 63, double bend = 0) =>
        new(root, new V((root.X + pawX) / 2 + bend, (root.Y + pawY) / 2), new V(pawX, pawY));

    public static Leg Hind(V root, double pawX, double pawY = 63, double bend = -3) =>
        new(root, new V((root.X + pawX) / 2 + bend, (root.Y + pawY) / 2 + 1), new V(pawX, pawY));
}

internal static class CatParts
{
    private static bool In(double x, double y, V c, double rx, double ry) =>
        (x - c.X) * (x - c.X) / (rx * rx) + (y - c.Y) * (y - c.Y) / (ry * ry) <= 1;

    public static void AddLeg(Mask m, Leg l, double thick = 1)
    {
        m.Capsule(l.Root, l.Knee, 4.2 * thick, 2.7 * thick);
        m.Capsule(l.Knee, l.Paw + new V(0, -2.6), 2.7 * thick, 2.3 * thick);
        m.Ellipse(l.Paw + new V(1.2, -2.0), 3.6, 2.1);
    }

    private static void Toes(Canvas c, Leg l)
    {
        var x = (int)Math.Round(l.Paw.X + 2); var y = (int)Math.Round(l.Paw.Y) - 2;
        c.Ink(x, y, 'K');
    }

    public static void FarLeg(Canvas c, Leg l)
    {
        var m = new Mask(); AddLeg(m, l, 0.92);
        c.Paint(m, (_, _) => 'C');
        Toes(c, l);
    }

    /// <summary>Torso and near legs share one outline; calico patches travel with the hip and the spine.</summary>
    public static void Body(Canvas c, Torso t, params Leg?[] near)
    {
        var m = new Mask();
        m.Ellipse(t.Hip, t.HipR, t.HipR * 0.95);
        m.Ellipse(t.Chest, t.ChestR, t.ChestR);
        m.Capsule(t.Hip, t.Mid, t.HipR * 0.92, t.MidR);
        m.Capsule(t.Mid, t.Chest, t.MidR, t.ChestR * 0.95);
        var torso = (bool[,])m.M.Clone();
        foreach (var l in near) if (l != null) AddLeg(m, l);
        var rump = t.Hip + new V(-2, -t.HipR * 0.55);
        var saddle = V.Lerp(t.Mid, t.Chest, 0.45) + new V(0, -t.MidR * 0.8);
        var belly = Math.Max(t.Hip.Y + t.HipR, t.Chest.Y + t.ChestR);
        c.Paint(m, (x, y) =>
        {
            var onTorso = torso[(int)y, (int)x];
            if (onTorso && In(x, y, rump, t.HipR * 1.15, t.HipR * 0.85)) return In(x, y, rump + new V(0, -2), t.HipR * 1.15, t.HipR * 0.85) ? 'O' : 'o';
            if (onTorso && In(x, y, saddle, 7.5, 6)) return 'D';
            return onTorso && y > belly - 3.5 ? 'C' : 'W';
        });
        foreach (var l in near) if (l != null) Toes(c, l);
    }

    /// <summary>Curved line that separates the thigh from the belly.</summary>
    public static void Haunch(Canvas c, V centre, double r, double from = 0.02, double to = 0.5)
    {
        for (var a = from * Math.PI; a <= to * Math.PI; a += 0.06)
            c.Ink((int)(centre.X + Math.Cos(a) * r), (int)(centre.Y + Math.Sin(a) * r), 'K');
    }

    /// <summary>Tail along a smooth curve through p0 (root), p1, p2 (controls) and p3 (tip). puff makes it bristle.</summary>
    public static void Tail(Canvas c, V p0, V p1, V p2, V p3, double r = 3.0, bool puff = false)
    {
        var pts = new List<V>();
        for (var i = 0; i <= 14; i++)
        {
            var t = i / 14.0;
            var a = V.Lerp(p0, p1, t); var b = V.Lerp(p1, p2, t); var d = V.Lerp(p2, p3, t);
            pts.Add(V.Lerp(V.Lerp(a, b, t), V.Lerp(b, d, t), t));
        }
        var m = new Mask();
        if (!puff) m.Path(pts, r, r * 0.82);
        else
        {
            m.Path(pts, r + 1.6, r + 1.2);
            for (var i = 3; i < pts.Count; i += 2)
            {
                var d = pts[i] - pts[i - 1];
                var len = Math.Max(0.01, Math.Sqrt(d.X * d.X + d.Y * d.Y));
                var n = new V(-d.Y / len, d.X / len); var u = new V(d.X / len, d.Y / len);
                foreach (var s in new[] { -1.0, 1.0 })
                    m.Triangle(pts[i] + n * (s * (r + 0.5)) - u * 2, pts[i] + n * (s * (r + 4.2)) + u * 1.5, pts[i] + n * (s * (r + 0.5)) + u * 2.5);
            }
        }
        c.Paint(m, (x, y) =>
        {
            var best = 0; var bd = double.MaxValue;
            for (var i = 0; i < pts.Count; i++)
            {
                var d = (pts[i].X - x) * (pts[i].X - x) + (pts[i].Y - y) * (pts[i].Y - y);
                if (d < bd) { bd = d; best = i; }
            }
            return best >= 11 ? 'D' : best is 5 or 6 ? 'o' : 'O';
        });
    }

    public static void Head(Canvas c, V h, Face f)
    {
        var t = f.Turn;
        var side = t >= 0 ? 1.0 : -1.0;

        // Ears: near ear (orange) trails the face, far ear (dark) leads it.
        void Ear(double sx, char col)
        {
            var baseOut = h + new V(sx * 10.5, -3);
            var baseIn = h + new V(sx * 2.0, -8.5);
            var tip = h + new V(sx * 9.5, -17);
            var ears = f.Ears;
            if (ears == Ears.Twitch) ears = sx * side < 0 ? Ears.Back : Ears.Up;
            if (ears == Ears.Back) tip = h + new V(sx * 9.5 - side * 5, -14.5);
            if (ears == Ears.Flat) { tip = h + new V(sx * 17 - side * 1.5, -8); baseIn = h + new V(sx * 3, -8); }
            if (ears == Ears.Droop) tip = h + new V(sx * 15 - side * 2, -11);
            var m = new Mask().Triangle(baseOut, tip, baseIn);
            c.Paint(m, (_, _) => col);
            var mid = (baseOut + tip + baseIn) * (1 / 3.0);
            var inner = new Mask().Triangle(V.Lerp(mid, baseOut, 0.5), V.Lerp(mid, tip, 0.65), V.Lerp(mid, baseIn, 0.5));
            for (var y = 0; y < Mask.N; y++) for (var x = 0; x < Mask.N; x++) if (inner.M[y, x]) c.Set(x, y, 'P');
        }
        Ear(-1, side > 0 ? 'O' : 'D');
        Ear(1, side > 0 ? 'D' : 'O');

        var muzzle = h + new V(t * 8.0, 4.2);
        var skull = new Mask().Ellipse(h, 12, 10.2).Ellipse(muzzle, 5.6, 4.4);
        skull.Triangle(h + new V(-side * 11, 0), h + new V(-side * 14.5, 6.5), h + new V(-side * 6, 8.5));
        var patchBack = h + new V(-side * 8, -6);
        var patchFront = h + new V(side * 8, -8);
        c.Paint(skull, (x, y) =>
        {
            if (In(x, y, muzzle, 6, 4.5)) return 'W';
            if (In(x, y, patchBack, 8.5, 8)) return In(x, y, patchBack + new V(0, -1), 7.5, 6.5) ? 'O' : 'o';
            if (In(x, y, patchFront, 7, 6.5)) return 'D';
            return y > h.Y + 8 ? 'C' : 'W';
        });

        var fx = h.X + t * 3.6;
        var ey = (int)Math.Round(h.Y) - 3;
        var lx = (int)Math.Round(fx - 4.6) - 1;
        var rx = (int)Math.Round(fx + 4.4) - 1;
        Eye(c, lx, ey, f.Eyes, f.Look, false);
        Eye(c, rx, ey, f.Eyes, f.Look, true);

        var nx = (int)Math.Round(h.X + t * 8.0);
        var ny = (int)Math.Round(h.Y) + 3;
        c.Stamp(nx - 1, ny, "PPP", ".K.");
        switch (f.Mouth)
        {
            case Mouth.Normal: c.Stamp(nx - 2, ny + 2, "K.K.K", ".K.K."); break;
            case Mouth.Smile: c.Stamp(nx - 3, ny + 2, "K..K..K", ".KKKKK.", "..PPP.."); break;
            case Mouth.Frown: c.Stamp(nx - 2, ny + 2, ".KKK.", "K...K"); break;
            case Mouth.Open: c.Stamp(nx - 2, ny + 2, "KKKKK", "KPPPK", ".KKK."); break;
            case Mouth.Hiss: c.Stamp(nx - 3, ny + 2, "KKKKKKK", "KWKKKWK", "KKPPPKK", ".KKKKK."); break;
            case Mouth.Yawn: c.Stamp(nx - 4, ny + 1, "..KKKKK..", ".KWKKKWK.", "KKKKKKKKK", "KKKKKKKKK", "KKPPPPPKK", ".KPPPPPK.", "..KKKKK.."); break;
            case Mouth.Tongue: c.Stamp(nx - 2, ny + 2, "K.K.K", ".KPK.", "..P.."); break;
        }

        // Cheek blush and whiskers that stick out past the face.
        var by = (int)Math.Round(h.Y) + 3;
        c.Stamp((int)Math.Round(fx - 8.5), by, "PP");
        foreach (var (s, edge) in new[] { (-1, h.X - 8 + t * 3), (1, h.X + 8 + t * 4.5) })
        {
            var wx = (int)Math.Round(edge);
            for (var i = 0; i < 6 && wx + s * i is > 0 and < 63; i++)
            {
                c.Set(wx + s * i, by + 1 - (i >= 4 ? 1 : 0), i < 2 ? 'C' : 'D');
                c.Set(wx + s * i, by + 3 + (i >= 3 ? 1 : 0), i < 2 ? 'C' : 'D');
            }
        }
    }

    private static void Eye(Canvas c, int x, int y, Eyes e, int look, bool right)
    {
        switch (e)
        {
            case Eyes.Open: c.Stamp(x + look, y, "WKK", "KKK", "KKK", "KKK", ".K."); c.Set(x + look + 1, y + 1, 'W'); break;
            case Eyes.Sparkle: c.Stamp(x - 1, y - 1, ".KKK.", "KWWKK", "KWWKK", "KKKKK", "KKKWK", ".KKK."); break;
            case Eyes.Wide: c.Stamp(x - 1, y - 1, ".KKK.", "KWWWK", "KWKWK", "KWKWK", "KWWWK", ".KKK."); break;
            case Eyes.Tiny: c.Stamp(x - 1, y - 1, ".KKK.", "KWWWK", "KWWWK", "KWKWK", "KWWWK", ".KKK."); break;
            case Eyes.Half: c.Stamp(x - 1, y + 1, "KKKKK", ".KKK.", ".KKK."); break;
            case Eyes.Closed: c.Stamp(x - 1, y + 2, "K...K", ".KKK."); break;
            case Eyes.Happy: c.Stamp(x - 1, y + 1, ".KKK.", "K...K", "K...K"); break;
            case Eyes.Squeeze:
                if (right) c.Stamp(x - 1, y, "...KK", ".KK..", "K....", ".KK..", "...KK");
                else c.Stamp(x - 1, y, "KK...", "..KK.", "....K", "..KK.", "KK...");
                break;
            case Eyes.Angry:
                if (right) c.Stamp(x - 1, y - 1, "...KK", ".KKK.", "KKKKK", ".KKK.", ".KKK.");
                else c.Stamp(x - 1, y - 1, "KK...", ".KKK.", "KKKKK", ".KKK.", ".KKK.");
                break;
            case Eyes.Sad:
                if (right) c.Stamp(x - 1, y - 1, "KK...", "..KK.", ".KKKK", ".KWKK", ".KKKK");
                else c.Stamp(x - 1, y - 1, "...KK", ".KK..", "KKKK.", "KKWK.", "KKKK.");
                break;
        }
    }
}
