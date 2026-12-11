// The poses and strips of the v3 candidate pack: same action names, fps and variants as v2, own frame counts.
// Not part of PackArt.GenerateAll, so the v1/v2 outputs and goldens are unaffected. Not the default pet.
using System.Text;
using SkiaSharp;
using static ArtGen.Core.CatParts;

namespace ArtGen.Core;

public static class CatV3Art
{
    public const string PackDir = "assets/builtin-pack-v3";

    private static V P(double x, double y) => new(x, y);
    private static Canvas Draw(Action<Canvas> a) { var c = new Canvas(); a(c); return c; }
    private static double Sin(double turns) => Math.Sin(turns * 2 * Math.PI);

    // ---- standing rig ------------------------------------------------------

    private static readonly Torso StandTorso = new(P(19, 43), 9.5, P(28, 43), 9, P(38, 43), 9);

    private sealed record Stand
    {
        public double Bob, HeadDx, HeadDy, Breath;
        public double TailX, TailY;                 // tip sway
        public int Tail;                            // 0 s-curve up, 1 high hook, 2 low drag, 3 question mark
        public Face Face = new();
        public double HindNear = 16, HindFar = 24, ForeNear = 39, ForeFar = 45;
        public double HindNearY = 63, HindFarY = 62, ForeNearY = 63, ForeFarY = 62;
    }

    private static void StandTail(Canvas c, V root, int kind, double dx, double dy)
    {
        switch (kind)
        {
            case 1: Tail(c, root, root + P(-8, -4), P(root.X - 5 + dx / 2, root.Y - 22), P(root.X + 3 + dx, root.Y - 24 + dy)); break;
            case 2: Tail(c, root, root + P(-7, 2), P(root.X - 8, 58), P(root.X - 4 + dx, 59 + dy)); break;
            case 3: Tail(c, root, P(root.X - 11, root.Y - 12), P(root.X + 5 + dx, root.Y - 31), P(root.X + 4 + dx, root.Y - 18 + dy)); break;
            default: Tail(c, root, root + P(-9, 2), P(root.X - 8 + dx / 2, root.Y - 15), P(root.X - 4 + dx, root.Y - 21 + dy)); break;
        }
    }

    private static Canvas Standing(Stand s) => Draw(c =>
    {
        var t = StandTorso.Move(0, s.Bob);
        t = t with { Mid = t.Mid + P(0, -s.Breath * 0.8), MidR = t.MidR + s.Breath * 0.6, ChestR = t.ChestR + s.Breath * 0.5 };
        StandTail(c, t.Hip + P(-6, -4), s.Tail, s.TailX, s.TailY);
        FarLeg(c, Leg.Hind(t.Hip + P(5, 2), s.HindFar, s.HindFarY));
        FarLeg(c, Leg.Fore(t.Chest + P(3, 2), s.ForeFar, s.ForeFarY));
        Body(c, t, Leg.Hind(t.Hip + P(-1, 2), s.HindNear, s.HindNearY), Leg.Fore(t.Chest + P(0, 3), s.ForeNear, s.ForeNearY));
        Haunch(c, t.Hip + P(0, 2), 8);
        Head(c, P(45 + s.HeadDx, 27 + s.Bob * 0.5 + s.HeadDy), s.Face);
    });

    // ---- walk --------------------------------------------------------------

    private static (double X, double Y) Step(double phase, double home, double ground)
    {
        phase -= Math.Floor(phase);
        const double stance = 0.625, half = 6.5;
        if (phase < stance) return (home + half - 2 * half * (phase / stance), ground);
        var u = (phase - stance) / (1 - stance);
        return (home - half + 2 * half * u, ground - 2 - 4.5 * Math.Sin(u * Math.PI));
    }

    private static IEnumerable<Canvas> Walk(bool proud)
    {
        for (var i = 0; i < 8; i++)
        {
            var p = i / 8.0;
            var hn = Step(p, 17, 63); var fn = Step(p - 0.25, 40, 63);
            var hf = Step(p - 0.5, 21, 62); var ff = Step(p - 0.75, 43, 62);
            var bob = i % 4 is 1 or 2 ? -1.5 : 0;
            yield return Standing(new Stand
            {
                Bob = bob, HeadDy = i % 4 is 2 or 3 ? -1 : 0, HeadDx = proud ? 0 : 1,
                HindNear = hn.X, HindNearY = hn.Y, ForeNear = fn.X, ForeNearY = fn.Y,
                HindFar = hf.X, HindFarY = hf.Y, ForeFar = ff.X, ForeFarY = ff.Y,
                Tail = proud ? 1 : 0, TailX = 3.5 * Sin(p), TailY = 1.5 * Sin(2 * p),
                Face = proud ? new Face(i is 4 or 5 ? Eyes.Happy : Eyes.Open, Mouth.Smile) : new Face(),
            });
        }
    }

    // ---- run and jump ------------------------------------------------------

