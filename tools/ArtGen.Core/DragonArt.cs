// Baby dragon (own art, code-drawn on the CritterArt rig): red with a yellow belly, two little cream horns, a ridge of
// yellow spikes, wings that are tiny when folded and spread wide to fly and glide (ADR 0023), and a tail with an arrow tip.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Dragon : Critter
{
    public override char Fur => 'R';
    public override char Shade => 'r';
    public override char Leg => 'R';
    public override char FarLeg => 'r';
    public override char Belly => 'Y';
    public override char MuzzleColour => 'R';
    public override double BodyRx => 9.5;
    public override double BodyRy => 8.8;
    public override double HeadRx => 9.5;
    public override double HeadRy => 8.8;
    public override double MuzzleLen => 8;
    public override double MuzzleR => 4.4;

    private static void Horn(Canvas c, V root, V tip, char col) =>
        PaintOver(c, new Mask().Triangle(root + P(-2.4, 1), root + P(2.6, 0), tip), 'K', (_, _) => col);

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        var root = head + (far ? P(2, -7) : P(-4, -6.5));
        Horn(c, root, root + Dir(-110 - back * 45) * 8.5, far ? 'g' : 'C');
    }

    public override void Tail(Canvas c, V root, double swing)
    {
        var mid = root + Dir(175 + swing * 0.5) * 7;
        var d = Dir(220 + swing);
        var tip = mid + d * 8;
        PaintOver(c, new Mask().Capsule(root, mid, 4.5, 3).Capsule(mid, tip, 3, 1.5), 'K', (_, _) => 'R');
        var side = P(-d.Y, d.X);
        PaintOver(c, new Mask().Triangle(tip + side * 4, tip - side * 4, tip + d * 5.5), 'K', (_, _) => 'Y');
    }

    public override void Wrap(Canvas c, V body, double puff)
    {
        PaintOver(c, new Mask().Capsule(P(15, 52), P(26, 57.6), 3.6, 3.4).Capsule(P(26, 57.6), P(45, 58.6), 3.4, 1.4), 'K', (_, _) => 'R');
        PaintOver(c, new Mask().Triangle(P(44, 55), P(44, 60.5), P(52, 58.5)), 'K', (_, _) => 'Y');
    }

    public override void BodyMarks(Canvas c, V haunch, V chest)
    {
        Ridge(c, haunch, chest);
        var root = V.Lerp(haunch, chest, 0.75) + P(0, -2);
        var wing = new Mask().Triangle(root, root + P(-3, -10), root + P(-13, -10)).Triangle(root, root + P(-13, -10), root + P(-12, -1))
            .Triangle(root, root + P(-12, -1), root + P(-6, 2));
        PaintOver(c, wing, 'K', (_, _) => 'N');
        c.Paint(new Mask().Capsule(root, root + P(-11, -9), 0.7, 0.5), (_, _) => 'r');
    }

    public override void BodyMarks(Canvas c, V haunch, V chest, CrPose g)
    {
        if (g.Wing is null) BodyMarks(c, haunch, chest);
        else Ridge(c, haunch, chest);
    }

    private void Ridge(Canvas c, V haunch, V chest)
    {
        foreach (var t in new[] { -0.45, 0.05, 0.55 }) // the ridge
        {
            var at = V.Lerp(haunch, chest, t) + P(0, -BodyRy + 1.2);
            PaintOver(c, new Mask().Triangle(at + P(-3, 1), at + P(3, 1), at + P(-1.5, -4)), 'K', (_, _) => 'Y');
        }
    }

    /// <summary>A spread wing: a bony arm along <paramref name="deg"/> with a scalloped membrane behind it.</summary>
    private static void Spread(Canvas c, V root, double deg, char membrane)
    {
        var d = Dir(deg);
        V n1 = P(-d.Y, d.X), n2 = P(d.Y, -d.X);
        var back = -n1.X + n1.Y >= -n2.X + n2.Y ? n1 : n2; // the membrane hangs back / down from the arm
        var tip = root + d * 23;
        var mid = root + d * 13 + back * 4;
        // three scallops along the trailing edge
        V outer = root + d * 16 + back * 11, inner = root + d * 7 + back * 12, heel = root + back * 6;
        var wing = new Mask().Triangle(root, tip, mid).Triangle(mid, tip, outer).Triangle(root, mid, root + d * 11 + back * 7)
            .Triangle(root, root + d * 11 + back * 7, inner).Triangle(root, inner, heel);
        PaintOver(c, wing, 'K', (_, _) => membrane);
        c.Paint(new Mask().Capsule(root, tip, 1.2, 0.6), (_, _) => 'r');
    }

    private static V WingRoot(V haunch, V chest) => V.Lerp(haunch, chest, 0.6) + P(0, -6);

    public override void FarSide(Canvas c, V haunch, V chest, CrPose g)
    {
        // the far wing sits a little ahead and is turned the other way, so both read
        if (g.Wing is { } deg) Spread(c, WingRoot(haunch, chest) + P(3, -2), deg < 0 ? Math.Min(deg + 50, -90) : deg - 30, 'n');
    }

    public override void NearSide(Canvas c, V haunch, V chest, CrPose g)
    {
        if (g.Wing is { } deg) Spread(c, WingRoot(haunch, chest), deg, 'N');
    }

    private Canvas Aloft(double dy, double wing, double tilt = 5) => Stand(new CrPose
    {
        Dy = dy, Tilt = tilt, Stretch = 1, Ear = 0.4, Tail = 8, Wing = wing,
        FrontX = -2, FrontLift = 5, HindX = -3, HindLift = 5,
    });

    protected override IEnumerable<Canvas>? Flavour(string name) => name switch
    {
        "fly" => [Aloft(-4, -105), Aloft(-5, -142), Aloft(-7, 158), Aloft(-5, -142)],
        "glide" => [Aloft(-5, -136, 8), Aloft(-5, -144, 8)],
        _ => null,
    };

    public override void FaceMarks(Canvas c, V head) => Patch(c, new Mask().Ellipse(head + P(4, 6), 7, 3), 'Y');

    public override void Nose(Canvas c, int x, int y) => c.Stamp(x - 1, y, "K.K");

    public override void Food(Canvas c, double left)
    {
        // a hot pepper
        var len = 3 + 7 * left;
        var a = P(48.5, 58.5);
        c.Paint(new Mask().Capsule(a, a + P(len, -1), 1, 2.6), (_, y) => y > 59 ? 'n' : 'N');
        c.Stamp((int)(a.X + len), 54, ".V", "VV");
    }

    public override void Front(Canvas c, int look)
    {
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Triangle(P(32 + sx * 6, 45), P(32 + sx * 22, 32), P(32 + sx * 18, 49))
                .Triangle(P(32 + sx * 6, 45), P(32 + sx * 18, 49), P(32 + sx * 7, 52)), 'K', (_, _) => 'N');
        PaintOver(c, new Mask().Capsule(P(42, 57), P(54, 57), 3.5, 1.5), 'K', (_, _) => 'R');
        var h = FrontBody(c, look);
        foreach (var sx in new[] { -1, 1 }) Horn(c, h + P(sx * 6, -7.5), h + P(sx * 9, -15), 'C');
        PaintOver(c, new Mask().Ellipse(h, 11.5, 9.5), 'K', (_, _) => 'R');
        Patch(c, new Mask().Ellipse(h + P(0, 5), 7, 4), 'Y');
        FrontEyes(c, h, -4);
        c.Stamp((int)h.X - 2, (int)h.Y + 3, "K...K");
        c.Stamp((int)h.X - 3, (int)h.Y + 6, "K.....K", ".KKKKK.");
    }
}

public static class DragonArt
{
    public const string PackDir = "assets/builtin-pack-dragon";
    public const string DisplayName = "Baby dragon";
    private static readonly Dragon Rig = new();

    public static IReadOnlyList<string> Names => PetPack.WingedStripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor, PetPack.FlightStrips);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants(), PetPack.FlightStrips);
}
