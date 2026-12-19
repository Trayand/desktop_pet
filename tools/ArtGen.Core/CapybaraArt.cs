// Capybara (own art, code-drawn on the CritterArt rig): a tan barrel of a body, a long blunt head, tiny round ears, a
// small high eye and no tail. Calm: heavy lids, and a little orange balanced on its head when it is happy.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Capybara : Critter
{
    public override char Fur => 'g';
    public override char Shade => 'B';
    public override char Leg => 'B';
    public override char FarLeg => 'D';
    public override char Belly => 'g';
    public override char MuzzleColour => 'B';
    public override double BodyRx => 12;
    public override double BodyRy => 10;
    public override double LegR => 2.6;
    public override double HeadRx => 8.5;
    public override double HeadRy => 8;
    public override double MuzzleLen => 9;
    public override double MuzzleR => 6;
    public override double BodyY => 47.5;
    public override V HeadAt => P(41.5, 35);
    public override CrEyes Rest => CrEyes.Half;

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        var at = head + (far ? P(-back * 2, -9 + back) : P(-5 - back * 2, -7.5 + back * 1.5));
        PaintOver(c, new Mask().Ellipse(at, 2.8, 3), 'K', (_, _) => 'B');
        if (!far) Patch(c, new Mask().Ellipse(at + P(0.3, 0.3), 1.2, 1.4), 'D');
    }

    public override void Nose(Canvas c, int x, int y) => c.Stamp(x - 2, y - 1, "KK", ".K");

    public override void EyeAt(Canvas c, int x, int y, CrEyes e) => base.EyeAt(c, x - 1, y - 2, e);

    private static void Orange(Canvas c, V at)
    {
        PaintOver(c, new Mask().Ellipse(at, 4, 3.8), 'K', (x, y) => x < at.X - 1 && y < at.Y - 1 ? 'Y' : 'N');
        c.Stamp((int)at.X, (int)at.Y - 5, ".VV", "v..");
    }

    protected override IEnumerable<Canvas> Walk(bool happy) =>
        Gait(2.5, 2.2, 0.6, new CrPose { Eyes = happy ? CrEyes.Happy : CrEyes.Open });

    protected override IEnumerable<Canvas> Run() => Gait(4, 3.5, 1.2, new CrPose { Ear = 0.6 });

    protected override IEnumerable<Canvas>? Flavour(string name) => name != "idle_happy" ? null :
        Enumerable.Range(0, 6).Select(i => Stand(new CrPose { Eyes = CrEyes.Happy, Puff = i is 2 or 3 ? 0.5 : 0 },
            after: c => Orange(c, P(42 + (i is 1 or 2 ? 0.6 : 0), 22.5 - (i is 4 ? 1 : 0)))));

    public override void Food(Canvas c, double left)
    {
        // a slice of melon
        var at = P(55, 59);
        c.Paint(new Mask().Ellipse(at, 3 + 4 * left, 2.4 + 2.5 * left), (_, y) => y > at.Y + 1 ? 'v' : y > at.Y ? 'M' : 'R');
    }

    public override void Front(Canvas c, int look)
    {
        var h = FrontBody(c, look);
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Ellipse(h + P(sx * 8, -10), 3, 3.2), 'K', (_, _) => 'B');
        PaintOver(c, new Mask().Capsule(h + P(0, -3), h + P(0, 4), 9.5, 10), 'K', (_, _) => 'g');
        Patch(c, new Mask().Ellipse(h + P(0, 7), 7.5, 5.5), 'B');
        foreach (var dx in new[] { -8, 5 }) c.Stamp((int)h.X + dx, (int)h.Y - 4, "KKKK", "KKWK", ".KK.");
        c.Stamp((int)h.X - 4, (int)h.Y + 3, "KK....KK");
        c.Stamp((int)h.X - 3, (int)h.Y + 8, "KKKKKKK");
    }
}

public static class CapybaraArt
{
    public const string PackDir = "assets/builtin-pack-capybara";
    public const string DisplayName = "Capybara";
    private static readonly Capybara Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