    /// <summary>A free pose: torso, head position and the four paws (hind far/near, fore far/near).</summary>
    private static Canvas Leap(Torso t, V head, V hf, V hn, V ff, V fn, V tc1, V tc2, V tip, Face face, bool haunch = true) => Draw(c =>
    {
        Tail(c, t.Hip + P(-6, -3), tc1, tc2, tip);
        FarLeg(c, Leg.Hind(t.Hip + P(4, 2), hf.X, hf.Y));
        FarLeg(c, Leg.Fore(t.Chest + P(2, 2), ff.X, ff.Y));
        Body(c, t, Leg.Hind(t.Hip + P(-1, 2), hn.X, hn.Y), Leg.Fore(t.Chest + P(-1, 3), fn.X, fn.Y));
        if (haunch) Haunch(c, t.Hip + P(0, 1), 8);
        Head(c, head, face);
    });

    private static IEnumerable<Canvas> Run(bool wild)
    {
        var face = wild ? new Face(Eyes.Sparkle, Mouth.Open, Ears.Back) : new Face(Eyes.Open, Mouth.Normal, Ears.Back);
        double lift = wild ? -2 : 0;
        // gather: back arched, hind feet reach under past the fore feet
        yield return Leap(new(P(22, 44), 10, P(29, 39), 9.5, P(36, 46), 9), P(46, 36), P(35, 61), P(31, 63), P(29, 59), P(34, 58),
            P(5, 42), P(3, 32), P(8, 26), face);
        // push off from the hind legs
        yield return Leap(new(P(20, 45), 10, P(29, 42), 9, P(39, 41), 9), P(46, 28), P(15, 62), P(10, 63), P(50, 53), P(53, 49),
            P(6, 44), P(5, 40), P(6, 32), face);
        // full stretch, airborne
        yield return Leap(new(P(19, 38 + lift), 9, P(29, 39 + lift), 8, P(39, 36 + lift), 9), P(47, 26 + lift), P(11, 58), P(5, 55), P(54, 58), P(57, 52),
            P(8, 36), P(4, 30), P(5, 24), face, false);
        // fore paws touch down
        yield return Leap(new(P(19, 39), 9.5, P(28, 42), 8.5, P(37, 46), 9), P(46, 35), P(8, 49), P(5, 45), P(48, 62), P(45, 63),
            P(6, 30), P(4, 22), P(10, 15), face);
        // weight rolls over the fore legs
        yield return Leap(new(P(22, 40), 10, P(29, 40), 9, P(36, 47), 9), P(46, 38), P(22, 53), P(18, 50), P(35, 62), P(32, 63),
            P(8, 32), P(7, 22), P(14, 17), face);
        // tuck
        yield return Leap(new(P(23, 41 + lift), 10, P(29, 37 + lift), 9.5, P(36, 43 + lift), 9), P(46, 33 + lift), P(36, 57), P(32, 59), P(30, 54), P(35, 53),
            P(7, 38), P(4, 28), P(9, 21), face);
    }

    private static Canvas Crouch(double depth, double wiggle, Face face, double tailY) => Draw(c =>
    {
        var t = new Torso(P(19 + wiggle, 49 - wiggle * wiggle * 0.3 + depth * 0.3), 10.5, P(28, 49 + depth * 0.5), 9.5, P(37, 49 + depth * 0.5), 9.5);
        Tail(c, t.Hip + P(-6, -3), P(5, 46), P(4, 38 + tailY), P(9 + wiggle * 2, 34 + tailY));
        FarLeg(c, Leg.Hind(t.Hip + P(4, 3), 27, 62, -6));
        FarLeg(c, Leg.Fore(t.Chest + P(3, 2), 48, 62));
        Body(c, t, Leg.Hind(t.Hip + P(0, 3), 20, 63, -7), Leg.Fore(t.Chest + P(0, 2), 43, 63));
        Haunch(c, t.Hip, 9);
        Head(c, P(45, 36 + depth * 1.4), face);
    });

    private static IEnumerable<Canvas> Jump(bool happy)
    {
        var air = happy ? new Face(Eyes.Happy, Mouth.Open) : new Face(Eyes.Wide);
        yield return Crouch(3, 0, new Face(Eyes.Open, Mouth.Normal, Ears.Back), 0);
        // rise: body angled up, hind legs still extended
        yield return Leap(new(P(20, 47), 10, P(27, 40), 9, P(35, 33), 9), P(44, 21), P(18, 61), P(13, 63), P(49, 38), P(51, 34),
            P(7, 50), P(5, 57), P(7, 59), air, false);
        // peak: tucked
        yield return Leap(new(P(20, 39), 10, P(28, 35), 9.5, P(37, 39), 9), P(45, 27), P(28, 50), P(23, 52), P(46, 50), P(42, 52),
            P(5, 36), P(4, 26), P(8, 20), air);
        // descend: fore paws reach for the ground
        yield return Leap(new(P(20, 31), 10, P(28, 37), 9, P(35, 44), 9), P(45, 35), P(13, 43), P(9, 40), P(49, 60), P(46, 62),
            P(5, 24), P(5, 14), P(11, 8), happy ? air : new Face(Eyes.Open), false);
    }

