// Otter (own art, code-drawn on the CritterArt rig): a long low brown body, a cream muzzle, throat and belly, tiny round
// ears, whisker dots and a thick tapering tail. It runs and bounds, and as a fidget it rolls over (an animation only). The
// roll is a fidget because the cursor prank never shows one: in an idle strip the turning head would drag the cursor about.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Otter : Critter
{
    public override char Fur => 'B';
    public override char Shade => 'D';
    public override char Leg => 'D';
    public override char FarLeg => 'D';
    public override char Belly => 'C';
    public override double BodyRx => 9.5;
    public override double BodyRy => 7.2;
    public override double LegR => 2.2;
    public override double HeadRx => 9.5;
    public override double HeadRy => 7.5;
    public override double MuzzleLen => 7;
    public override double MuzzleR => 4.2;
    public override double BodyY => 50.5;
    public override V HeadAt => P(43, 39);

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        var at = head + (far ? P(1 - back, -7.5 + back) : P(-6.5 - back, -5.5 + back));
        PaintOver(c, new Mask().Ellipse(at, 2.5, 2.5), 'K', (_, _) => far ? 'D' : 'B');
        if (!far) Patch(c, new Mask().Ellipse(at, 1, 1), 'C');
    }

    public override void Tail(Canvas c, V root, double swing)
    {
        var mid = root + Dir(160 + swing * 0.5) * 6;
        var tip = mid + Dir(185 + swing) * 6;
        // Keep it off the frame edge (eating and stretching push the body back), or the tip is cut into a flat stub.
        (mid, tip) = (P(Math.Max(mid.X, 6), mid.Y), P(Math.Max(tip.X, 3.2), tip.Y));
        PaintOver(c, new Mask().Capsule(root, mid, 4.5, 3.6).Capsule(mid, tip, 3.6, 1.6), 'K', (_, _) => 'B');
    }

    public override void Wrap(Canvas c, V body, double puff) =>
        PaintOver(c, new Mask().Capsule(P(15, 52), P(26, 57.8), 3.6, 3.4).Capsule(P(26, 57.8), P(46, 58.6), 3.4, 1.2), 'K', (_, _) => 'B');

    public override void FaceMarks(Canvas c, V head)
    {
        Patch(c, new Mask().Ellipse(head + P(4, 4.5), 8, 4.2), 'C');
        foreach (var (dx, dy) in new[] { (3, 3), (5, 2), (4, 5), (7, 5) }) c.Ink((int)head.X + dx, (int)head.Y + dy, 'g'); // whiskers
    }

    public override void Nose(Canvas c, int x, int y) => c.Stamp(x - 2, y - 1, "KKKK", "KKKK", ".KK.");

    protected override IEnumerable<Canvas> Run() => Bound(4, new CrPose { Ear = 0.5, Mouth = true, Eyes = CrEyes.Happy });

    /// <summary>The roll (fidget_stretch): flat on the belly, then turned over a quarter at a time.</summary>
    private Canvas Turned(int quarters)
    {
        var c = Stand(new CrPose { Loaf = true, Eyes = CrEyes.Happy, Mouth = quarters == 2 });
        c.Rotate(quarters);
        int lo = 63, hi = 0;
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (c.P[y, x] != '.') { lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
        var r = new Canvas();
        for (var y = 0; y < 64; y++)
            for (var x = lo; x <= hi; x++)
                if (c.P[y, x] != '.') r.Set(x - (lo + hi) / 2 + 31, y, c.P[y, x]);
        r.Settle(2); // the otter's ground row
        return r;
    }

    protected override IEnumerable<Canvas>? Flavour(string name) => name != "fidget_stretch" ? null :
        [Turned(0), Turned(1), Turned(2), Turned(2), Turned(3), Turned(0)];

    public override void Food(Canvas c, double left)
    {
        // a little fish
        var len = 3 + 7 * left;
        var a = P(50, 58); var b = a + P(len, 0);
        c.Paint(new Mask().Ellipse(V.Lerp(a, b, 0.5), len * 0.5 + 1, 2.6).Triangle(a + P(1, 0), a + P(-2.5, -3), a + P(-2.5, 2.5)),
            (_, y) => y > 58.5 ? 's' : 'S');
        c.Ink((int)b.X - 1, 57, 'K');
    }

    public override void Front(Canvas c, int look)
    {
        PaintOver(c, new Mask().Capsule(P(40, 56), P(56, 58), 4, 1.5), 'K', (_, _) => 'B');
        var h = FrontBody(c, look) + P(0, 1);
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Ellipse(h + P(sx * 10, -6), 3, 3), 'K', (_, _) => 'B');
        PaintOver(c, new Mask().Ellipse(h, 12, 9), 'K', (_, _) => 'B');
        Patch(c, new Mask().Ellipse(h + P(-3, 4), 5, 4.2).Ellipse(h + P(3, 4), 5, 4.2), 'C');
        FrontEyes(c, h);
        c.Stamp((int)h.X - 2, (int)h.Y + 1, "KKKK", ".KK.");
        c.Stamp((int)h.X - 3, (int)h.Y + 5, "K..K..K", ".KK.KK.");
        foreach (var sx in new[] { -1, 1 })
        {
            c.Ink((int)h.X + sx * 6, (int)h.Y + 3, 'g');
            c.Ink((int)h.X + sx * 7, (int)h.Y + 5, 'g');
        }
    }
}

public static class OtterArt
{
    public const string PackDir = "assets/builtin-pack-otter";
    public const string DisplayName = "Otter";
    private static readonly Otter Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
