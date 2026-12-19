// Red fox (own art, code-drawn on the CritterArt rig): orange coat, white cheeks, chest and tail tip, dark socks, tall
// pointed ears and a big brush of a tail. A quick trot, a long bound and a head-first pounce (jump_a).
using static ArtGen.Core.PetParts;

namespace ArtGen.Core;

internal sealed class Fox : Critter
{
    public override char Fur => 'O';
    public override char Shade => 'o';
    public override char Leg => 'D';
    public override char FarLeg => 'o';
    public override char Belly => 'W';
    public override double BodyRx => 9.5;
    public override double BodyRy => 8.2;
    public override double LegR => 2.1;
    public override double HeadRx => 8.6;
    public override double HeadRy => 7.8;
    public override double MuzzleLen => 10.5;
    public override double MuzzleR => 2.6;

    public override void Ear(Canvas c, V head, double back, bool far)
    {
        var root = head + (far ? P(2.5, -4) : P(-4.5, -4));
        var tip = root + Dir(-96 - back * 55 + (far ? 16 : 0)) * 12;
        var m = new Mask().Triangle(root + P(-3.8, 1), root + P(4, -1.5), tip);
        PaintOver(c, m, 'K', (x, y) => In(x, y, tip, 3.2, 3.6) ? 'D' : far ? 'o' : 'O');
        if (!far) Patch(c, new Mask().Capsule(root + P(0.3, -1), V.Lerp(root, tip, 0.55), 1.5, 0.5), 'C');
    }

    public override void Tail(Canvas c, V root, double swing)
    {
        var mid = root + Dir(186 + swing) * 7;
        var tip = mid + Dir(225 + swing * 1.4) * 9;
        var m = new Mask().Capsule(root, mid, 2.8, 5.4).Capsule(mid, tip, 5.4, 1.4);
        PaintOver(c, m, 'o', (x, y) => In(x, y, tip, 5.5, 5.5) ? 'W' : 'O');
    }

    public override void Wrap(Canvas c, V body, double puff)
    {
        var a = P(16, 51); var b = P(28, 57.4); var tip = P(48, 58.2);
        var m = new Mask().Capsule(a, b, 3.5, 3.8).Capsule(b, tip, 3.8, 1.6);
        PaintOver(c, m, 'K', (x, y) => In(x, y, tip, 8, 6) ? 'W' : 'O');
    }

    public override void FaceMarks(Canvas c, V head) => Patch(c, new Mask().Ellipse(head + P(2.5, 5.5), 7, 3.6), 'W');

    protected override IEnumerable<Canvas> Run() => Bound(4, new CrPose { Ear = 0.6, Mouth = true, Tail = 8 });

    protected override IEnumerable<Canvas>? Flavour(string name) => name != "jump_a" ? null :
    [ // the pounce: up, over, nose and front paws first
        Stand(new CrPose { Dy = -5, Tilt = 20, Tail = -10, FrontLift = 6, HindX = -2, HindLift = 2, Eyes = CrEyes.Wide }),
        Stand(new CrPose { Dy = -10, Tilt = 6, Stretch = 1.5, Tail = 20, FrontX = 3, FrontLift = 8, HindX = -4, HindLift = 6, Eyes = CrEyes.Happy }),
        Stand(new CrPose { Dy = -9, Tilt = -16, Stretch = 1.5, Tail = 40, FrontX = 4, FrontLift = 3, HindX = -4, HindLift = 9, Eyes = CrEyes.Happy, Mouth = true }),
        Stand(new CrPose { Dy = -3, Tilt = -13, Tail = 45, FrontX = 3, HindX = -3, HindLift = 6, Eyes = CrEyes.Wide }),
    ];

    public override void Food(Canvas c, double left)
    {
        // a heap of red berries
        var n = (int)Math.Ceiling(left * 5);
        V[] at = [P(51, 59), P(55, 59), P(59, 59), P(53, 55.5), P(57, 55.5)];
        for (var i = 0; i < n; i++)
        {
            var b = at[i];
            c.Paint(new Mask().Ellipse(b, 2.2, 2.2), (x, y) => x < b.X && y < b.Y ? 'P' : 'R');
        }
    }

    public override void Front(Canvas c, int look)
    {
        PaintOver(c, new Mask().Capsule(P(42, 56), P(52, 46), 4.5, 2), 'K', (x, y) => x > 48.5 && y < 49.5 ? 'W' : 'O');
        var h = FrontBody(c, look);
        foreach (var sx in new[] { -1, 1 })
        {
            var tip = h + P(sx * 11, -16);
            PaintOver(c, new Mask().Triangle(h + P(sx * 2, -7), h + P(sx * 11, -2), tip), 'K', (x, y) => In(x, y, tip, 3.5, 4.5) ? 'D' : 'O');
        }
        PaintOver(c, new Mask().Ellipse(h, 11.5, 9).Triangle(h + P(-13, 3), h + P(-6, -2), h + P(-4, 7)).Triangle(h + P(13, 3), h + P(6, -2), h + P(4, 7)),
            'K', (_, y) => y > h.Y + 1.5 ? 'W' : 'O');
        FrontEyes(c, h);
        c.Stamp((int)h.X - 1, (int)h.Y + 3, "KKK", ".K.");
        c.Stamp((int)h.X - 2, (int)h.Y + 6, "K...K", ".KKK.");
    }
}

public static class FoxArt
{
    public const string PackDir = "assets/builtin-pack-fox";
    public const string DisplayName = "Fox";
    private static readonly Fox Rig = new();

    public static IReadOnlyList<string> Names => PetPack.StripNames;

    public static IReadOnlyList<char[,]> FramesFor(string animation) => Rig.FramesFor(animation);

    public static IReadOnlyList<(string Name, IReadOnlyList<char[,]> Frames)> All() =>
        Names.Select(n => (n, FramesFor(n))).ToList();

    /// <summary>The cat's variants.</summary>
    public static IReadOnlyList<VariantSpec> Variants() => CatV3Art.Variants();

    public static IReadOnlyList<StripSpec> Strips() => PetPack.Strips(FramesFor);

    public static IReadOnlyDictionary<string, byte[]> Generate() => PetPack.Generate(DisplayName, FramesFor, Variants());
}