    // ---- sitting rig -------------------------------------------------------

    private sealed record Sit
    {
        public double HeadDx, HeadDy, Breath, TailTip, Slump;
        public Face Face = new();
        public double? PawX, PawY;      // raised near fore paw
    }

    private static Canvas Sitting(Sit s) => Draw(c =>
    {
        var t = new Torso(P(23, 51), 12, P(29, 46 + s.Slump), 10 + s.Breath * 0.7, P(34, 40 + s.Slump), 9 + s.Breath * 0.5);
        FarLeg(c, Leg.Fore(t.Chest + P(5, 4), 43, 62));
        var raised = s.PawX != null;
        Body(c, t, raised ? null : Leg.Fore(t.Chest + P(1, 5), 36, 63));
        Haunch(c, P(23, 53), 10, -0.7, 0.35);
        var foot = new Mask().Ellipse(P(29, 60.4), 6, 2.4);
        c.Paint(foot, (_, _) => 'W');
        c.Ink(33, 61, 'K');
        // tail wraps round the haunch to the front paws
        Tail(c, P(14, 55), P(8, 62), P(24, 60), P(46 + s.TailTip * 0.3, 59.5 - s.TailTip), 2.7);
        Head(c, P(39 + s.HeadDx, 25 + s.Slump * 1.3 + s.HeadDy), s.Face);
        if (raised)
        {
            var arm = new Mask().Capsule(t.Chest + P(3, 8), P(s.PawX!.Value, s.PawY!.Value), 3.0, 2.4);
            arm.Ellipse(P(s.PawX.Value + 0.5, s.PawY.Value), 3.4, 2.8);
            c.Paint(arm, (_, _) => 'W');
            c.Ink((int)s.PawX.Value + 1, (int)s.PawY.Value - 1, 'K');
        }
    });

    // ---- curled sleep ------------------------------------------------------

    private static Canvas Curl(double breath, bool nose, double zPhase, Face face) => Draw(c =>
    {
        var body = new Mask().Ellipse(P(28, 48 - breath * 0.6), 21 + breath * 0.4, 14 + breath).Ellipse(P(22, 52), 15, 10);
        c.Paint(body, (x, y) =>
        {
            if ((x - 17) * (x - 17) / 144 + (y - 38) * (y - 38) / 80 <= 1) return 'O';
            if ((x - 17) * (x - 17) / 150 + (y - 40) * (y - 40) / 90 <= 1) return 'o';
            if ((x - 35) * (x - 35) / 70 + (y - 35) * (y - 35) / 45 <= 1) return 'D';
            return y > 58 ? 'C' : 'W';
        });
        Haunch(c, P(21, 52), 10, -0.55, -0.05);
        Head(c, P(43, 51 - breath * 0.4), face);
        if (nose) Tail(c, P(11, 54), P(12, 63), P(42, 63), P(54, 56), 3.0);
        else Tail(c, P(11, 54), P(10, 62), P(26, 60), P(40, 59), 3.2);
        var zx = 52 + (int)(zPhase * 3); var zy = 28 - (int)(zPhase * 14);
        c.Stamp(zx, zy, "KKKKK", "...K.", "..K..", ".K...", "KKKKK");
        c.Stamp(zx - 6, zy + 8, "KKKK", "..K.", ".K..", "KKKK");
    });

    // ---- front view (turn) -------------------------------------------------

    private static Canvas Front(double turn) => Draw(c =>
    {
        Tail(c, P(38, 52), P(54, 54), P(54, 36), P(47, 31));
        var body = new Mask().Ellipse(P(32, 46), 11.5, 11);
        AddLeg(body, new Leg(P(27, 48), P(25, 55), P(24, 63)));
        AddLeg(body, new Leg(P(37, 48), P(38, 55), P(38, 63)));
        c.Paint(body, (x, y) => (x - 22) * (x - 22) + (y - 40) * (y - 40) < 70 ? 'O' : (x - 43) * (x - 43) + (y - 47) * (y - 47) < 40 ? 'D' : 'W');
        for (var y = 56; y < 62; y++) c.Ink(32, y, 'K');
        Head(c, P(32, 28), new Face(Turn: turn));
    });

    // ---- stretch -----------------------------------------------------------

