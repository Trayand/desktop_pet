// Axolotl (own art, code-drawn on the CritterArt rig): pink, with a wide round head, three feathery gills on each side, a
// broad smile, stubby legs and a long flat tail fin. Slow; it mostly sits and stares.
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Axolotl : Critter
{
    public override char Fur => 'P';
    public override char Shade => 'p';
    public override char Leg => 'P';
    public override char FarLeg => 'p';
    public override char Belly => 'W';
    public override char MuzzleColour => 'P';
    public override char Cheek => 'R';
    public override double BodyRx => 9;
    public override double BodyRy => 6.8;
    public override double LegR => 1.9;
    public override double HeadRx => 11;
    public override double HeadRy => 8.2;
    public override double MuzzleLen => 6;
    public override double MuzzleR => 5;
    public override double BodyY => 51;
    public override V HeadAt => P(41, 42);

    private static void Gill(Canvas c, V root, double deg, double len)
    {
        var tip = root + Dir(deg) * len;
        var m = new Mask().Capsule(root, tip, 1.8, 1.2);
        foreach (var t in new[] { 0.55, 0.95 })
        {
            var at = V.Lerp(root, tip, t);
            m.Capsule(at, at + Dir(deg - 65) * 2.6, 1, 0.8).Capsule(at, at + Dir(deg + 65) * 2.6, 1, 0.8);
        }
        PaintOver(c, m, 'K', (_, _) => 'R');
    }

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        if (far)
        {
            Gill(c, head + P(1, -5), -82 - back * 30, 9);
            return;
        }
        Gill(c, head + P(-6, -4), -122 - back * 25, 9.5);
        Gill(c, head + P(-8, 0), -165 - back * 12, 9.5);
        Gill(c, head + P(-7, 4), 160 - back * 8, 8);
    }

    public override void Tail(Canvas c, V root, double swing)
    {
        var mid = root + Dir(175 + swing * 0.5) * 7;
        var tip = mid + Dir(190 + swing) * 9;
        PaintOver(c, new Mask().Capsule(root, mid, 4, 5).Capsule(mid, tip, 5, 1), 'p', (_, y) => Math.Abs(y - mid.Y) > 2.6 ? 'p' : 'P');
    }

    public override void Wrap(Canvas c, V body, double puff) =>
        PaintOver(c, new Mask().Capsule(P(15, 52), P(26, 57.6), 3.6, 3.8).Capsule(P(26, 57.6), P(47, 58.6), 3.8, 1), 'K', (_, _) => 'P');

    public override void Nose(Canvas c, int x, int y) => c.Ink(x - 1, y, 'p');

    public override void FaceMarks(Canvas c, V head) => // the wide smile
        c.Stamp((int)head.X + 3, (int)head.Y + 3, "K.........", ".KK....KKK", "...KKKK...");

    public override void EyeAt(Canvas c, int x, int y, CrEyes e)
    {
        if (e == CrEyes.Open) c.Stamp(x - 1, y - 1, ".KK.", "KKWK", ".KK.");
        else base.EyeAt(c, x, y, e);
    }

    protected override IEnumerable<Canvas> Walk(bool happy) =>
        Gait(2, 2, 0.4, new CrPose { Eyes = happy ? CrEyes.Happy : CrEyes.Open });

    protected override IEnumerable<Canvas> Run() => Gait(3.5, 2.5, 0.8, new CrPose { Ear = 0.6 });

    protected override IEnumerable<Canvas>? Flavour(string name) => name != "sit_b" ? null :
        Enumerable.Range(0, 6).Select(i => Stand(new CrPose // the long stare, gills fanning
        {
            Sit = true, Tail = -30, Ear = i is 2 or 3 ? -0.3 : 0, Eyes = i == 4 ? CrEyes.Closed : CrEyes.Open,
        }));

    public override void Food(Canvas c, double left)
    {
        // a few little pellets
        var n = (int)Math.Ceiling(left * 4);
        V[] at = [P(54, 59), P(58.5, 59), P(56, 55.8), P(51, 59.3)];
        for (var i = 0; i < n; i++) c.Paint(new Mask().Ellipse(at[i], 2, 1.7), (_, _) => 'N');
    }

    public override void Front(Canvas c, int look)
    {
        PaintOver(c, new Mask().Capsule(P(40, 56), P(55, 54), 4.5, 1.5), 'K', (_, _) => 'P');
        var h = FrontBody(c, look) + P(0, 2);
        foreach (var sx in new[] { -1, 1 })
            foreach (var deg in new[] { -55.0, -15, 22 })
                Gill(c, h + P(sx * 10, deg * 0.08), sx > 0 ? deg : 180 - deg, 9);
        PaintOver(c, new Mask().Ellipse(h, 13, 9), 'K', (_, _) => 'P');
        FrontEyes(c, h + P(-1, 0));
        c.Stamp((int)h.X - 6, (int)h.Y + 2, "K..........K", ".KK......KK.", "...KKKKKK...");
    }
}

public static class AxolotlArt
{
    public const string PackDir = "assets/builtin-pack-axolotl";
    public const string DisplayName = "Axolotl";
    private static readonly Axolotl Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
