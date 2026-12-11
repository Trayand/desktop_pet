// Syrian hamster (own art, drawn in code with the v3 cat's Mask/Canvas: 1 px outline round each union, binary alpha,
// palette chars). Side view facing RIGHT (facesLeft = false). Round golden body with a white face, cheeks and belly,
// tiny ears, big dark eye, pink nose and paws. Smaller in the frame than the cat (about 42 px wide plus whiskers).
// Same 32 strip names, fps and loop flags as the v3 cat; species substitutes: a low hop instead of a leap, face
// washing for sit_b, a sploot for sleep_b, and the cheek-pouch stuffing as idle_excited (and the happy action).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum HEyes { Open, Half, Closed, Happy, Wide, Sad, Angry, Squeeze }

public static class HamsterArt
{
    public const string PackDir = "assets/builtin-pack-hamster";
    public const string DisplayName = "Hamster";

    /// <summary>The 32 strips, in the cat's order.</summary>
    public static IReadOnlyList<string> Names => PetPack.StripNames;

    private static V P(double x, double y) => new(x, y);
    private static double Sq(double v) => v * v;

    // Mouth codes
    private const int Closed = 0, Nibble = 1, Yawn = 2;

    // ---- head --------------------------------------------------------------

    private sealed record Head(V H, HEyes Eyes = HEyes.Open, int Mouth = 0, bool Twitch = false, double Cheek = 0,
        bool EarsBack = false, double SnoutDy = 0);

    private static V CheekC(Head f) => f.H + P(3.2 - f.Cheek * 0.8, 5.6 + f.Cheek * 1.6);
    private static double CheekRx(Head f) => 5.8 + f.Cheek * 4.2;
    private static double CheekRy(Head f) => 4.4 + f.Cheek * 2.6;
    private static V Snout(Head f) => f.H + P(7.8, 2.4 + f.SnoutDy);

    private static void Ears(Canvas c, Head f)
    {
        var dy = f.EarsBack ? 1.5 : 0;
        foreach (var (o, col) in new[] { (P(-7.4, -7.6 + dy), 'g'), (P(-2.6, -8.6 + dy), 'G') })
        {
            var e = f.H + o + (f.EarsBack ? P(-1.5, 0) : P(0, 0));
            Fill(c, new Mask().Ellipse(e, f.EarsBack ? 3.8 : 3.2, f.EarsBack ? 2.6 : 3.6), col);
            if (col == 'G') Fill(c, new Mask().Ellipse(e + P(0.3, -0.4), f.EarsBack ? 2.0 : 1.5, f.EarsBack ? 1.2 : 2.0), 'P');
        }
    }

    private static void AddHead(Mask m, Head f)
    {
        m.Ellipse(f.H, 10.4, 9.6);
        m.Ellipse(Snout(f), 3.7, 3.3);
        m.Ellipse(CheekC(f), CheekRx(f), CheekRy(f));
    }

    /// <summary>White muzzle, cheek pouch and lower face; null outside the head.</summary>
    private static char? HeadFur(double x, double y, Head f)
    {
        if (In(x, y, Snout(f), 3.8, 3.4)) return 'W';
        if (In(x, y, CheekC(f), CheekRx(f), CheekRy(f)))
            return f.Cheek > 0.3 && !In(x, y, CheekC(f) + P(-0.6, -1.2), CheekRx(f) - 0.6, CheekRy(f) - 0.6) ? 'C' : 'W';
        if (In(x, y, f.H, 10.5, 9.7)) return y > f.H.Y + 1.5 + (f.H.X - x) * 0.25 ? 'W' : 'G';
        return null;
    }