    private static Canvas Stretched(double k, Face face, double tailSway) => Draw(c =>
    {
        // k: 0 = standing-like, 1 = chest on the ground, rump high
        var hip = V.Lerp(P(19, 45), P(17, 34), k);
        var chest = V.Lerp(P(37, 45), P(34, 53), k);
        var t = new Torso(hip, 10, V.Lerp(hip, chest, 0.5) + P(0, k), 8, chest, 8);
        Tail(c, hip + P(-5, -5), hip + P(-11, -10), P(hip.X - 8 + tailSway, hip.Y - 25), P(hip.X + 4 + tailSway * 1.5, hip.Y - 22));
        var paw = 40 + 17 * k;
        FarLeg(c, Leg.Hind(hip + P(4, 3), 24, 62));
        FarLeg(c, new Leg(chest + P(3, 2), V.Lerp(P(43, 54), P(48, 58), k), P(paw, 61)));
        Body(c, t, Leg.Hind(hip + P(-1, 3), 16, 63), new Leg(chest + P(0, 3), V.Lerp(P(39, 55), P(45, 59), k), P(paw - 4, 63)));
        Haunch(c, hip + P(0, 2), 8);
        Head(c, V.Lerp(P(44, 30), P(45, 40), k), face);
    });

    // ---- scared arch -------------------------------------------------------

    private static Canvas Arched(double shake, Face face) => Draw(c =>
    {
        var t = new Torso(P(18 + shake, 39), 8, P(28 + shake, 25), 7.5, P(37 + shake, 40), 7.5);
        Tail(c, t.Hip + P(-5, -4), P(9 + shake, 30), P(9, 16), P(13 + shake * 2, 10), 3.0, true);
        FarLeg(c, Leg.Hind(t.Hip + P(4, 3), 24, 62, 0));
        FarLeg(c, Leg.Fore(t.Chest + P(0, 2), 32, 62));
        Body(c, t, Leg.Hind(t.Hip + P(-2, 3), 13, 63, 0), Leg.Fore(t.Chest + P(1, 3), 42, 63));
        // bristling fur along the spine
        foreach (var (x, y) in new[] { (18, 25), (23, 17), (29, 15), (35, 20) })
            c.Stamp(x + (int)shake, y, ".K.", "KOK", "KOK");
        Head(c, P(45 + shake, 46), face);
    });

    // ---- held, struggle, thrown --------------------------------------------

    /// <summary>Hanging by the scruff. sway moves the lower body; paws are given relative to chest and hip.</summary>
    private static Canvas Hang(double sway, Face face, V fore1, V fore2, V hind1, V hind2, double headDx = 0) => Draw(c =>
    {
        var chest = P(31, 32);
        var hip = P(28 + sway, 45);
        Tail(c, hip + P(-5, 2), P(13 + sway, 50), P(12 + sway * 1.5, 64), P(20 + sway * 2.2, 59), 2.8);
        FarLeg(c, new Leg(hip + P(4, 2), V.Lerp(hip, hip + hind2, 0.5) + P(2, 0), hip + hind2));
        FarLeg(c, new Leg(chest + P(4, 0), V.Lerp(chest, chest + fore2, 0.5) + P(2, 0), chest + fore2));
        Body(c, new Torso(hip, 9, V.Lerp(hip, chest, 0.5), 7, chest, 7.5),
            new Leg(hip + P(-3, 3), V.Lerp(hip, hip + hind1, 0.5) + P(-2, 0), hip + hind1),
            new Leg(chest + P(1, 2), V.Lerp(chest, chest + fore1, 0.5) + P(4, -2), chest + fore1));
        Haunch(c, hip, 7.5, -0.35, 0.25);
        Head(c, P(35 + headDx, 19), face);
    });

    private static Canvas Held(double sway, Face face) =>
        Hang(sway, face, P(12, 16), P(15, 11), P(-1, 18), P(9, 17));

    private static IEnumerable<Canvas> Struggle()
    {
        var a = new Face(Eyes.Squeeze, Mouth.Open, Ears.Back);
        var b = new Face(Eyes.Angry, Mouth.Hiss, Ears.Flat);
        yield return Hang(-5, a, P(19, 3), P(11, 15), P(-11, 11), P(14, 13), -1);
        yield return Hang(-2, a, P(15, 11), P(19, 0), P(-6, 17), P(16, 8));
        yield return Hang(3, b, P(9, 18), P(20, 4), P(4, 18), P(3, 17), 2);
        yield return Hang(6, b, P(19, 2), P(12, 14), P(11, 13), P(-9, 13), 1);
        yield return Hang(2, a, P(18, -1), P(16, 9), P(-10, 13), P(13, 12), -1);
        yield return Hang(-3, b, P(11, 16), P(19, 1), P(0, 18), P(15, 9));
    }

    private static IEnumerable<Canvas> Thrown()
    {
        for (var q = 0; q < 4; q++)
        {
            var c = Leap(new(P(23, 34), 10, P(30, 31), 9.5, P(36, 34), 9), P(42, 24), P(18, 50), P(13, 46), P(52, 44), P(47, 48),
                P(8, 34), P(6, 22), P(14, 15), new Face(Eyes.Wide, Mouth.Open, Ears.Back), false);
            c.Rotate(q);
            c.Settle(4);
            yield return c;
        }
    }

    // ---- wall climb --------------------------------------------------------

