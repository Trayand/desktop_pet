// Giant panda (own art, code-drawn on the CritterArt rig): a big round white body, dark legs, shoulders, round ears and
// eye patches. It ambles, sits up with bamboo and dozes a lot.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Panda : Critter
{
    public override char Fur => 'W';
    public override char Shade => 'C';
    public override char Leg => 'D';
    public override char FarLeg => 'D';
    public override char Belly => 'W';
    public override double BodyRx => 11.5;
    public override double BodyRy => 10.5;
    public override double LegR => 3.3;
    public override double HeadRx => 10.5;
    public override double HeadRy => 9.6;
    public override double MuzzleR => 3.8;
    public override double BodyY => 47;
    public override V HeadAt => P(42.5, 34);

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        var at = head + (far ? P(3 - back * 2, -9 + back * 2) : P(-6.5 - back * 2, -7.5 + back * 3));
        PaintOver(c, new Mask().Ellipse(at, 4.2, 4.2), 'K', (_, _) => 'D');
    }

    public override void Tail(Canvas c, V root, double swing) =>
        PaintOver(c, new Mask().Ellipse(root + P(-1.5, -2 - swing / 25), 3.4, 3.2), 'K', (_, _) => 'W');

    public override void BodyMarks(Canvas c, V haunch, V chest) =>
        Patch(c, new Mask().Capsule(chest + P(-1, -10), chest + P(2, 9), 4.4, 4.4), 'D');

    public override void FaceMarks(Canvas c, V head) =>
        Patch(c, new Mask().Capsule(head + P(2.5, -2), head + P(0.5, 1.5), 3.6, 3.3), 'D');

    public override void EyeAt(Canvas c, int x, int y, CrEyes e)
    {
        // on a dark patch the eye needs a white rim and white lids
        switch (e)
        {
            case CrEyes.Open: c.Stamp(x - 1, y - 2, ".WW.", "WKWW", "WKKW", ".WW."); break;
            case CrEyes.Wide: c.Stamp(x - 2, y - 3, ".WWW.", "WWWWW", "WKKWW", "WKKWW", ".WWW."); break;
            case CrEyes.Half: c.Stamp(x - 1, y - 1, "WWWW", ".KK."); break;
            case CrEyes.Angry: c.Stamp(x - 2, y - 2, "W....", ".WWWW", "..WKW"); break;
            case CrEyes.Closed: c.Stamp(x - 2, y, "W...W", ".WWW."); break;
            case CrEyes.Happy: c.Stamp(x - 2, y - 1, ".WWW.", "W...W"); break;
            case CrEyes.Squeeze: c.Stamp(x - 1, y - 2, "WW..", "..WW", "WW.."); break;
        }
    }

    protected override IEnumerable<Canvas> Walk(bool happy) =>
        Gait(2.5, 2.5, 0.6, new CrPose { Eyes = happy ? CrEyes.Happy : CrEyes.Open });

    protected override IEnumerable<Canvas> Run() => Gait(4, 4, 1.5, new CrPose { Mouth = true, Ear = 0.3 });

    public override void Food(Canvas c, double left) => RedPanda.Bamboo(c, left);

    public override void Front(Canvas c, int look)
    {
        var h = FrontBody(c, look);
        Patch(c, new Mask().Ellipse(P(32, 43), 14, 4.5), 'D');
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Ellipse(h + P(sx * 10, -8.5), 4.6, 4.6), 'K', (_, _) => 'D');
        PaintOver(c, new Mask().Ellipse(h, 13, 11), 'K', (_, _) => 'W');
        foreach (var sx in new[] { -1, 1 })
            Patch(c, new Mask().Capsule(h + P(sx * 4, -1.5), h + P(sx * 6.5, 2), 3.4, 3), 'D');
        foreach (var dx in new[] { -6, 3 }) c.Stamp((int)h.X + dx, (int)h.Y - 2, ".WW.", "WKWW", "WKKW", ".WW.");
        c.Stamp((int)h.X - 1, (int)h.Y + 3, "KKK", ".K.");
        c.Stamp((int)h.X - 2, (int)h.Y + 6, "K...K", ".KKK.");
    }
}

public static class PandaArt
{
    public const string PackDir = "assets/builtin-pack-panda";
    public const string DisplayName = "Panda";
    private static readonly Panda Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
