// Hedgehog (own art, code-drawn on the CritterArt rig): a small dome of brown spines over a cream face and belly, a
// pointed snout with a black button nose and short legs. It scurries; when scared it bunches into a spiny ball.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Hedgehog : Critter
{
    public override char Fur => 'C';
    public override char Shade => 'g';
    public override char Leg => 'g';
    public override char FarLeg => 'B';
    public override char Belly => 'C';
    public override double BodyRx => 9;
    public override double BodyRy => 8;
    public override double LegR => 2;
    public override double HeadRx => 7.5;
    public override double HeadRy => 6.8;
    public override double MuzzleLen => 10;
    public override double MuzzleR => 2.2;
    public override double BodyY => 51;
    public override V HeadAt => P(40, 46);

    private static char Coat(double x, double y)
    {
        var k = ((int)x * 7 + (int)y * 3 + (int)x * (int)y) % 11;
        return k == 0 ? 'C' : k is 3 or 5 or 8 ? 'D' : 'B';
    }

    /// <summary>A dome with spikes round its upper and back edge.</summary>
    private static void Spines(Canvas c, V at, double rx, double ry, double from, double to)
    {
        var m = new Mask().Ellipse(at, rx, ry);
        for (var a = from; a <= to; a += 21)
        {
            V On(double deg, double k) => at + P(Math.Cos(deg * Math.PI / 180) * rx * k, Math.Sin(deg * Math.PI / 180) * ry * k);
            m.Triangle(On(a - 13, 0.85), On(a - 7, 1.5), On(a + 13, 0.85));
        }
        PaintOver(c, m, 'K', Coat);
    }

    public override void BodyMarks(Canvas c, V haunch, V chest) =>
        Spines(c, V.Lerp(haunch, chest, 0.35) + P(-1.5, -2), BodyRx + 3, BodyRy + 1, 160, 310);

    public override void Thigh(Canvas c, V haunch) { }

    public override void FaceMarks(Canvas c, V head) => Spines(c, head + P(-4.5, -3.5), 4.5, 4, 180, 290);

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        if (far) return;
        var at = head + P(-1.5 - back * 1.5, -5.5 + back * 1.5);
        PaintOver(c, new Mask().Ellipse(at, 2.4, 2.6), 'K', (_, _) => 'g');
        Patch(c, new Mask().Ellipse(at, 1, 1.2), 'P');
    }

    public override void Nose(Canvas c, int x, int y) => c.Stamp(x - 1, y - 1, ".KK.", "KKWK", ".KK.");

    protected override IEnumerable<Canvas> Walk(bool happy) =>
        Gait(3, 2, 0.6, new CrPose { Eyes = happy ? CrEyes.Happy : CrEyes.Open });

    protected override IEnumerable<Canvas> Run() => Gait(4.5, 3, 1, new CrPose { Ear = 0.7, Mouth = true });

    private static Canvas Ball(double dx) => Draw(c =>
    {
        var at = P(31 + dx, 49);
        Spines(c, at, 12, 10.5, 0, 345);
        c.Stamp((int)at.X + 6, (int)at.Y + 2, "KK", "KK");
        c.Stamp((int)at.X + 1, (int)at.Y + 1, "K...K", ".KKK.");
        c.Settle(3);
    });

    protected override IEnumerable<Canvas>? Flavour(string name) => name != "idle_scared" ? null :
        Enumerable.Range(0, 4).Select(i => Ball(i % 2 == 0 ? -0.5 : 0.5));

    public override void Food(Canvas c, double left)
    {
        // an apple
        var at = P(55, 59.5 - 4 * left);
        c.Paint(new Mask().Ellipse(at, 2 + 3 * left, 1.5 + 2.8 * left), (x, y) => x < at.X && y < at.Y ? 'P' : 'R');
        c.Stamp((int)at.X, (int)(at.Y - 2.8 * left) - 3, ".V", "B.");
    }

    public override void Front(Canvas c, int look)
    {
        foreach (var sx in new[] { -1, 1 })
            c.Paint(new Mask().Ellipse(P(32 + sx * 7, 59.2), 4, 2.2), (_, _) => 'g');
        Spines(c, P(32, 47), 14, 13, 150, 395);
        var h = P(32 + look, 46);
        PaintOver(c, new Mask().Ellipse(h + P(0, 2), 9, 9.5), 'K', (_, _) => 'C');
        foreach (var sx in new[] { -1, 1 }) PaintOver(c, new Mask().Ellipse(h + P(sx * 8, -5), 2.6, 2.6), 'K', (_, _) => 'g');
        foreach (var dx in new[] { -6, 3 }) c.Stamp((int)h.X + dx, (int)h.Y - 2, ".KK.", "KKWK", "KKKK", ".KK.");
        c.Stamp((int)h.X - 2, (int)h.Y + 3, ".KKK.", "KKWKK", ".KKK.");
        c.Stamp((int)h.X - 2, (int)h.Y + 8, "K...K", ".KKK.");
    }
}

public static class HedgehogArt
{
    public const string PackDir = "assets/builtin-pack-hedgehog";
    public const string DisplayName = "Hedgehog";
    private static readonly Hedgehog Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