    private static void Features(Canvas c, Head f)
    {
        var ex = (int)Math.Round(f.H.X + 2.6); var ey = (int)Math.Round(f.H.Y - 4.2);
        switch (f.Eyes)
        {
            case HEyes.Open: c.Stamp(ex, ey, ".KK.", "KWKK", "KKKK", "KKKK", ".KK."); break;
            case HEyes.Wide: c.Stamp(ex - 1, ey - 1, ".KKK.", "KWWKK", "KWKKK", "KKKKK", "KKKKK", ".KKK."); break;
            case HEyes.Half: c.Stamp(ex, ey + 1, "KKKK", "KWKK", ".KK."); break;
            case HEyes.Closed: c.Stamp(ex, ey + 2, "K..K", ".KK."); break;
            case HEyes.Happy: c.Stamp(ex, ey + 1, ".KK.", "K..K"); break;
            case HEyes.Sad: c.Stamp(ex, ey - 1, "..KK", "KK..", ".KK.", "KWKK", "KKKK", ".KK."); break;
            case HEyes.Angry: c.Stamp(ex, ey - 1, "KK..", "..KK", "KKKK", "KWKK", ".KK."); break;
            case HEyes.Squeeze: c.Stamp(ex, ey + 1, "KK..", "..KK", "KK.."); break;
        }
        var s = Snout(f);
        var nx = (int)Math.Round(s.X + 2.2); var ny = (int)Math.Round(s.Y - 1.6) - (f.Twitch ? 1 : 0);
        c.Stamp(nx, ny, "PP", "PK");
        switch (f.Mouth)
        {
            case Closed: c.Stamp(nx - 1, ny + 3, ".K", "K."); break;
            case Nibble: c.Stamp(nx - 2, ny + 3, ".KK", "KPK", ".K."); break;
            case Yawn: c.Stamp(nx - 3, ny + 2, ".KKK", "KPPK", "KPPK", ".KK."); break;
        }
        for (var i = 0; i < 3; i++)
        {
            c.Set(nx + 3 + i, ny + (i >= 2 ? 0 : 1), 'D');
            c.Set(nx + 3 + i, ny + 3 + (i >= 2 ? 1 : 0), 'D');
        }
        var cc = CheekC(f);
        c.Stamp((int)Math.Round(cc.X - 1 + f.Cheek), (int)Math.Round(cc.Y - 1), "PP");
    }

    // ---- the four-legged loaf ---------------------------------------------

    private sealed record Loaf
    {
        public double Bob, Breath, HeadDx, HeadDy, Cheek;
        public double Dx, Dy;           // whole-body offset (tremble, hop)
        public double Stretch, Squash;  // 0..1 long and low; px flattened
        public HEyes Eyes = HEyes.Open;
        public int Mouth;
        public bool Twitch, EarsBack;
        public double HN = 22, HF = 27, FN = 42, FF = 46;
        public double HNY = 62, HFY = 62, FNY = 62, FFY = 62;
    }

    private static void AddFoot(Mask m, double x, double y, double top)
    {
        m.Capsule(P(x, top), P(x, y - 2.6), 3.0, 2.5);
        m.Ellipse(P(x + 0.8, y - 1.9), 3.0, 1.8);
    }

    private static bool OnPad(double x, double y, double px, double py) => In(x, y, P(px + 0.8, py - 1.9), 3.1, 1.9) && y > py - 3.2;

    /// <summary>
    /// Top of the white belly at column x for a loaf with body centre b and head centre h: the curved belly line, ramping
    /// straight up to where the head's white lower face meets the head outline, then following that face line.
    /// </summary>
    private static double BellyLine(double x, V b, V h)
    {
        double Curve(double u) => b.Y + 4.5 - 7.5 * Sq(Math.Max(0, (u - b.X + 4) / 19));
        double Face(double u) => h.Y + 1.5 + (h.X - u) * 0.25;
        var xh = h.X - 10.5; var xs = xh - 6;
        if (x <= xs) return Curve(x);
        if (x <= xh) return Math.Min(Curve(x), Curve(xs) + (Face(xh) - Curve(xs)) * (x - xs) / (xh - xs));
        return Math.Min(Curve(x), Face(x));
    }