    /// <summary>A limb whose pad lies flat on the wall (right side of the frame). Near limbs are white, far limbs cream.</summary>
    private static void WallLimb(Canvas c, V root, V knee, V paw, bool near)
    {
        var m = new Mask();
        m.Capsule(root, knee, near ? 4.0 : 3.6, 2.6);
        m.Capsule(knee, paw, 2.6, 2.2);
        m.Ellipse(paw, 2.4, 3.2);
        c.Paint(m, (_, _) => near ? 'W' : 'C');
        c.Ink((int)Math.Round(paw.X) + 1, (int)Math.Round(paw.Y), 'K');
    }

    /// <summary>
    /// Upright on a wall to the right (the app mirrors it for a left wall): belly and pads on the wall, head up, tail hanging.
    /// p is the cycle phase. Diagonal pairs (near fore + far hind, far fore + near hind) move in antiphase on pure sines with
    /// equal reach and pull halves, so the loop reads as stepping whether the cat goes up or backs down the wall.
    /// </summary>
    private static Canvas Climbing(double p) => Draw(c =>
    {
        var s = Sin(p);
        var bob = 0.8 * Sin(2 * p + 0.25);
        var hip = P(43, 48 + bob); var mid = P(44, 40 + bob); var chest = P(46, 32 + bob);
        var sway = 3.0 * Sin(p + 0.25);
        Tail(c, hip + P(-4, 6), P(38, 63), P(26 + sway, 63), P(21 + sway * 1.6, 54 - Math.Abs(sway) * 0.4), 2.8);

        var foreFar = P(56, 23 + 5 * s); var hindFar = P(56, 54 - 3 * s);
        var foreNear = P(57, 23 - 5 * s); var hindNear = P(57, 55 + 3 * s);
        V Knee(V root, V paw, double dx, double dy) => V.Lerp(root, paw, 0.5) + P(dx, dy);
        WallLimb(c, chest + P(2, 0), Knee(chest + P(2, 0), foreFar, 1, 2), foreFar, false);
        WallLimb(c, hip + P(5, 0), P(hip.X + 10, hip.Y - 5 + (54 - hindFar.Y) * 0.5), hindFar, false);

        var body = new Mask().Ellipse(hip, 9, 9.5).Ellipse(chest, 8.5, 8.5).Capsule(hip, mid, 8.5, 8).Capsule(mid, chest, 8, 8.2);
        var rump = hip + P(-4, 1); var saddle = mid + P(-5, -3);
        c.Paint(body, (x, y) =>
        {
            if ((x - rump.X) * (x - rump.X) / 49 + (y - rump.Y) * (y - rump.Y) / 42 <= 1)
                return (x - rump.X + 1) * (x - rump.X + 1) / 36 + (y - rump.Y + 1) * (y - rump.Y + 1) / 30 <= 1 ? 'O' : 'o';
            if ((x - saddle.X) * (x - saddle.X) / 25 + (y - saddle.Y) * (y - saddle.Y) / 36 <= 1) return 'D';
            return x > mid.X + 5 ? 'C' : 'W';
        });
        Head(c, P(40, 19 + bob * 0.5), new Face(Eyes.Open, Mouth.Normal, Ears.Up, 0.75));
        // near hind: a round thigh folded up against the belly, shin down to the pad on the wall
        var knee = P(hip.X + 9, hip.Y - 4 + (hindNear.Y - 55) * 0.5);
        var thigh = new Mask().Ellipse(hip + P(3, 1), 6, 7.5).Capsule(hip + P(4, 0), knee, 4.5, 3.2).Capsule(knee, hindNear, 2.8, 2.3)
            .Ellipse(hindNear, 2.4, 3.2);
        c.Paint(thigh, (_, _) => 'W');
        c.Ink((int)Math.Round(hindNear.X) + 1, (int)Math.Round(hindNear.Y), 'K');
        WallLimb(c, chest + P(1, 1), Knee(chest + P(1, 1), foreNear, 1, 2), foreNear, true);
    });

    // ---- emotions ----------------------------------------------------------

