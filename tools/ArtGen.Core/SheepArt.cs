// Sheep (own art, code-drawn on the CritterArt rig): a puffy white fleece, a dark face with floppy ears, thin dark legs
// and a wool tuft on its head. A gentle walk with a little hop in it.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Sheep : Critter
{
    public override char Fur => 'W';
    public override char Shade => 'C';
    public override char Leg => 'D';
    public override char FarLeg => 'D';
    public override char Belly => 'W';
    public override char MuzzleColour => 'D';
    public override double BodyRx => 10;
    public override double BodyRy => 8.5;
    public override double LegR => 2;
    public override double HeadRx => 8.5;
    public override double HeadRy => 8;
    public override double MuzzleR => 3.6;
    public override double BodyY => 47.5;
    public override V HeadAt => P(43, 36);

    /// <summary>A cloud: an ellipse with round bumps along its edge, with a few curls.</summary>
    private static void Fleece(Canvas c, V at, double rx, double ry, double bump)
    {
        var m = new Mask().Ellipse(at, rx, ry);
        for (var a = 0; a < 360; a += 36) m.Ellipse(at + P(Dir(a).X * rx * 0.92, Dir(a).Y * ry * 0.92), bump, bump);
        PaintOver(c, m, 'K', (x, y) =>
            y > at.Y + ry * 0.6 || ((int)x % 6 == 1 && (int)y % 5 == 2) || ((int)x % 6 == 2 && (int)y % 5 == 1) ? 'C' : 'W');
    }

    public override void BodyMarks(Canvas c, V haunch, V chest) =>
        Fleece(c, V.Lerp(haunch, chest, 0.45), BodyRx + 4, BodyRy, 3.8);

    public override void Thigh(Canvas c, V haunch) { }

    public override void Tail(Canvas c, V root, double swing) =>
        PaintOver(c, new Mask().Ellipse(root + P(-3.5, -2 - swing * 0.08), 4, 3.6), 'K', (_, _) => 'W');

    public override void FaceMarks(Canvas c, V head)
    {
        Patch(c, new Mask().Ellipse(head + P(3, 1.5), 7.2, 7).Capsule(head + P(3, 2), head + P(MuzzleLen, 2.5), MuzzleR + 0.8, MuzzleR), 'D');
        PaintOver(c, new Mask().Ellipse(head + P(-1, -7), 4.5, 3.4).Ellipse(head + P(3.5, -6.5), 3.2, 2.8).Ellipse(head + P(-5, -4.5), 3.2, 3),
            'K', (_, _) => 'W');
    }

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        if (far) return;
        var root = head + P(-3, -2.5);
        var tip = root + Dir(165 - back * 30) * 8;
        PaintOver(c, new Mask().Capsule(root, tip, 2.2, 2.8), 'K', (_, _) => 'D');
        Patch(c, new Mask().Capsule(V.Lerp(root, tip, 0.4), tip, 0.8, 1.2), 'P');
    }

    public override void Nose(Canvas c, int x, int y) => c.Stamp(x - 1, y, "PP.", ".P.");

    public override void EyeAt(Canvas c, int x, int y, CrEyes e)
    {
        // white eyes: black ones would be lost on the dark face
        switch (e)
        {
            case CrEyes.Closed: c.Stamp(x - 2, y, "W...W", ".WWW."); break;
            case CrEyes.Happy: c.Stamp(x - 2, y - 1, ".WWW.", "W...W"); break;
            case CrEyes.Squeeze: c.Stamp(x - 1, y - 2, "WW..", "..WW", "WW.."); break;
            case CrEyes.Half: c.Stamp(x - 1, y - 1, "WWWW", "WKKW", ".WW."); break;
            case CrEyes.Angry: c.Stamp(x - 2, y - 2, "W....", ".WWWW", ".WKKW", "..WW."); break;
            case CrEyes.Wide: c.Stamp(x - 2, y - 3, ".WWW.", "WWWWW", "WKKWW", "WKKWW", ".WWW."); break;
            default: c.Stamp(x - 1, y - 2, ".WW.", "WKKW", "WKKW", ".WW."); break;
        }
    }

    protected override IEnumerable<Canvas> Walk(bool happy) =>
        Gait(2.5, 2.5, 1.8, new CrPose { Eyes = happy ? CrEyes.Happy : CrEyes.Open });

    protected override IEnumerable<Canvas> Run() => Bound(3, new CrPose { Ear = 0.5, Mouth = true });

    public override void Food(Canvas c, double left)
    {
        // a tuft of grass
        var h = 3 + 9 * left;
        foreach (var (x, dx) in new[] { (52, -2), (55, 0), (58, 2), (54, 1) })
            c.Paint(new Mask().Capsule(P(x, 59.5), P(x + dx, 59.5 - h), 1.2, 0.6), (_, y) => y < 55 ? 'M' : 'V');
    }

    public override void Front(Canvas c, int look)
    {
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Capsule(P(32 + sx * 6, 52), P(32 + sx * 6, 59), 2.6, 2.6), 'K', (_, _) => 'D');
        Fleece(c, P(32, 47), 13, 9, 4);
        var h = P(32 + look, 34);
        foreach (var sx in new[] { -1, 1 })
            PaintOver(c, new Mask().Capsule(h + P(sx * 6, -2), h + P(sx * 13, 1), 2.4, 3), 'K', (_, _) => 'D');
        PaintOver(c, new Mask().Ellipse(h + P(0, 1), 8.5, 9.5), 'K', (_, _) => 'D');
        PaintOver(c, new Mask().Ellipse(h + P(0, -8), 6, 4).Ellipse(h + P(-5, -6), 3.5, 3).Ellipse(h + P(5, -6), 3.5, 3), 'K', (_, _) => 'W');
        foreach (var dx in new[] { -6, 3 }) c.Stamp((int)h.X + dx, (int)h.Y - 2, ".WW.", "WKKW", "WKKW", ".WW.");
        c.Stamp((int)h.X - 2, (int)h.Y + 5, "PP.PP", "..P..");
    }
}

public static class SheepArt
{
    public const string PackDir = "assets/builtin-pack-sheep";
    public const string DisplayName = "Sheep";
    private static readonly Sheep Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