    private static Canvas Loafing(Loaf s) => Draw(c =>
    {
        var k = s.Stretch;
        var b = P(30.5 - k + s.Dx, 47.5 + s.Bob - s.Breath * 0.5 + s.Squash + s.Dy + k * 2);
        double rx = 15 + s.Breath * 0.3 + k * 3 + s.Squash * 0.6, ry = 12 + s.Breath * 0.5 - s.Squash - k * 2;
        var f = new Head(P(43 + s.HeadDx + s.Dx + k * 3, 41.5 + s.Bob * 0.6 + s.HeadDy + s.Dy + s.Squash * 0.8 + k * 3),
            s.Eyes, s.Mouth, s.Twitch, s.Cheek, s.EarsBack);
        double hn = s.HN + s.Dx - k * 2, hf = s.HF + s.Dx - k * 2, fn = s.FN + s.Dx + k * 5, ff = s.FF + s.Dx + k * 5;
        double hny = s.HNY + s.Dy, hfy = s.HFY + s.Dy, fny = s.FNY + s.Dy, ffy = s.FFY + s.Dy;

        var chest = P(39 + s.HeadDx * 0.5 + s.Dx + k * 3, 50.5 + s.Bob + s.Dy + s.Squash * 0.5 + k);
        var cr = 8.5 - s.Squash * 0.4;
        // Far legs hang from low under the body and the far fore foot never steps out ahead of the chest, so no far
        // limb shows up beside the cheek (it read as a hand passing through the head); their pads only show below the body.
        ff = Math.Min(ff, chest.X + 6);
        bool Under(double x, double y) => !In(x, y, b, rx, ry) && !In(x, y, chest, cr, cr);
        foreach (var (x, y) in new[] { (hf, hfy), (ff, ffy) })
        {
            var far = new Mask(); AddFoot(far, x, y, b.Y + 7);
            c.Paint(far, (px, py) => OnPad(px, py, x, y) && Under(px, py) ? 'P' : 'C');
        }
        Ears(c, f);
        var m = new Mask().Ellipse(b, rx, ry).Ellipse(chest, cr, cr);
        AddHead(m, f);
        AddFoot(m, hn, hny, b.Y + 4); AddFoot(m, fn, fny, b.Y + 4);
        c.Paint(m, (x, y) =>
        {
            if ((OnPad(x, y, hn, hny) || OnPad(x, y, fn, fny)) && Under(x, y)) return 'P';
            if (!In(x, y, b, rx, ry) && !In(x, y, f.H, 10.5, 9.7) && !In(x, y, chest, cr + 0.1, cr + 0.1) && y > b.Y + 4) return 'W';
            if (HeadFur(x, y, f) is { } hc && (hc == 'W' || !In(x, y, b, rx, ry) || x > b.X + 9)) return hc;
            // soft curved belly line rising to the chest, then one smooth ramp up into the white lower face (without
            // the ramp a gold wedge poked in between the belly and the cheek: a zig-zag along the belly line)
            if (y > BellyLine(x, b, f.H)) return y > b.Y + ry - 2.5 ? 'C' : 'W';
            return In(x, y, b + P(1.6, -1.4), rx - 1.2, ry - 0.8) ? 'G' : 'g';
        });
        foreach (var (x, y) in new[] { (hn, hny), (fn, fny) }) c.Ink((int)Math.Round(x + 2), (int)Math.Round(y) - 2, 'K');
        CatParts.Haunch(c, b + P(-6, 6 - s.Squash * 0.5), 6.5 - s.Squash * 0.3, -0.15, 0.4);
        Features(c, f);
    });

    // ---- sitting up on the haunches ----------------------------------------

    private sealed record Up
    {
        public double Breath, HeadDy, HeadDx, Cheek;
        public HEyes Eyes = HEyes.Open;
        public int Mouth;
        public bool Twitch;
        public V Paw = new(45, 44);
        public double Seed;        // 0 none, else seed size (1 = whole)
        public bool EarsBack;
    }

    private static Canvas Upright(Up s) => Draw(c =>
    {
        var low = P(28, 51); var up = P(32, 42 - s.Breath * 0.5);
        double uRx = 11 + s.Breath * 0.3, uRy = 10 + s.Breath * 0.4;
        var f = new Head(P(37 + s.HeadDx, 30 + s.HeadDy), s.Eyes, s.Mouth, s.Twitch, s.Cheek, s.EarsBack);
        Ears(c, f);
        var foot = P(37, 60.4);
        var m = new Mask().Ellipse(low, 13.5, 10.5).Ellipse(up, uRx, uRy).Ellipse(foot, 4.8, 1.9);
        AddHead(m, f);
        c.Paint(m, (x, y) =>
        {
            if (In(x, y, foot, 4.9, 2.0) && y > 58.6) return 'P';
            if (HeadFur(x, y, f) is { } hc && (hc == 'W' || y < up.Y - 5)) return hc;
            if (In(x, y, P(37, 49), 7.5, 10)) return y > 57.5 ? 'C' : 'W';
            if (y > 58.5) return 'C';
            return In(x, y, low + P(1.4, -1.6), 12.5, 9.6) || In(x, y, up + P(1, -1), uRx - 0.8, uRy - 0.6) ? 'G' : 'g';
        });
        c.Ink(40, 60, 'K'); c.Ink(38, 60, 'K');
        CatParts.Haunch(c, P(25, 52), 7, -0.65, 0.3);
        Features(c, f);
        // near arm, then the seed held up in front of it (light outline so it reads on the white chest at 1x)
        var arm = new Mask().Capsule(P(38, 41), s.Paw, 2.8, 2.2).Ellipse(s.Paw + P(0.6, 0), 2.4, 2.0);
        c.Paint(arm, (x, y) => In(x, y, s.Paw + P(0.6, 0), 2.5, 2.1) ? 'P' : 'W');
        if (s.Seed > 0)
        {
            var sc = s.Paw + P(1.6, -3.6 * s.Seed);
            var seed = new Mask().Ellipse(sc, 2.6 * Math.Max(0.7, s.Seed), 3.9 * s.Seed);
            PaintSoft(c, seed, 'o', (x, y) => In(x, y, sc + P(-0.7, -0.9), 1.0, 1.6) ? 'W' : x > sc.X + 0.8 ? 'O' : 'C');
            c.Stamp((int)Math.Round(s.Paw.X), (int)Math.Round(s.Paw.Y) - 1, "PP");
        }
    });