    private static IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy":
                for (var i = 0; i < 4; i++)
                    yield return Standing(new Stand
                    {
                        Tail = 1, TailX = i switch { 0 => -3, 2 => 4, _ => 0 }, Bob = i % 2 == 1 ? -1.5 : 0,
                        HeadDy = i % 2 == 1 ? -2 : 0, Face = new Face(Eyes.Happy, i % 2 == 1 ? Mouth.Open : Mouth.Smile, Turn: 0.5),
                    });
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Standing(new Stand
                    {
                        Tail = 2, TailX = i == 2 ? 2 : 0, HeadDy = i is 1 or 2 ? 11 : 9, HeadDx = 1,
                        Face = new Face(i == 3 ? Eyes.Closed : Eyes.Sad, Mouth.Frown, Ears.Droop, 0.7),
                    });
                break;
            case "sleepy":
            {
                (double Dy, Eyes Ey, Mouth M)[] nod = [(0, Eyes.Half, Mouth.Normal), (2, Eyes.Half, Mouth.Normal), (5, Eyes.Closed, Mouth.Normal), (1, Eyes.Half, Mouth.Open)];
                foreach (var (dy, ey, m) in nod)
                    yield return Sitting(new Sit { HeadDy = dy, Slump = 2, Face = new Face(ey, m, dy > 3 ? Ears.Droop : Ears.Up, 0.6) });
                break;
            }
            case "excited":
            {
                var f = new Face(Eyes.Sparkle, Mouth.Open, Turn: 0.5);
                yield return Standing(new Stand { Tail = 1, TailX = -3, Bob = 2, HeadDy = 1, Face = f });
                yield return Standing(new Stand { Tail = 1, TailX = 1, Bob = -4, HeadDy = -1, Face = f, HindNearY = 60, ForeNearY = 59, HindFarY = 59, ForeFarY = 58 });
                yield return Standing(new Stand { Tail = 1, TailX = 4, Bob = -6, HeadDy = -1, Face = f with { Eyes = Eyes.Happy }, HindNearY = 57, ForeNearY = 55, HindFarY = 56, ForeFarY = 54 });
                yield return Standing(new Stand { Tail = 1, TailX = 0, Face = f });
                break;
            }
            case "grumpy":
                for (var i = 0; i < 4; i++)
                    yield return Sitting(new Sit
                    {
                        TailTip = i switch { 1 => 8, 2 => 3, _ => 0 }, Slump = 3,
                        Face = new Face(Eyes.Angry, Mouth.Frown, Ears.Flat, i == 3 ? 0.9 : 0.3),
                    });
                break;
            case "scared":
                for (var i = 0; i < 4; i++)
                    yield return Arched(i % 2, new Face(Eyes.Tiny, i < 2 ? Mouth.Hiss : Mouth.Open, Ears.Flat, 0.5));
                break;
            case "curious":
            {
                (double Dx, double Dy, int Look, double Tx)[] peek = [(1, 0, 0, 0), (4, 3, 1, 2), (5, 4, 1, -2), (2, -2, 0, 1)];
                foreach (var (dx, dy, look, tx) in peek)
                    yield return Standing(new Stand
                    {
                        Tail = 3, TailX = tx, HeadDx = dx, HeadDy = dy, ForeNearY = dx > 3 ? 57 : 63, ForeNear = dx > 3 ? 46 : 39,
                        Face = new Face(Eyes.Sparkle, Mouth.Normal, dy < 0 ? Ears.Twitch : Ears.Up, 0.6, look),
                    });
                break;
            }
            case "lonely":
            {
                (double Turn, Eyes Ey, double Dy)[] sigh = [(-0.7, Eyes.Sad, 5), (-0.7, Eyes.Sad, 6), (0.2, Eyes.Sad, 4), (0.2, Eyes.Closed, 7)];
                foreach (var (turn, ey, dy) in sigh)
                    yield return Sitting(new Sit { Slump = 4, HeadDy = dy - 2, HeadDx = -1, Face = new Face(ey, Mouth.Frown, Ears.Droop, turn) });
                break;
            }
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    // ---- strip table -------------------------------------------------------

    private static IEnumerable<Canvas> Idle()
    {
        double[] flick = [0, 0, 0, 0, 0, 3, 6, 2, -2, 0, 0, 0, 0, 0, 0, 0, 0];
        for (var i = 0; i < 17; i++)
            yield return Standing(new Stand
            {
                Breath = i % 6 is 2 or 3 or 4 ? 1.6 : 0, HeadDy = i % 6 is 3 or 4 ? -1 : 0,
                TailX = flick[i], TailY = flick[i] > 2 ? 3 : 0,
                Face = new Face(i == 12 ? Eyes.Closed : i is 11 or 13 ? Eyes.Half : Eyes.Open, Ears: i == 15 ? Ears.Twitch : Ears.Up),
            });
    }

    private static IEnumerable<Canvas> IdleA() // looks at the viewer and licks its nose
    {
        yield return Standing(new Stand { Tail = 1, Face = new Face(Turn: 0.3) });
        yield return Standing(new Stand { Tail = 1, TailX = 3, Breath = 1.2, Face = new Face(Turn: 0.1) });
        yield return Standing(new Stand { Tail = 1, TailX = 4, Face = new Face(Eyes.Happy, Mouth.Tongue, Turn: 0.1) });
        yield return Standing(new Stand { Tail = 1, TailX = 1, Breath = 1.2, Face = new Face(Eyes.Closed, Ears: Ears.Twitch, Turn: 0.3) });
    }

    private static IEnumerable<Canvas> SitA()
    {
        for (var i = 0; i < 6; i++)
            yield return Sitting(new Sit
            {
                Breath = i is 2 or 3 ? 1.5 : 0, TailTip = i switch { 3 => 4, 4 => 7, 5 => 3, _ => 0 },
                Face = new Face(i == 1 ? Eyes.Closed : Eyes.Open, Turn: 0.6),
            });
    }

