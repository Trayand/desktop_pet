// Shared side-view rig for the four-legged animals (fox, red panda, panda, monkey, capybara, hedgehog, sheep, otter,
// axolotl, baby dragon): own art, drawn in code
// with the v3 cat's Mask/Canvas, same method as the rabbit. Faces RIGHT (facesLeft = false). Each species is its own file and
// supplies its colours, proportions, ears, tail, face markings, food and signature moves; the rig supplies the poses of the
// cat's 32 strips. The muzzle is always the front-most thing in the upper half of the art (the cursor prank holds the cursor
// there), and it keeps one height through idle, walk, run and the happy strips, so a grab does not move it.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal enum CrEyes { Open, Half, Closed, Happy, Wide, Angry, Squeeze }

/// <summary>One pose of the rig. Offsets are art px; positive Y is down, Tilt is nose up in degrees.</summary>
internal sealed record CrPose
{
    public double Dx, Dy, Tilt, Low, Stretch, Puff, HX, HY;
    public double FrontX, FrontLift, HindX, HindLift;
    public double Tail;              // tail swing in degrees, positive = higher
    public double Ear;               // 0 up, 1 laid back
    public V? Paw;                   // near front paw raised to this point (behind the muzzle)
    public bool Sit;                 // upright on the haunches
    public bool Loaf;                // lying on the belly, legs tucked
    public CrEyes Eyes = CrEyes.Open;
    public bool Mouth;
    public bool Blush = true;
    public double? Wing;             // a spread wing's screen direction (ADR 0023); null = folded or none
}

internal abstract class Critter
{
    protected static V P(double x, double y) => new(x, y);

