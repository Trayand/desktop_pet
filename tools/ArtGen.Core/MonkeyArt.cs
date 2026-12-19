// Monkey (own art, code-drawn on the CritterArt rig): brown coat, a cream face, big round side ears and a long tail that
// curls at the tip. It climbs, leaps, scratches its head and chatters.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Monkey : Critter
{
    public override char Fur => 'B';
    public override char Shade => 'D';
    public override char Leg => 'B';
    public override char FarLeg => 'D';
    public override char Belly => 'C';
    public override double BodyRx => 8.5;
    public override double BodyRy => 8;
    public override double LegR => 2;
    public override double HeadRx => 9.5;
    public override double HeadRy => 9;
    public override double BodyY => 48.5;
    public override V HeadAt => P(42, 35);

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        if (far) return; // the side view shows one big ear
        var at = head + P(-8 - back, -0.5 + back * 1.5);
        PaintOver(c, new Mask().Ellipse(at, 4.4, 4.8), 'K', (_, _) => 'B');
        Patch(c, new Mask().Ellipse(at, 2.4, 2.8), 'C');
    }

    private static void Curly(Canvas c, V[] at)
    {
        var m = new Mask();
        for (var i = 0; i + 1 < at.Length; i++) m.Capsule(at[i], at[i + 1], 1.7, 1.7);
        PaintOver(c, m, 'K', (_, _) => 'B');
    }

    public override void Tail(Canvas c, V root, double swing)
    {
        var a = root + Dir(175 + swing * 0.5) * 4.5;
        var b = a + Dir(245 + swing * 0.5) * 7.5;
        var d = b + Dir(275 + swing) * 7;
        var e = d + Dir(345 + swing) * 4.5;
        var f = e + Dir(70 + swing) * 3.5;
        var g = f + Dir(160 + swing) * 2.5;
        Curly(c, [root, a, b, d, e, f, g]);
    }

    public override void Wrap(Canvas c, V body, double puff) =>
        Curly(c, [P(15, 52), P(20, 58.5), P(30, 59.3), P(44, 59), P(50, 57.5), P(49, 54.5), P(46, 55)]);

    public override void FaceMarks(Canvas c, V head)
    {
        Patch(c, new Mask().Ellipse(head + P(3, -2), 4, 4.4).Ellipse(head + P(5, 3), 7.5, 4.6), 'C');
        foreach (var (x, y) in new[] { (-1.0, -9.0), (1.0, -10.0), (2.0, -9.0) }) // a little tuft
            c.Set((int)(head.X + x), (int)(head.Y + y), 'K');
    }

    public override void Nose(Canvas c, int x, int y) => c.Stamp(x - 2, y + 1, "K.K");

    protected override IEnumerable<Canvas> Walk(bool happy) =>
        Gait(3.5, 3.5, 1, new CrPose { Tail = 5, Eyes = happy ? CrEyes.Happy : CrEyes.Open });

    protected override IEnumerable<Canvas>? Flavour(string name) => name != "idle_a" ? null :
    [ // scratching its head
        Stand(new CrPose { Paw = P(34, 29), Tail = 10 }),
        Stand(new CrPose { Paw = P(32, 27), Tail = 15, Eyes = CrEyes.Closed }),
        Stand(new CrPose { Paw = P(35, 27), Tail = 10, Eyes = CrEyes.Closed, Mouth = true }),
        Stand(new CrPose { Paw = P(32, 28), Tail = 0, Eyes = CrEyes.Happy }),
    ];

    public override void Food(Canvas c, double left)
    {
        // a banana lying on the ground, shorter with every bite
        var len = 3 + 8 * left;
        var a = P(49, 58.5); var m = a + P(len * 0.5, 1); var b = a + P(len, -1.5);
        c.Paint(new Mask().Capsule(a, m, 1.6, 2.4).Capsule(m, b, 2.4, 1.2), (_, y) => y > 59.8 ? 'y' : 'Y');
        c.Stamp((int)b.X, (int)b.Y - 2, "B", "B");
    }

    public override void Front(Canvas c, int look)
    {
        Curly(c, [P(40, 56), P(50, 55), P(54, 47), P(53, 40), P(49, 39), P(49, 43)]);
        var h = FrontBody(c, look);
        foreach (var sx in new[] { -1, 1 })
        {
            PaintOver(c, new Mask().Ellipse(h + P(sx * 12, -1), 4.6, 5), 'K', (_, _) => 'B');
            Patch(c, new Mask().Ellipse(h + P(sx * 12.5, -1), 2.4, 2.8), 'C');
        }
        PaintOver(c, new Mask().Ellipse(h, 11, 10), 'K', (_, _) => 'B');
        Patch(c, new Mask().Ellipse(h + P(-4, -2), 4.6, 4.6).Ellipse(h + P(4, -2), 4.6, 4.6).Ellipse(h + P(0, 4), 8.5, 5.2), 'C');
        FrontEyes(c, h, -4);
        c.Stamp((int)h.X - 1, (int)h.Y + 2, "K.K");
        c.Stamp((int)h.X - 3, (int)h.Y + 5, "K.....K", ".KKKKK.");
    }
}

public static class MonkeyArt
{
    public const string PackDir = "assets/builtin-pack-monkey";
    public const string DisplayName = "Monkey";
    private static readonly Monkey Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