    // ---- other poses -------------------------------------------------------

    private static Canvas Curl(double breath, double z) => Draw(c =>
    {
        var b = P(30, 50.5 - breath * 0.5);
        var f = new Head(P(42, 48.5), HEyes.Closed, 0, false, 0.15, true);
        Ears(c, f);
        var m = new Mask().Ellipse(b, 16.5 + breath * 0.3, 10.5 + breath * 0.5);
        AddHead(m, f);
        m.Ellipse(P(47, 59.6), 3.0, 1.8);
        c.Paint(m, (x, y) =>
        {
            if (In(x, y, P(47, 59.6), 3.1, 1.9) && y > 58) return 'P';
            if (HeadFur(x, y, f) is { } hc && (hc == 'W' || x > 37)) return hc;
            if (y > b.Y + 4 - (x - b.X) * 0.25) return y > 58.5 ? 'C' : 'W';
            return In(x, y, b + P(1.6, -1.4), 15, 9.6) ? 'G' : 'g';
        });
        CatParts.Haunch(c, P(22, 54), 6.5, -0.2, 0.4);
        Features(c, f);
        Zzz(c, 51, 34, z);
    });

    /// <summary>Flat on the belly with the hind legs stretched out behind (a "sploot").</summary>
    private static Canvas Sploot(double breath, double z) => Draw(c =>
    {
        var b = P(32, 55.5 - breath * 0.4);
        var f = new Head(P(45, 52), HEyes.Closed, 0, false, 0.1, true);
        var leg = new Mask().Capsule(P(20, 58), P(11, 59.5), 3.0, 2.5).Ellipse(P(9.5, 59), 2.2, 2.8);
        c.Paint(leg, (x, y) => In(x, y, P(9.5, 59), 2.3, 2.9) ? 'P' : 'G');
        Ears(c, f);
        var m = new Mask().Ellipse(b, 16 + breath * 0.3, 7.5 + breath * 0.4);
        AddHead(m, f);
        m.Ellipse(P(53, 61), 3.0, 1.6);
        c.Paint(m, (x, y) =>
        {
            if (In(x, y, P(53, 61), 3.1, 1.7) && y > 59.6) return 'P';
            if (HeadFur(x, y, f) is { } hc && (hc == 'W' || x > 40)) return hc;
            if (y > 60) return 'C';
            return In(x, y, b + P(1, -1), 15, 6.8) ? 'G' : 'g';
        });
        Features(c, f);
        Zzz(c, 54, 38, z);
    });

    private static Canvas Hang(double sway, HEyes eyes, int mouth, V fore, V hindA, V hindB) => Draw(c =>
    {
        var up = P(33, 35); var low = P(32 + sway, 46);
        var f = new Head(P(35, 21), eyes, mouth, false, 0, true);
        var farLeg = new Mask().Capsule(low + P(3, 5), low + hindB + P(0, -2), 2.8, 2.4).Ellipse(low + hindB, 2.6, 2.0);
        c.Paint(farLeg, (x, y) => In(x, y, low + hindB, 2.7, 2.1) ? 'P' : 'C');
        var farArm = new Mask().Capsule(up + P(4, -2), up + fore + P(2, -3), 2.6, 2.1).Ellipse(up + fore + P(2.4, -3), 2.3, 2.0);
        c.Paint(farArm, (x, y) => In(x, y, up + fore + P(2.4, -3), 2.4, 2.1) ? 'P' : 'C');
        Ears(c, f);
        var m = new Mask().Ellipse(up, 9.5, 10).Ellipse(low, 11, 10);
        AddHead(m, f);
        m.Capsule(low + P(-3, 5), low + hindA + P(0, -2), 3.0, 2.5).Ellipse(low + hindA, 2.8, 2.1);
        c.Paint(m, (x, y) =>
        {
            if (In(x, y, low + hindA, 2.9, 2.2) && y > low.Y + hindA.Y - 1) return 'P';
            if (HeadFur(x, y, f) is { } hc && (hc == 'W' || y < 27)) return hc;
            if (In(x, y, low + P(4, 1.5), 7.5, 10) || In(x, y, up + P(4.5, 2), 5.5, 9) || y > low.Y + 7) return y > low.Y + 8.5 ? 'C' : 'W';
            return In(x, y, up + P(1.2, -0.5), 8.8, 9.6) || In(x, y, low + P(1.5, -1), 10, 9.3) ? 'G' : 'g';
        });
        Features(c, f);
        var arm = new Mask().Capsule(up + P(3, 0), up + fore, 2.8, 2.2).Ellipse(up + fore + P(0.5, 0), 2.5, 2.1);
        c.Paint(arm, (x, y) => In(x, y, up + fore + P(0.5, 0), 2.6, 2.2) ? 'P' : 'W');
    });