    /// <summary>Screen direction: 0 = right, positive turns clockwise on screen (down), -90 = up.</summary>
    protected static V Dir(double deg) => P(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));

    private static V Rot(V p, V c, double deg)
    {
        double co = Math.Cos(-deg * Math.PI / 180), s = Math.Sin(-deg * Math.PI / 180);
        var v = p - c;
        return c + P(v.X * co - v.Y * s, v.X * s + v.Y * co);
    }

    /// <summary>Paints a shape over the art: dark outline against empty space, a softer <paramref name="inner"/> line over the body.</summary>
    protected static void PaintOver(Canvas c, Mask m, char inner, Func<double, double, char> fill)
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

    /// <summary><see cref="PaintOver"/> for art that is not on this rig (the snake).</summary>
    internal static void PaintShape(Canvas c, Mask m, char inner, Func<double, double, char> fill) => PaintOver(c, m, inner, fill);

    /// <summary>Recolours painted pixels inside the mask, leaving the outline.</summary>
    protected static void Patch(Canvas c, Mask m, char col)
    {
        for (var y = 0; y < Mask.N; y++)
            for (var x = 0; x < Mask.N; x++)
                if (m.M[y, x] && c.P[y, x] is not ('.' or 'K')) c.P[y, x] = col;
    }

    // ---- the species ------------------------------------------------------------

    public abstract char Fur { get; }
    public abstract char Shade { get; }
    public abstract char Leg { get; }
    public abstract char FarLeg { get; }
    public abstract char Belly { get; }
    public virtual double BodyRx => 10;
    public virtual double BodyRy => 9;
    public virtual double LegR => 2.4;
    public virtual double HeadRx => 9;
    public virtual double HeadRy => 8.2;
    public virtual double MuzzleLen => 8;
    public virtual double MuzzleR => 3.6;
    public virtual char MuzzleColour => Belly;
    public virtual double BodyY => 49;
    public virtual V HeadAt => P(42, 36);
    /// <summary>The default eyes when a pose has them open (the capybara keeps its lids low).</summary>
    public virtual CrEyes Rest => CrEyes.Open;

    public abstract void Ear(Canvas c, V head, double back, bool far);
    public virtual void Tail(Canvas c, V root, double swing) { }
    /// <summary>The tail wrapped round the front of a curled-up sleeper.</summary>
    public virtual void Wrap(Canvas c, V body, double puff) { }
    public virtual void FaceMarks(Canvas c, V head) { }
    /// <summary>The blush under the open eye.</summary>
    public virtual char Cheek => 'P';
    /// <summary>The near hind thigh drawn over the body (a woolly or spiny coat hides it).</summary>
    public virtual void Thigh(Canvas c, V haunch) =>
        PaintOver(c, new Mask().Ellipse(haunch + P(0, 2.5), BodyRx * 0.62, BodyRy * 0.68), Shade, (_, _) => Fur);
    public virtual void BodyMarks(Canvas c, V haunch, V chest) { }
    /// <summary>The body markings for a pose (a winged species leaves the folded wing off while it is spread).</summary>
    public virtual void BodyMarks(Canvas c, V haunch, V chest, CrPose g) => BodyMarks(c, haunch, chest);
    /// <summary>Parts of a pose behind everything else, and in front of everything else (the spread wings).</summary>
    public virtual void FarSide(Canvas c, V haunch, V chest, CrPose g) { }
    public virtual void NearSide(Canvas c, V haunch, V chest, CrPose g) { }
    public virtual void Nose(Canvas c, int x, int y) => c.Stamp(x - 1, y, "KKK", "KKK", ".K.");
    public virtual void EyeAt(Canvas c, int x, int y, CrEyes e)
    {
        switch (e)
        {
            case CrEyes.Open: c.Stamp(x - 1, y - 2, ".KK.", "KKWK", "KKKK", ".KK."); break;
            case CrEyes.Wide: c.Stamp(x - 2, y - 3, ".KKK.", "KKWWK", "KKWKK", "KKKKK", ".KKK."); break;
            case CrEyes.Half: c.Stamp(x - 1, y - 1, "KKKK", "KKWK", ".KK."); break;
            case CrEyes.Angry: c.Stamp(x - 2, y - 2, "K....", ".KKKK", ".KKWK", "..KK."); break;
            case CrEyes.Closed: c.Stamp(x - 2, y, "K...K", ".KKK."); break;
            case CrEyes.Happy: c.Stamp(x - 2, y - 1, ".KKK.", "K...K"); break;
            case CrEyes.Squeeze: c.Stamp(x - 1, y - 2, "KK..", "..KK", "KK.."); break;
        }
    }
    /// <summary>The food on the ground in front of the pet, <paramref name="left"/> of 1 remaining.</summary>
    public abstract void Food(Canvas c, double left);
    public abstract void Front(Canvas c, int look);

    // ---- the rig ----------------------------------------------------------------

    public Canvas Stand(CrPose g, Action<Canvas>? before = null, Action<Canvas>? after = null) => Fit(Draw(c =>
    {
        before?.Invoke(c);
        var by = BodyY;
        var pv = P(28, by);
        var low = g.Low + (g.Loaf ? 59.5 - BodyRy - by : 0);
        V T(V p) => Rot(p + P(0, low), pv, g.Tilt) + P(g.Dx, g.Dy);

        V haunch, chest, head;
        if (g.Sit)
        {
            haunch = P(25 + g.Dx, 59.5 - BodyRy + g.Dy);
            chest = P(32 + g.Dx, 59.5 - BodyRy - 8 + g.Dy);
            head = P(37 + g.Dx + g.HX, 59.5 - BodyRy - 17 + g.Dy + g.HY);
        }
        else
        {
            haunch = T(P(22 - g.Stretch, by));
            chest = T(P(33 + g.Stretch * 0.6, by - 0.5));
            head = T(HeadAt + P(g.Stretch + g.HX, g.HY));
        }

        var ground = 59.2 + g.Dy;
        var hipF = g.Sit ? chest + P(3, 2) : chest + P(3, 3);
        var hipB = haunch + P(-2, 3);
        var front = g.Sit ? P(39 + g.FrontX + g.Dx, ground - g.FrontLift) : P(38 + g.FrontX + g.Dx, ground - g.FrontLift);
        var hind = g.Sit ? P(31 + g.HindX + g.Dx, ground - g.HindLift) : P(19 + g.HindX + g.Dx, ground - g.HindLift);
        if (g.Loaf) { front = P(43 + g.FrontX + g.Dx, ground); hind = P(27 + g.Dx, ground); hipF = front - P(5, 1); hipB = hind - P(5, 1); }

        void Limb(V hip, V paw, char col, bool near)
        {
            var m = new Mask().Capsule(hip, paw, LegR + 0.7, LegR).Ellipse(paw + P(1.2, 0), LegR + 0.9, 1.9);
            if (near) PaintOver(c, m, 'K', (_, _) => col);
            else c.Paint(m, (_, _) => col);
        }

        if (!g.Loaf)
        {
            Limb(hipB + P(3.5, -1), hind + P(4, -0.4), FarLeg, false);
            Limb(hipF + P(-3.5, -1), front + P(-4, -0.4), FarLeg, false);
        }
        FarSide(c, haunch, chest, g);
        Ear(c, head, g.Ear, true);
        Tail(c, haunch + P(-BodyRx + 2.5, -1), g.Tail);

        var body = new Mask().Ellipse(haunch, BodyRx + g.Puff, BodyRy + g.Puff)
            .Capsule(haunch, chest, BodyRy + g.Puff - 0.5, BodyRy + g.Puff - 1.5)
            .Ellipse(chest, BodyRx - 1.5 + g.Puff, BodyRy - 0.5 + g.Puff)
            .Capsule(chest, head + P(-2, 3), 6, 5.5);
        PaintOver(c, body, Shade, (x, y) => In(x, y, chest + P(5, 3), 6.5, 6.5) ? Belly : Fur);
        BodyMarks(c, haunch, chest, g);

        // thigh, then the near legs
        Thigh(c, haunch);
        Limb(hipB, hind, Leg, true);
        if (g.Paw is null) Limb(hipF, front, Leg, true);

        var skull = new Mask().Ellipse(head, HeadRx, HeadRy)
            .Capsule(head + P(3, 2), head + P(MuzzleLen, 2.5), MuzzleR + 0.8, MuzzleR);
        PaintOver(c, skull, Shade, (x, y) => In(x, y, head + P(MuzzleLen - 2, 4), MuzzleR + 2.5, MuzzleR + 0.3) ? MuzzleColour : Fur);
        FaceMarks(c, head);
        Ear(c, head, g.Ear, false);
        Features(c, head, g);

        if (g.Paw is { } raised)
        {
            var arm = new Mask().Capsule(hipF, raised, LegR + 0.7, LegR).Ellipse(raised, LegR + 0.6, LegR + 0.4);
            PaintOver(c, arm, 'K', (_, _) => Leg);
        }
        NearSide(c, haunch, chest, g);
        after?.Invoke(c);
    }));

    private void Features(Canvas c, V head, CrPose g)
    {
        var e = g.Eyes == CrEyes.Open ? Rest : g.Eyes;
        int ex = (int)Math.Round(head.X + 2.6), ey = (int)Math.Round(head.Y - 1.6);
        EyeAt(c, ex, ey, e);
        int nx = (int)Math.Round(head.X + MuzzleLen + MuzzleR - 1.8), ny = (int)Math.Round(head.Y + 0.5);
        Nose(c, nx, ny);
        int mx = nx - 2, my = ny + 4;
        if (g.Mouth) c.Stamp(mx - 2, my - 1, "KKKK", "KppK", ".KK.");
        else { c.Ink(mx - 1, my, 'K'); c.Ink(mx, my, 'K'); c.Ink(mx + 1, my - 1, 'K'); }
        if (g.Blush) { c.Ink(ex - 3, ey + 5, Cheek); c.Ink(ex - 2, ey + 5, Cheek); c.Ink(ex - 1, ey + 5, Cheek); }
    }

    /// <summary>Nudges the art sideways when a stretched pose would touch the frame edge.</summary>
    private static Canvas Fit(Canvas c)
    {
        int lo = 63, hi = 0;
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (c.P[y, x] != '.') { lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
        var dx = lo < 1 ? 1 - lo : hi > 62 ? 62 - hi : 0;
        var top = false;
        for (var x = 0; x < 64; x++) top |= c.P[0, x] != '.';
        if (dx == 0 && !top) return c;
        var r = new Canvas();
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (c.P[y, x] != '.') r.Set(x + dx, y + (top ? 1 : 0), c.P[y, x]);
        return r;
    }

    /// <summary>Curled up asleep: a round back, the head resting on the ground and the tail wrapped round the front.</summary>
    protected Canvas Curl(double puff, double headTip, int zPhase) => Fit(Draw(c =>
    {
        var body = P(27, 59.5 - BodyRy - 1.5 - puff * 0.5);
        var head = P(39 + headTip, 59.5 - HeadRy + 0.3);
        PaintOver(c, new Mask().Ellipse(body, BodyRx + 4 + puff, BodyRy + 1.5 + puff * 0.5), Shade, (_, _) => Fur);
        BodyMarks(c, body + P(-4, 1), body + P(6, 1));
        Ear(c, head, 0.6, true);
        var skull = new Mask().Ellipse(head, HeadRx, HeadRy - 0.6)
            .Capsule(head + P(3, 2), head + P(MuzzleLen, 3), MuzzleR + 0.6, MuzzleR - 0.4);
        PaintOver(c, skull, 'K', (x, y) => In(x, y, head + P(MuzzleLen - 2, 4), MuzzleR + 2.5, MuzzleR + 0.3) ? MuzzleColour : Fur);
        FaceMarks(c, head);
        Ear(c, head, 0.6, false);
        Features(c, head, new CrPose { Eyes = CrEyes.Closed });
        Wrap(c, body, puff);
        Zzz(c, 53, 30, zPhase / 6.0);
    }));

    /// <summary>The amble: near and far legs a half step apart, the head level.</summary>
    protected IEnumerable<Canvas> Gait(double half, double lift, double bob, CrPose basis)
    {
        for (var i = 0; i < 6; i++)
        {
            var p = i / 6.0;
            var f = Step(p, 0, 0, half, lift);
            var b = Step(p + 0.5, 0, 0, half, lift);
            yield return Stand(basis with
            {
                Dy = i % 3 == 1 ? -bob : 0, FrontX = f.X, FrontLift = -f.Y, HindX = b.X, HindLift = -b.Y,
                Tail = basis.Tail + Sin(p) * 8,
            });
        }
    }

    /// <summary>The bound: gathered, stretched out, landing.</summary>
    protected IEnumerable<Canvas> Bound(double height, CrPose basis)
    {
        (double Y, double Stretch, double FX, double FL, double HX, double HL)[] k =
        [
            (0, -1, -3, 0, 4, 0), (-0.5, 1, 1, 3, -2, 0), (-1, 2, 4, 3, -5, 3),
            (-1, 2, 4, 1, -4, 4), (-0.5, 1, 2, 0, 0, 3), (0, -1, -2, 1, 4, 1),
        ];
        foreach (var (y, st, fx, fl, hx, hl) in k)
            yield return Stand(basis with
            {
                Dy = y * height, Stretch = st, FrontX = fx, FrontLift = fl, HindX = hx, HindLift = hl,
                Tail = basis.Tail + st * 6,
            });
    }

    protected virtual IEnumerable<Canvas> Walk(bool happy) =>
        Gait(3, 3, 0.8, new CrPose { Eyes = happy ? CrEyes.Happy : CrEyes.Open });

    protected virtual IEnumerable<Canvas> Run() => Bound(3, new CrPose { Ear = 0.5, Mouth = true });

    /// <summary>Species flavour over the standard emotion poses; null = the standard one.</summary>
    protected virtual IEnumerable<Canvas>? Flavour(string name) => null;

    private IEnumerable<Canvas> Emotion(string e)
    {
        switch (e)
        {
            case "happy": // one paw waves, tail up
                for (var i = 0; i < 6; i++)
                    yield return Stand(new CrPose
                    {
                        Eyes = CrEyes.Happy, Mouth = i % 3 != 0, Tail = i % 2 == 0 ? 25 : -5,
                        Paw = P(45 + (i % 2) * 2, 51 - (i % 2) * 3),
                    });
                break;
            case "excited": // little hops on the hind feet, the head held level
                for (var i = 0; i < 6; i++)
                {
                    var up = i % 2 == 1;
                    yield return Stand(new CrPose
                    {
                        Eyes = up ? CrEyes.Happy : CrEyes.Wide, Mouth = up, Tail = up ? 28 : -10,
                        FrontLift = up ? 5 : 0, FrontX = up ? 2 : 0, Dy = up ? -2 : 0, HY = up ? 1 : 0,
                    });
                }
                break;
            case "sad":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new CrPose
                    {
                        HY = 5 + (i is 1 or 2 ? 1 : 0), Ear = 1, Tail = -30, Blush = false,
                        Eyes = i == 3 ? CrEyes.Closed : CrEyes.Half,
                    });
                break;
            case "sleepy":
            {
                (double Y, CrEyes E)[] nod = [(0, CrEyes.Half), (2, CrEyes.Half), (4.5, CrEyes.Closed), (2.5, CrEyes.Half)];
                foreach (var (y, eyes) in nod)
                    yield return Stand(new CrPose { Sit = true, HY = y, Ear = y / 6, Tail = -30, Eyes = eyes });
                break;
            }
            case "grumpy":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new CrPose
                    {
                        HY = 3, Ear = 0.9, Tail = i % 2 == 0 ? 18 : -18, Puff = i % 2 * 0.6, Blush = false, Eyes = CrEyes.Angry,
                    });
                break;
            case "scared": // flattened and trembling
                for (var i = 0; i < 4; i++)
                    yield return Stand(new CrPose
                    {
                        Low = 2.5, Dx = i % 2 == 0 ? -0.5 : 0.5, Ear = 1, HY = 3, HX = -2, Tail = -35, Blush = false,
                        Eyes = CrEyes.Wide, Mouth = i % 2 == 1,
                    });
                break;
            case "curious": // sits up and tips its head
                yield return Stand(new CrPose { Tilt = 8, FrontLift = 4 });
                yield return Stand(new CrPose { Sit = true, Eyes = CrEyes.Wide });
                yield return Stand(new CrPose { Sit = true, HY = 2, HX = 2, Ear = 0.4, Eyes = CrEyes.Wide });
                yield return Stand(new CrPose { Sit = true, HY = -1 });
                break;
            case "lonely":
                for (var i = 0; i < 4; i++)
                    yield return Stand(new CrPose
                    {
                        Sit = true, HY = 5 + (i is 1 or 2 ? 0.8 : 0), Ear = 0.9, Tail = -35, Blush = false,
                        Eyes = i == 3 ? CrEyes.Closed : CrEyes.Half,
                    });
                break;
            default: throw new ArgumentException("unknown emotion: " + e);
        }
    }

    private Canvas Air(double dy, double tilt, double reach, CrEyes eyes, bool mouth) => Stand(new CrPose
    {
        Dy = dy, Tilt = tilt, Stretch = 1.5, Ear = 0.4, Tail = 15 - tilt, Eyes = eyes, Mouth = mouth,
        FrontX = 2 + reach, FrontLift = 5, HindX = -3 - reach, HindLift = 4 + reach,
    });

    /// <summary>Held up by the scruff: the body tips upright and the feet dangle.</summary>
    private Canvas Hold(double sway, CrEyes eyes, bool mouth, double kick = 0) => Stand(new CrPose
    {
        Tilt = 36 + sway * 3, Dx = 2 + sway, Dy = -6, HX = -3, HY = 3, Ear = 0.6, Tail = -20 + sway * 10, Eyes = eyes, Mouth = mouth,
        Blush = false, FrontX = 1 - kick * 2, FrontLift = 8 + kick * 2, HindX = 1 + kick * 2, HindLift = 1 - kick * 2,
    });

    private Canvas Climbing(double p)
    {
        var s = Sin(p);
        var c = Stand(new CrPose
        {
            Dx = -1, Dy = -3, Ear = 0.5, Tail = 0, Stretch = s,
            FrontX = 2 + s * 3, FrontLift = -1 + Math.Max(0, -s) * 3, HindX = -s * 3, HindLift = Math.Max(0, s) * 3,
        });
        c.Rotate(3); // nose up, feet on the right wall
        int right = 0, low = 0, top = 63, left = 63;
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (c.P[y, x] != '.') { right = Math.Max(right, x); left = Math.Min(left, x); low = Math.Max(low, y); top = Math.Min(top, y); }
        int dx = Math.Max(1 - left, 62 - right), dy = Math.Max(1 - top, 60 - low);
        var r = new Canvas();
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (c.P[y, x] != '.') r.Set(x + dx, y + dy, c.P[y, x]);
        return r;
    }

    private Canvas Bite(double left, double hy, CrEyes eyes, bool mouth) =>
        Stand(new CrPose { Tilt = -5, Dx = -4, HY = hy, Ear = 0.2, Tail = 10, Eyes = eyes, Mouth = mouth }, after: c => Food(c, left));

    private IEnumerable<Canvas> Eat()
    {
        yield return Bite(1, 2, CrEyes.Wide, false);
        yield return Bite(0.85, 10, CrEyes.Happy, true);
        yield return Bite(0.7, 8, CrEyes.Happy, false);
        yield return Bite(0.55, 10, CrEyes.Happy, true);
        yield return Bite(0.4, 8, CrEyes.Happy, false);
        yield return Bite(0.3, 0, CrEyes.Happy, false);
    }

    private IEnumerable<Canvas> Build(string name) => Flavour(name) ?? name switch
    {
        "idle" => Enumerable.Range(0, 8).Select(i => Stand(new CrPose
        {
            Puff = i % 4 is 1 or 2 ? 0.4 : 0, Tail = i is 2 or 3 ? 8 : i is 5 or 6 ? -6 : 0, Eyes = i == 3 ? CrEyes.Closed : CrEyes.Open,
        })),
        "walk" => Walk(false),
        "walk_a" => Walk(true),
        "run_a" => Run(),
        "held" => Enumerable.Range(0, 4).Select(i => Hold(i switch { 0 => -0.6, 2 => 0.6, _ => 0 }, i == 3 ? CrEyes.Half : CrEyes.Wide, false)),
        "idle_a" => // tail swishes and an ear flicks
        [
            Stand(new CrPose { Tail = 20 }), Stand(new CrPose { Tail = 35, Ear = 0.7 }),
            Stand(new CrPose { Tail = 5, Eyes = CrEyes.Closed }), Stand(new CrPose { Tail = -15, Eyes = CrEyes.Happy }),
        ],
        "jump_a" =>
        [
            Air(-5, 14, 0, CrEyes.Happy, false), Air(-9, 7, 2, CrEyes.Happy, true),
            Air(-8, -8, 2, CrEyes.Happy, true), Air(-4, -7, 0, CrEyes.Wide, false),
        ],
        "jump_ant" => [Stand(new CrPose { Low = 1.5, Ear = 0.3, Tail = 15 }), Stand(new CrPose { Low = 3, Ear = 0.6, Tail = 25, Eyes = CrEyes.Wide })],
        "land" => [Stand(new CrPose { Low = 3, Puff = 0.8, Tail = 30, Eyes = CrEyes.Closed }), Stand(new CrPose { Low = 1 })],
        "land_hard" =>
        [
            Stand(new CrPose { Low = 4, HY = 8, Ear = 1, Puff = 1, Tail = 35, HindX = -2, FrontX = 3, Eyes = CrEyes.Squeeze, Mouth = true, Blush = false }),
            Stand(new CrPose { Low = 3, HY = 4, Ear = 0.8, Tail = -10, Eyes = CrEyes.Squeeze, Blush = false }),
            Stand(new CrPose { Low = 1, Ear = 0.2, Eyes = CrEyes.Half }),
        ],
        "sit_a" => Enumerable.Range(0, 6).Select(i => Stand(new CrPose
        {
            Sit = true, Puff = i is 2 or 3 ? 0.5 : 0, Tail = i is 3 or 4 ? -20 : -30, Eyes = i == 3 ? CrEyes.Closed : CrEyes.Open,
        })),
        "sit_b" => Enumerable.Range(0, 6).Select(i => Stand(new CrPose // grooming a paw
        {
            Sit = true, Tail = -30, HY = i is 0 or 5 ? 0 : 3, Paw = i is 0 or 5 ? null : P(44 + i % 2, 46 - (i % 2) * 2 - BodyRy + 9),
            Eyes = i is 0 ? CrEyes.Open : i is 5 ? CrEyes.Happy : CrEyes.Closed,
        })),
        "sleep_a" => Enumerable.Range(0, 6).Select(i => Curl(i is 2 or 3 or 4 ? 0.7 : 0, 0, i)),
        "sleep_b" => Enumerable.Range(0, 6).Select(i => Stand(new CrPose // flat on its belly, chin down
        {
            Loaf = true, HY = 59.5 - HeadRy - HeadAt.Y - (59.5 - BodyRy - BodyY), HX = 1, Ear = 0.9, Tail = 0,
            Puff = i is 2 or 3 or 4 ? 0.6 : 0, Eyes = CrEyes.Closed,
        }, after: c => Zzz(c, 53, 34, i / 6.0))),
        "struggle_a" => Enumerable.Range(0, 6).Select(i => Hold(i % 2 == 0 ? -1 : 1, i % 2 == 0 ? CrEyes.Squeeze : CrEyes.Angry, true, i % 2 == 0 ? 1.5 : -1)),
        "fidget_look" =>
        [
            Stand(new CrPose()), Stand(new CrPose { HX = -2, Eyes = CrEyes.Wide }), Stand(new CrPose { HX = -3, HY = -2, Eyes = CrEyes.Wide }),
            Stand(new CrPose { HX = 1, HY = -2 }), Stand(new CrPose { Tail = 20 }), Stand(new CrPose { Eyes = CrEyes.Happy }),
        ],
        "fidget_yawn" =>
        [
            Stand(new CrPose { Eyes = CrEyes.Half }), Stand(new CrPose { Tilt = 4, Eyes = CrEyes.Closed, Mouth = true }),
            Stand(new CrPose { Tilt = 9, HY = -1, Ear = 0.7, Eyes = CrEyes.Squeeze, Mouth = true }),
            Stand(new CrPose { Tilt = 10, HY = -1, Ear = 0.9, Puff = 0.6, Eyes = CrEyes.Squeeze, Mouth = true }),
            Stand(new CrPose { Tilt = 3, Ear = 0.3, Eyes = CrEyes.Closed }), Stand(new CrPose { Eyes = CrEyes.Half }),
        ],
        "fidget_stretch" =>
        [
            Stand(new CrPose { FrontX = 2, HY = 2, Eyes = CrEyes.Half }),
            Stand(new CrPose { Tilt = -8, FrontX = 4, HY = 3, Stretch = 1, Tail = 20, Eyes = CrEyes.Closed }),
            Stand(new CrPose { Tilt = -12, FrontX = 5, HY = 4, Stretch = 2, Tail = 30, Eyes = CrEyes.Squeeze, Mouth = true }),
            Stand(new CrPose { Tilt = -12, FrontX = 5, HY = 4, Stretch = 2.2, Tail = 35, Eyes = CrEyes.Squeeze }),
            Stand(new CrPose { Tilt = -5, FrontX = 3, HY = 2, Tail = 15, Eyes = CrEyes.Happy }),
            Stand(new CrPose { Eyes = CrEyes.Happy }),
        ],
        "grabbed" => [Hold(0, CrEyes.Wide, true, 1.5), Hold(0.5, CrEyes.Wide, false, -0.5)],
        "dangling" => new[] { -1.0, 0, 1, 0 }.Select((s, i) => Hold(s, i == 3 ? CrEyes.Closed : CrEyes.Half, false, s * 0.4)),
        "thrown" =>
        [
            Stand(new CrPose { Dy = -7, Tilt = 20, Ear = 1, Tail = -15, HindX = -3, HindLift = 6, FrontX = 3, FrontLift = 9, Eyes = CrEyes.Wide, Mouth = true }),
            Stand(new CrPose { Dy = -8, Tilt = 6, Ear = 1, Tail = 10, HindX = -4, HindLift = 8, FrontX = 4, FrontLift = 5, Eyes = CrEyes.Squeeze, Mouth = true }),
            Stand(new CrPose { Dy = -7, Tilt = -15, Ear = 1, Tail = 30, HindX = -3, HindLift = 9, FrontX = 4, Eyes = CrEyes.Wide, Mouth = true }),
            Stand(new CrPose { Dy = -8, Tilt = 0, Ear = 0.8, Tail = 0, HindX = -4, HindLift = 6, FrontX = 4, FrontLift = 7, Eyes = CrEyes.Squeeze, Blush = false }),
        ],
        "turn" => [Draw(c => Front(c, 0)), Draw(c => Front(c, 1))],
        "eat" => Eat(),
        "climb" => Enumerable.Range(0, 6).Select(i => Climbing(i / 6.0)),
        _ when name.StartsWith("idle_", StringComparison.Ordinal) => Emotion(name[5..]),
        _ => throw new ArgumentException("unknown critter animation: " + name, nameof(name)),
    };

    public IReadOnlyList<char[,]> FramesFor(string animation) => Build(animation).Select(c => c.P).ToList();

    // ---- shared pieces for the front view ----------------------------------------

    /// <summary>Feet, round body and head seen from the front; the species adds ears, markings and face.</summary>
    protected V FrontBody(Canvas c, int look)
    {
        foreach (var sx in new[] { -1, 1 })
            c.Paint(new Mask().Ellipse(P(32 + sx * 8, 59.2), 5, 2.4), (_, _) => Leg);
        PaintOver(c, new Mask().Ellipse(P(32, 49), BodyRx + 1.5, BodyRy + 1), 'K', (x, y) => In(x, y, P(32, 51), 6.5, 7) ? Belly : Fur);
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Capsule(P(32 + sx * 5, 48), P(32 + sx * 4, 58.5), 2.6, 2.6), Shade, (_, _) => Leg);
        return P(32 + look, 34);
    }

    protected static void FrontEyes(Canvas c, V h, int y = -3)
    {
        foreach (var dx in new[] { -6, 3 }) c.Stamp((int)h.X + dx, (int)h.Y + y, ".KK.", "KKWK", "KKKK", ".KK.");
    }
}
