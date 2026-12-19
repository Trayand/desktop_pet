// Red panda (own art, code-drawn on the CritterArt rig): rust coat, dark legs and belly, white muzzle, cheek and brow
// patches, white ears and a fat ringed tail it wraps round itself to nap.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class RedPanda : Critter
{
    public override char Fur => 'o';
    public override char Shade => 'B';
    public override char Leg => 'D';
    public override char FarLeg => 'D';
    public override char Belly => 'D';
    public override char MuzzleColour => 'W';
    public override double BodyRx => 9.5;
    public override double BodyRy => 9;
    public override double HeadRx => 10;
    public override double HeadRy => 8.8;
    public override double MuzzleR => 3.2;

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        var root = head + (far ? P(3, -5) : P(-6, -4.5));
        var tip = root + Dir(-105 - back * 50 + (far ? 30 : 0)) * 8.5;
        var m = new Mask().Triangle(root + P(-4.2, 1.5), root + P(4.2, -1), tip).Ellipse(V.Lerp(root, tip, 0.5), 3.4, 3.2);
        PaintOver(c, m, 'K', (_, _) => far ? 'C' : 'W');
        if (!far) Patch(c, new Mask().Capsule(root + P(0, -0.5), V.Lerp(root, tip, 0.55), 2.2, 0.9), 'D');
    }

    // Rings along the tail: rust and cream by distance from the root.
    private static void Ringed(Canvas c, V a, V b, V d, double r)
    {
        var m = new Mask().Capsule(a, b, r - 1.5, r).Capsule(b, d, r, 2.2);
        var whole = Math.Sqrt((d.X - a.X) * (d.X - a.X) + (d.Y - a.Y) * (d.Y - a.Y));
        var u = P((d.X - a.X) / whole, (d.Y - a.Y) / whole);
        PaintOver(c, m, 'B', (x, y) => (int)Math.Floor(((x - a.X) * u.X + (y - a.Y) * u.Y + 40) / 3.6) % 2 == 0 ? 'C' : 'o');
        Patch(c, new Mask().Ellipse(d, 3, 3), 'D');
    }

    public override void Tail(Canvas c, V root, double swing)
    {
        var mid = root + Dir(182 + swing) * 6.5;
        var tip = mid + Dir(232 + swing * 1.3) * 10;
        Ringed(c, root, mid, tip, 5);
    }

    public override void Wrap(Canvas c, V body, double puff) => Ringed(c, P(16, 50), P(24, 57.2), P(48, 58), 4.4);

    public override void FaceMarks(Canvas c, V head)
    {
        Patch(c, new Mask().Ellipse(head + P(1, 5), 5.5, 3.4), 'W');                     // cheek
        Patch(c, new Mask().Ellipse(head + P(3.5, -6), 2.6, 1.7), 'W');                  // brow spot
        Patch(c, new Mask().Capsule(head + P(2.5, 0), head + P(1, 6), 1.1, 0.9), 'B');   // the tear mark
    }

    public override void Food(Canvas c, double left) => Bamboo(c, left);

    internal static void Bamboo(Canvas c, double left)
    {
        var top = 56 - 16 * left;
        c.Paint(new Mask().Capsule(P(58, 59.5), P(58, top), 1.8, 1.8), (_, y) => (int)y % 6 == 0 ? 'v' : 'V');
        foreach (var (dx, dy) in new[] { (-4, 1), (-5, 6) })
            c.Paint(new Mask().Capsule(P(58, Math.Min(58, top + dy + 3)), P(58 + dx, Math.Min(57, top + dy)), 1.2, 0.6), (_, _) => 'M');
    }

    public override void Front(Canvas c, int look)
    {
        Ringed(c, P(40, 55), P(48, 55), P(55, 42), 4.4);
        var h = FrontBody(c, look);
        foreach (var sx in new[] { -1, 1 })
        {
            var tip = h + P(sx * 12, -12);
            PaintOver(c, new Mask().Triangle(h + P(sx * 3, -7), h + P(sx * 12, -1), tip).Ellipse(h + P(sx * 9, -7), 3.6, 3.6), 'K', (_, _) => 'W');
            Patch(c, new Mask().Ellipse(h + P(sx * 9, -7), 2, 2), 'D');
        }
        PaintOver(c, new Mask().Ellipse(h, 12, 9.5), 'K', (_, _) => 'o');
        foreach (var sx in new[] { -1, 1 })
        {
            Patch(c, new Mask().Ellipse(h + P(sx * 7.5, 3.5), 3.8, 3.6), 'W');
            Patch(c, new Mask().Ellipse(h + P(sx * 4.5, -5.5), 2.2, 1.6), 'W');
        }
        Patch(c, new Mask().Ellipse(h + P(0, 4.5), 4.5, 3.6), 'W');
        FrontEyes(c, h);
        c.Stamp((int)h.X - 1, (int)h.Y + 2, "KKK", ".K.");
        c.Stamp((int)h.X - 2, (int)h.Y + 5, "K...K", ".KKK.");
    }
}

public static class RedPandaArt
{
    public const string PackDir = "assets/builtin-pack-redpanda";
    public const string DisplayName = "Red panda";
    private static readonly RedPanda Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