    private static Canvas Held(int i) => i switch
    {
        0 => Hang(-2, HEyes.Wide, Nibble, P(10, 2), P(-4, 13), P(5, 14)),
        1 => Hang(0, HEyes.Wide, Closed, P(11, -1), P(-2, 15), P(7, 12)),
        2 => Hang(2, HEyes.Wide, Nibble, P(10, 2), P(-5, 12), P(4, 15)),
        _ => Hang(0, HEyes.Half, Closed, P(9, 4), P(-3, 14), P(6, 14)),
    };

    private static void WallPaw(Canvas c, V root, V paw, bool near)
    {
        var m = new Mask().Capsule(root, paw, near ? 3.2 : 2.8, 2.2).Ellipse(paw, 2.1, 2.7);
        c.Paint(m, (x, y) => In(x, y, paw, 2.2, 2.8) ? 'P' : near ? 'W' : 'C');
        c.Ink((int)Math.Round(paw.X) + 1, (int)Math.Round(paw.Y), 'K');
    }

    /// <summary>
    /// Upright on a wall to the right, belly and pink pads on the wall; diagonal pairs step in antiphase. The head sits up
    /// and back so the fore arms reach the wall below the cheek and never cross the face.
    /// </summary>
    private static Canvas Climbing(double p) => Draw(c =>
    {
        var s = Sin(p);
        var bob = 0.8 * Sin(2 * p + 0.25);
        var up = P(45, 39 + bob); var low = P(44, 50 + bob);
        WallPaw(c, up + P(4, 0), P(56, 32 + 3.5 * s), false);
        WallPaw(c, low + P(4, 3), P(56, 57 - 2.5 * s), false);
        var f = new Head(P(41, 23 + bob * 0.5), HEyes.Open, 0, false, 0, false, -2.5);
        Ears(c, f);
        var m = new Mask().Ellipse(up, 9, 10).Ellipse(low, 10.5, 9);
        AddHead(m, f);
        m.Ellipse(P(34.5, 56 + bob), 2.2, 1.8); // tail nub
        c.Paint(m, (x, y) =>
        {
            if (HeadFur(x, y, f) is { } hc && (hc == 'W' || y < up.Y - 7)) return hc;
            if (x > up.X + 3 - (y - 40) * 0.15) return x > up.X + 7 ? 'C' : 'W';
            return In(x, y, low + P(1, -1), 9.5, 8.3) || In(x, y, up + P(1, -1), 8.2, 9.2) ? 'G' : 'g';
        });
        CatParts.Haunch(c, low + P(-1, 1), 6.5, -0.4, 0.3);
        Features(c, f);
        WallPaw(c, low + P(2, 2), P(57, 57 + 2.5 * s), true);
        WallPaw(c, up + P(3, 2), P(57, 32 - 3.5 * s), true);
    });

    /// <summary>Front view for the turn strip: both cheeks, both eyes; look shifts the eyes toward the new side.</summary>
    private static Canvas Front(int look) => Draw(c =>
    {
        foreach (var ex in new[] { 23.5, 40.5 })
        {
            Fill(c, new Mask().Ellipse(P(ex, 27), 3.4, 3.8), 'G');
            Fill(c, new Mask().Ellipse(P(ex, 27.4), 1.6, 2.1), 'P');
        }
        var m = new Mask().Ellipse(P(32, 50), 14, 11).Ellipse(P(32, 37), 12, 10).Ellipse(P(24, 42), 5.5, 4.5).Ellipse(P(40, 42), 5.5, 4.5);
        m.Ellipse(P(26, 61), 3.2, 1.8).Ellipse(P(38, 61), 3.2, 1.8);
        c.Paint(m, (x, y) =>
        {
            if (y > 59.2 && (In(x, y, P(26, 61), 3.3, 1.9) || In(x, y, P(38, 61), 3.3, 1.9))) return 'P';
            if (In(x, y, P(24, 42), 5.6, 4.6) || In(x, y, P(40, 42), 5.6, 4.6) || In(x, y, P(32, 41), 4.5, 3.5)) return 'W';
            if (In(x, y, P(32, 53), 9, 9)) return y > 59 ? 'C' : 'W';
            return In(x, y, P(32, 36), 11, 9) || In(x, y, P(32, 48), 12.5, 9.5) ? 'G' : 'g';
        });
        foreach (var ex in new[] { 25, 36 }) c.Stamp(ex + look, 33, ".KK.", "KWKK", "KKKK", ".KK.");
        c.Stamp(31 + look, 39, "PP");
        c.Stamp(30 + look, 41, "K..K", ".KK.");
        c.Stamp(28, 49, "PP"); c.Stamp(34, 49, "PP");
        c.Stamp(20, 41, "PP"); c.Stamp(43, 41, "PP");
    });