    private static IEnumerable<Canvas> SitB() // washes a paw
    {
        for (var i = 0; i < 6; i++)
        {
            var up = i % 2 == 0;
            yield return Sitting(new Sit
            {
                HeadDx = 1, HeadDy = up ? 3 : 6, PawX = up ? 48 : 47, PawY = up ? 37 : 42,
                Face = new Face(Eyes.Closed, up ? Mouth.Tongue : Mouth.Normal, Turn: 0.5),
            });
        }
    }

    private static IEnumerable<Canvas> Yawn()
    {
        yield return Sitting(new Sit { Face = new Face(Eyes.Half, Turn: 0.4) });
        yield return Sitting(new Sit { HeadDy = -1, Face = new Face(Eyes.Closed, Mouth.Open, Turn: 0.4) });
        yield return Sitting(new Sit { HeadDy = -2, Breath = 1.5, Face = new Face(Eyes.Squeeze, Mouth.Yawn, Ears.Back, 0.4) });
        yield return Sitting(new Sit { HeadDy = -3, Breath = 2, Face = new Face(Eyes.Squeeze, Mouth.Yawn, Ears.Flat, 0.4) });
        yield return Sitting(new Sit { HeadDy = -2, Breath = 1.5, Face = new Face(Eyes.Squeeze, Mouth.Yawn, Ears.Back, 0.4) });
        yield return Sitting(new Sit { Face = new Face(Eyes.Half, Mouth.Tongue, Turn: 0.4) });
    }

    private static IEnumerable<Canvas> Stretch()
    {
        yield return Stretched(0.35, new Face(Eyes.Half), 0);
        yield return Stretched(0.75, new Face(Eyes.Closed), 0);
        yield return Stretched(1, new Face(Eyes.Squeeze, Mouth.Open, Ears.Back, 0.8), -1);
        yield return Stretched(1, new Face(Eyes.Squeeze, Mouth.Yawn, Ears.Back, 0.8), 2);
        yield return Stretched(1, new Face(Eyes.Happy, Mouth.Smile), 0);
        yield return Stretched(0.4, new Face(Eyes.Happy, Mouth.Smile), 0);
    }

    private static IEnumerable<Canvas> Look()
    {
        double[] turns = [0.4, 0, -0.7, -1, -1, -0.4, 0.2, 1];
        int[] look = [-1, -1, -1, -1, 0, 0, 0, 0];
        for (var i = 0; i < turns.Length; i++)
            yield return Standing(new Stand
            {
                HeadDx = turns[i] < 0 ? -3 : 0, HeadDy = i is >= 2 and <= 4 ? -2 : 0, TailX = i % 2 * 2,
                Face = new Face(Turn: turns[i], Look: look[i]),
            });
    }

    // ---- eating ------------------------------------------------------------

    private static IEnumerable<Canvas> Eat() // head down in the bowl, munching
    {
        (double Dy, Eyes Ey, Mouth M)[] munch = [(17, Eyes.Closed, Mouth.Open), (20, Eyes.Closed, Mouth.Normal), (18, Eyes.Happy, Mouth.Tongue), (20, Eyes.Happy, Mouth.Normal)];
        foreach (var (dy, ey, m) in munch)
            yield return Standing(new Stand { Tail = 1, TailX = dy > 18 ? 3 : -1, HeadDx = 4, HeadDy = dy, Face = new Face(ey, m, Turn: 0.3) });
    }

    private static List<Canvas> Canvases(string name) => (name switch
    {
        "eat" => Eat(),
        "idle" => Idle(),
        "walk" => Walk(false),
        "held" => [Held(0, new Face(Eyes.Wide))],
        "idle_a" => IdleA(),
        "walk_a" => Walk(true),
        "run_a" => Run(false),
        "run_b" => Run(true),
        "jump_a" => Jump(false),
        "jump_b" => Jump(true),
        "jump_ant" => [Crouch(2, 0, new Face(Eyes.Open, Ears: Ears.Back), 0), Crouch(4, 2, new Face(Eyes.Wide, Ears: Ears.Back), -4)],
        "land" => [Crouch(5, 0, new Face(Eyes.Closed, Ears: Ears.Back), -8), Crouch(2, 0, new Face(), -3)],
        "land_hard" => [Crouch(7, 0, new Face(Eyes.Squeeze, Mouth.Open, Ears.Flat), -10), Crouch(6, 0, new Face(Eyes.Squeeze, Mouth.Frown, Ears.Flat), -4), Crouch(2, 0, new Face(Eyes.Half, Ears: Ears.Droop), 0)],
        "sit_a" => SitA(),
        "sit_b" => SitB(),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Curl(i is 2 or 3 or 4 ? 2 : 0, false, i / 5.0, new Face(Eyes.Closed, Turn: 0.5, Ears: i == 5 ? Ears.Twitch : Ears.Up))),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Curl(i is 2 or 3 or 4 ? 2 : 0, true, i / 5.0, new Face(Eyes.Closed, Turn: 0.1, Ears: Ears.Droop))),
        "struggle_a" => Struggle(),
        "fidget_look" => Look(),
        "fidget_yawn" => Yawn(),
        "fidget_stretch" => Stretch(),
        "grabbed" => [Hang(0, new Face(Eyes.Wide, Mouth.Open), P(18, 4), P(17, -2), P(-8, 14), P(13, 12)), Held(2, new Face(Eyes.Tiny, Mouth.Open, Ears.Back))],
        "dangling" => new[] { -3.0, 0, 3, 0 }.Select((s, i) => Held(s, new Face(i == 3 ? Eyes.Closed : Eyes.Half, Mouth.Frown, Ears.Droop))),
        "thrown" => Thrown(),
        "turn" => [Front(0), Front(0.5)],
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown v3 animation: " + name, nameof(name)),
    }).ToList();

    /// <summary>
    /// The v2 strips (same names, fps, loop) with the v3 frame counts. The pack format allows 32 animations, so the eat strip
    /// takes the slot of run_b (the second run variant) and the climb strip takes the slot of jump_b (the second jump variant,
    /// the same leap as jump_a with another face); the happy pose reuses idle_happy through a variant.
    /// </summary>
    public static IReadOnlyList<StripSpec> Strips() =>
        PackSpec.Strips.Where(s => s.Name is not ("run_b" or "jump_b"))
            .Append(new StripSpec("eat", 0, 6, true)).Append(new StripSpec("climb", 0, 10, true))
            .Select(s => s with { Frames = Canvases(s.Name).Count }).ToList();

    /// <summary>
    /// The v2 variants without run_b and jump_b (jump_a becomes the only jump, weight 100), plus the happy action
    /// shown with the idle_happy strip.
    /// </summary>
    public static IReadOnlyList<VariantSpec> Variants() =>
        PackSpec.Variants.Where(v => v.Animation is not ("run_b" or "jump_b"))
            .Select(v => v.Animation == "jump_a" ? v with { Weight = 100 } : v)
            .Append(new VariantSpec("happy", "idle_happy", "neutral", 100)).ToList();

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Canvases(animation).Select(c => c.P).ToList();

    /// <summary>All pack files (file name -> bytes). Throws when a strip breaks a budget.</summary>
    public static IReadOnlyDictionary<string, byte[]> Generate()
    {
        var all = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var s in Strips())
        {
            var frames = FramesFor(s.Name);
            foreach (var f in frames)
                for (var i = 0; i < 64; i++)
                    if (f[0, i] != '.' || f[i, 0] != '.' || f[i, 63] != '.') throw new InvalidOperationException($"{s.Name}: art touches a frame edge");

            var strip = GridArt.EncodeStrip(frames);
            if (frames.Count > GridArt.MaxFrames || strip.GetLength(1) > GridArt.MaxStripWidth)
                throw new InvalidOperationException($"{s.Name}: exceeds strip limits");
            all[s.Name + ".png"] = GridArt.EncodePng(strip, 1);
        }
        all["pack.json"] = new UTF8Encoding(false).GetBytes(PackSpec.ManifestJson("Calico Cat", Strips(), Variants()));
        return all;
    }

    /// <summary>Review sheet: one labelled row per strip, frames at the given scale, wrapped after perRow frames.</summary>
    public static byte[] Sheet(int scale, int perRow, Func<string, bool>? include = null)
    {
        const int label = 120;
        var strips = Strips().Where(s => include?.Invoke(s.Name) ?? true).ToList();
        var cell = 64 * scale + 4;
        var height = strips.Sum(s => (s.Frames + perRow - 1) / perRow) * cell;
        var width = label + Math.Min(perRow, strips.Max(s => s.Frames)) * cell;
        using var bmp = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(new SKColor(0x70, 0x78, 0x88));
        using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var back = new SKPaint { Color = new SKColor(0x88, 0x90, 0xA0) };
        using var dot = new SKPaint();
        using var font = new SKFont(SKTypeface.Default, 16);
        var y0 = 0;
        foreach (var s in strips)
        {
            var frames = FramesFor(s.Name);
            canvas.DrawText(s.Name, 6, y0 + 24, SKTextAlign.Left, font, ink);
            for (var i = 0; i < frames.Count; i++)
            {
                var ox = label + i % perRow * cell;
                var oy = y0 + i / perRow * cell;
                canvas.DrawRect(ox, oy, 64 * scale, 64 * scale, back);
                for (var y = 0; y < 64; y++)
                    for (var x = 0; x < 64; x++)
                    {
                        if (frames[i][y, x] == '.') continue;
                        dot.Color = new SKColor(GridArt.Palette[frames[i][y, x]]);
                        canvas.DrawRect(ox + x * scale, oy + y * scale, scale, scale, dot);
                    }
            }
            y0 += (frames.Count + perRow - 1) / perRow * cell;
        }
        canvas.Flush();
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