    // ---- strips ------------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        for (var i = 0; i < 8; i++)
            yield return Loafing(new Loaf
            {
                Breath = i % 4 is 1 or 2 ? 1.2 : 0, Twitch = i is 2 or 3,
                Eyes = i == 6 ? HEyes.Closed : i is 5 or 7 ? HEyes.Half : HEyes.Open,
            });
    }

    private static IEnumerable<Canvas> Walk(double cheek, double half, double lift, double stretch)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var hn = Step(p, 22, 62, half, lift); var fn = Step(p - 0.5, 42, 62, half, lift);
            var hf = Step(p - 0.5, 27, 62, half, lift); var ff = Step(p, 44.5, 62, half, lift);
            yield return Loafing(new Loaf
            {
                Bob = i % 3 == 1 ? -1 : 0, HeadDy = i % 3 == 2 ? -0.6 : 0, Twitch = i % 2 == 1, Cheek = cheek, Stretch = stretch,
                EarsBack = stretch > 0, Eyes = cheek > 0 && i is 2 or 3 ? HEyes.Happy : HEyes.Open,
                HN = hn.X, HNY = hn.Y, FN = fn.X, FNY = fn.Y, HF = hf.X, HFY = hf.Y, FF = ff.X, FFY = ff.Y,
            });
        }
    }

    /// <summary>A low hop: the hamster can't leap like the cat, so the body rises only a few pixels in the frame.</summary>
    private static IEnumerable<Canvas> Hop()
    {
        yield return Loafing(new Loaf { Squash = 2.5, EarsBack = true, Eyes = HEyes.Open });
        yield return Loafing(new Loaf { Dy = -5, Stretch = 0.3, HeadDy = -2, Eyes = HEyes.Wide, HNY = 63, HFY = 63, FN = 45, FF = 49, FNY = 60, FFY = 60 });
        yield return Loafing(new Loaf { Dy = -7, Eyes = HEyes.Happy, Mouth = Nibble, HN = 25, HF = 29, FN = 40, FF = 44, HNY = 60, HFY = 60, FNY = 60, FFY = 60 });
        yield return Loafing(new Loaf { Dy = -3, Stretch = 0.2, HeadDy = 1, Eyes = HEyes.Open, FN = 46, FF = 50, FNY = 63, FFY = 63, HN = 21, HF = 25, HNY = 60, HFY = 60 });
    }

    private static IEnumerable<Canvas> Stuff()
    {
        yield return Upright(new Up { Seed = 1, Paw = P(46, 42), Eyes = HEyes.Open });
        yield return Upright(new Up { Seed = 1, Paw = P(45, 38), Mouth = Nibble, Eyes = HEyes.Open });
        yield return Upright(new Up { Seed = 0, Paw = P(44, 38), Cheek = 0.35, Eyes = HEyes.Happy });
        yield return Upright(new Up { Seed = 1, Paw = P(46, 42), Cheek = 0.4, Eyes = HEyes.Open });
        yield return Upright(new Up { Seed = 0, Paw = P(43, 46), Cheek = 0.8, Eyes = HEyes.Happy, Breath = 1 });
        yield return Upright(new Up { Seed = 0, Paw = P(43, 47), Cheek = 1.15, Eyes = HEyes.Happy, Twitch = true, Breath = 1 });
    }

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // little bounces with happy eyes
                for (var i = 0; i < 4; i++)
                    yield return Loafing(new Loaf { Dy = i % 2 == 1 ? -3 : 0, Squash = i % 2 == 0 ? 1 : 0, Eyes = HEyes.Happy, Mouth = i % 2, Twitch = i == 1 });
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Loafing(new Loaf { HeadDy = i is 1 or 2 ? 3 : 2, Squash = 1, EarsBack = true, Eyes = i == 3 ? HEyes.Closed : HEyes.Sad, Breath = i == 2 ? 1 : 0 });
                break;
            case "sleepy":
            {
                (double Dy, HEyes E)[] nod = [(0, HEyes.Half), (1, HEyes.Half), (3, HEyes.Closed), (1, HEyes.Half)];
                foreach (var (dy, eyes) in nod)
                    yield return Upright(new Up { HeadDy = dy, Eyes = eyes, Mouth = dy > 2 ? Yawn : Closed, EarsBack = dy > 2, Paw = P(44, 46) });
                break;
            }
            case "excited":
                foreach (var f in Stuff()) yield return f;
                break;
            case "grumpy":
                for (var i = 0; i < 4; i++)
                    yield return Loafing(new Loaf { Cheek = 0.5, EarsBack = true, Eyes = HEyes.Angry, HeadDx = i == 2 ? 1 : 0, Breath = i == 1 ? 1.2 : 0 });
                break;
            case "scared": // frozen and flattened, trembling
                for (var i = 0; i < 4; i++)
                    yield return Loafing(new Loaf { Squash = 2, Dx = i % 2, EarsBack = true, Eyes = HEyes.Wide });
                break;
            case "curious":
                yield return Loafing(new Loaf { HeadDx = 1, Twitch = true });
                yield return Upright(new Up { HeadDy = -2, Twitch = true, Paw = P(45, 42) });
                yield return Upright(new Up { HeadDy = -3, HeadDx = 1, Eyes = HEyes.Wide, Paw = P(45, 41) });
                yield return Loafing(new Loaf { HeadDx = 2, Twitch = true, Eyes = HEyes.Wide });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Loafing(new Loaf { HeadDy = 3, Squash = 1.5, EarsBack = true, Eyes = i == 3 ? HEyes.Closed : HEyes.Sad, Breath = i is 1 or 2 ? 0.8 : 0 });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    /// <summary>
    /// Thrown: splayed like a little skydiver, all four paws flung out with the pink pads showing, cheeks puffed and ears
    /// back, flailing between frames; the body only rocks a pixel (no quarter-turn spin, so no rotated-pixel artifacts).
    /// </summary>
    private static Canvas Splay(double flail, double rock, HEyes eyes) => Draw(c =>
    {
        var b = P(28, 36 + rock * 0.5);
        var f = new Head(P(41, 30 - rock * 0.5), eyes, Nibble, false, 1.0, true);
        void Limb(Mask m, V root, V paw) => m.Capsule(root, paw, 3.0, 2.4).Ellipse(paw, 2.7, 2.7);
        // far paws behind the body: fore reaching forward-down past the cheek, hind kicked back and up
        var farFore = P(54 - flail * 0.5, 44 - flail * 0.8); var farHind = P(10 - flail * 0.5, 27 - flail * 1.5);
        foreach (var (root, paw) in new[] { (P(35, 40), farFore), (P(20, 33), farHind) })
        {
            var far = new Mask(); Limb(far, root, paw);
            c.Paint(far, (x, y) => In(x, y, paw, 2.2, 2.2) ? 'P' : 'C');
        }
        Ears(c, f);
        var nearFore = P(44 + flail * 0.5, 51 + flail); var nearHind = P(13 + flail, 47 + flail * 0.5);
        var m = new Mask().Ellipse(b, 14.5, 10.5);
        AddHead(m, f);
        Limb(m, b + P(8, 5), nearFore); Limb(m, b + P(-8, 5), nearHind);
        m.Ellipse(b + P(-14, -3), 2.2, 1.8); // tail nub
        c.Paint(m, (x, y) =>
        {
            if (In(x, y, nearFore, 2.2, 2.2) || In(x, y, nearHind, 2.2, 2.2)) return 'P';
            if (HeadFur(x, y, f) is { } hc && (hc == 'W' || !In(x, y, b, 14.5, 10.5) || x > b.X + 9)) return hc;
            if (!In(x, y, b, 14.6, 10.6)) return 'W'; // near legs
            if (y > b.Y + 3.5 - (x - b.X) * 0.12) return y > b.Y + 8.5 ? 'C' : 'W';
            return In(x, y, b + P(1.6, -1.4), 13.3, 9.4) ? 'G' : 'g';
        });
        Features(c, f);
    });

    private static IEnumerable<Canvas> Thrown()
    {
        yield return Splay(0, 0, HEyes.Wide);
        yield return Splay(2.5, 1, HEyes.Squeeze);
        yield return Splay(-1, 0, HEyes.Wide);
        yield return Splay(2, -1, HEyes.Squeeze);
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "idle" => Idle(),
        "walk" => Walk(0, 3.5, 2.2, 0),
        "held" => Enumerable.Range(0, 4).Select(Held),
        "idle_a" => // sits up and sniffs the air
        [
            Upright(new Up { Twitch = true }), Upright(new Up { HeadDy = -2 }),
            Upright(new Up { HeadDy = -2, Twitch = true, Eyes = HEyes.Happy }), Upright(new Up { Breath = 1 }),
        ],
        "walk_a" => Walk(0.55, 3.5, 2.2, 0), // carrying food home in full cheeks
        "run_a" => Walk(0, 5, 3.2, 0.5),
        "jump_a" => Hop(),
        "jump_ant" => [Loafing(new Loaf { Squash = 1.5, EarsBack = true }), Loafing(new Loaf { Squash = 3, EarsBack = true, Eyes = HEyes.Wide })],
        "land" => [Loafing(new Loaf { Squash = 3, Eyes = HEyes.Closed, EarsBack = true }), Loafing(new Loaf { Squash = 1 })],
        "land_hard" =>
        [
            Loafing(new Loaf { Squash = 4, Eyes = HEyes.Squeeze, Mouth = Nibble, EarsBack = true }),
            Loafing(new Loaf { Squash = 3.5, Eyes = HEyes.Squeeze, EarsBack = true }),
            Loafing(new Loaf { Squash = 1, Eyes = HEyes.Half, EarsBack = true }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Upright(new Up { Breath = i is 2 or 3 ? 1.2 : 0, Eyes = i == 4 ? HEyes.Closed : HEyes.Open, Twitch = i == 1 })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Upright(new Up // washes its face with both paws
        {
            Paw = i % 2 == 0 ? P(45, 33) : P(44, 37), HeadDy = 2, Eyes = HEyes.Closed, Mouth = i % 2,
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Curl(i is 2 or 3 or 4 ? 1.5 : 0, i / 5.0)),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Sploot(i is 2 or 3 or 4 ? 1.2 : 0, i / 5.0)),
        "struggle_a" => new[] { -3.0, 2, -2, 3, -3, 1 }.Select((s, i) => Hang(s, i % 2 == 0 ? HEyes.Squeeze : HEyes.Wide, Nibble,
            i % 2 == 0 ? P(11, -3) : P(9, 5), i % 2 == 0 ? P(-6, 11) : P(-1, 15), i % 2 == 0 ? P(7, 15) : P(3, 11))),
        "fidget_look" =>
        [
            Loafing(new Loaf()), Loafing(new Loaf { HeadDy = -1, Twitch = true }),
            Upright(new Up { HeadDy = -1 }), Upright(new Up { HeadDy = -3, Twitch = true }),
            Upright(new Up { HeadDy = -3, HeadDx = 1, Eyes = HEyes.Wide }), Loafing(new Loaf { Twitch = true }),
        ],
        "fidget_yawn" =>
        [
            Upright(new Up { Eyes = HEyes.Half }), Upright(new Up { HeadDy = -1, Eyes = HEyes.Closed, Mouth = Nibble }),
            Upright(new Up { HeadDy = -2, Breath = 1.2, Eyes = HEyes.Squeeze, Mouth = Yawn, EarsBack = true }),
            Upright(new Up { HeadDy = -3, Breath = 1.5, Eyes = HEyes.Squeeze, Mouth = Yawn, EarsBack = true }),
            Upright(new Up { HeadDy = -2, Breath = 1.2, Eyes = HEyes.Squeeze, Mouth = Yawn, EarsBack = true }),
            Upright(new Up { Eyes = HEyes.Half }),
        ],
        "fidget_stretch" =>
        [
            Loafing(new Loaf { Stretch = 0.4, Eyes = HEyes.Half }), Loafing(new Loaf { Stretch = 0.8, Eyes = HEyes.Closed }),
            Loafing(new Loaf { Stretch = 1, Eyes = HEyes.Squeeze, Mouth = Yawn, EarsBack = true }),
            Loafing(new Loaf { Stretch = 1, Eyes = HEyes.Squeeze, Mouth = Nibble, EarsBack = true }),
            Loafing(new Loaf { Stretch = 0.5, Eyes = HEyes.Happy }), Loafing(new Loaf { Eyes = HEyes.Happy }),
        ],
        "grabbed" => [Hang(0, HEyes.Wide, Nibble, P(12, -3), P(-6, 12), P(8, 13)), Hang(2, HEyes.Wide, Closed, P(10, 1), P(-3, 15), P(6, 13))],
        "dangling" => new[] { -2.0, 0, 2, 0 }.Select((s, i) => Hang(s, i == 3 ? HEyes.Closed : HEyes.Half, Closed, P(8, 5), P(-3, 15), P(6, 15))),
        "thrown" => Thrown(),
        "turn" => [Front(0), Front(1)],
        "eat" =>
        [
            Upright(new Up { Seed = 1, Paw = P(46, 38), Mouth = Nibble, Eyes = HEyes.Happy }),
            Upright(new Up { Seed = 0.9, Paw = P(46, 39), Twitch = true }),
            Upright(new Up { Seed = 0.8, Paw = P(46, 38), Mouth = Nibble, Eyes = HEyes.Happy, Breath = 1 }),
            Upright(new Up { Seed = 0.7, Paw = P(46, 39), Twitch = true, Breath = 1 }),
        ],
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown hamster animation: " + name, nameof(name)),
    }).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants, except the happy action shows the cheek-pouch stuffing (idle_excited).</summary>
    public static IReadOnlyList<VariantSpec> Variants() =>
        CatV3Art.Variants().Select(v => v.Action == "happy" ? v with { Animation = "idle_excited" } : v).ToList();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
