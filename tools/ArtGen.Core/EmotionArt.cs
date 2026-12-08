// Procedural per-emotion idle strips (09-09, D-00a/D-00b). Every frame is a deterministic transform of the existing
// 32x32 logical idle grids using only GridArt helpers (Replace, SetCells, Lift, TailUp). No external image, no Random,
// no clock. Row map of the base idle: ears 1-4, head top 5, brow row 10, eyes 11-13 (cols 8-11 and 20-23), blush 14,
// mouth 15-16 (cols 13-18), chest/tail 19-22, ground line 31. The head and tail already touch the 4 col margins
// (cols 4 and 27), so no transform may shift head rows sideways beyond the ear rows.
namespace ArtGen.Core;

public static class EmotionArt
{
    /// <summary>The eight emotions in pack order.</summary>
    public static readonly IReadOnlyList<string> Emotions =
        ["happy", "sad", "sleepy", "excited", "grumpy", "scared", "curious", "lonely"];

    internal const string Blank = "................................";

    /// <summary>Four 32x32 logical frames for the emotion's idle strip; throws ArgumentException for unknown names.</summary>
    public static IReadOnlyList<string[]> IdleFrames(string emotion)
    {
        if (!Emotions.Contains(emotion)) throw new ArgumentException("unknown emotion: " + emotion, nameof(emotion));
        return [Make(emotion, 0), Make(emotion, 1), Make(emotion, 2), Make(emotion, 3)];
    }

    // ---- shared helpers (also used by ActionArt) --------------------------

    /// <summary>Replaces eye rows 11-13: three 4-char strings for cols 8-11 (left) and cols 20-23 (right).</summary>
    internal static string[] Eyes(string[] f, string[] left, string[] right)
    {
        var g = f;
        for (var k = 0; k < 3; k++)
        {
            g = GridArt.SetCells(g, 11 + k, 8, left[k]);
            g = GridArt.SetCells(g, 11 + k, 20, right[k]);
        }
        return g;
    }

    /// <summary>Replaces mouth rows 15 and 16 over cols 13-18 (6 chars each).</summary>
    internal static string[] Mouth(string[] f, string row15, string row16) =>
        GridArt.SetCells(GridArt.SetCells(f, 15, 13, row15), 16, 13, row16);

    /// <summary>Tail one row higher than Idle0 (cap row 19 gains a cell); rows 20-22 are Idle0's.</summary>
    internal static string[] HighTail(string[] f) =>
        GridArt.SetCells(GridArt.Replace(f, new() { [20] = GridArt.Idle0[20], [21] = GridArt.Idle0[21], [22] = GridArt.Idle0[22] }), 19, 25, "KK");

    /// <summary>Tail rows of Idle1 (one row lower than Idle0).</summary>
    internal static string[] LowTail(string[] f) => GridArt.TailUp(f);

    /// <summary>Ears drooped by one row (rows 2-4 take the shapes of rows 1-3).</summary>
    internal static string[] DroopEars(string[] f) =>
        GridArt.Replace(f, new() { [1] = Blank, [2] = f[1], [3] = f[2], [4] = f[3] });

    /// <summary>Ears drooped by two rows (rows 3-4 take the shapes of rows 1-2).</summary>
    internal static string[] LowEars(string[] f) =>
        GridArt.Replace(f, new() { [1] = Blank, [2] = Blank, [3] = f[1], [4] = f[2] });

    /// <summary>Ear tips removed (rows 1-2 blank): ears laid flat against the head.</summary>
    internal static string[] FlatEars(string[] f) =>
        GridArt.Replace(f, new() { [1] = Blank, [2] = Blank });

    /// <summary>Shifts rows 0-4 one column right (ears only; head rows already touch the margin).</summary>
    internal static string[] ShiftEarsRight(string[] f)
    {
        var r = (string[])f.Clone();
        for (var y = 0; y <= 4; y++) r[y] = "." + f[y][..31];
        return r;
    }

    /// <summary>Shifts rows fromRow-31 one column left (body and tail; the left side has margin room below the head).</summary>
    internal static string[] ShiftBodyLeft(string[] f, int fromRow)
    {
        var r = (string[])f.Clone();
        for (var y = fromRow; y < r.Length; y++) r[y] = f[y][1..] + ".";
        return r;
    }

    internal static readonly string[] EyesBase = ["WKKW", "WKKW", "WKKW"];
    internal static readonly string[] EyesArch = ["WKKW", "KWWK", "WWWW"];
    internal static readonly string[] EyesSparkleA = ["KKKK", "KWKK", "KKKK"];
    internal static readonly string[] EyesSparkleB = ["KKKK", "KKWK", "KKKK"];
    internal static readonly string[] EyesBig = ["KKKK", "KWWK", "KKKK"];
    internal static readonly string[] EyesSquint = ["WWWW", "KKKK", "WWWW"];

    // ---- per emotion --------------------------------------------------------

    private static string[] Make(string e, int i)
    {
        var b = i == 1 ? GridArt.Idle1 : GridArt.Idle0;
        var odd = (i & 1) == 1;
        string[] f;
        switch (e)
        {
            case "happy": // narrowed smiling arches, wide smile, tail raised (alternate frames: tail cap relaxed)
                f = Mouth(Eyes(b, EyesArch, EyesArch), "KWWWWK", "WKKKKW");
                return odd ? f : HighTail(f);
            case "sad": // ears drooped, half-lid eyes, frown, low tail; last frame eyes shut sadly
                f = DroopEars(Eyes(b, i == 3 ? ["WWWW", "WWWW", "KKKK"] : ["WWWW", "WKKW", "WKKW"], i == 3 ? ["WWWW", "WWWW", "KKKK"] : ["WWWW", "WKKW", "WKKW"]));
                return Mouth(LowTail(f), "WWKKWW", "WKWWKW");
            case "sleepy": // half-closed eyes, tiny mouth, slow bob on alternate frames (Lift)
                f = Mouth(Eyes(b, i == 3 ? ["WWWW", "KKKK", "KKKK"] : ["WWWW", "KKKK", "WKKW"], i == 3 ? ["WWWW", "KKKK", "KKKK"] : ["WWWW", "KKKK", "WKKW"]), "WWWWWW", "WWKKWW");
                return odd ? GridArt.Lift(f) : f;
            case "excited": // sparkle eyes (highlight alternates), open mouth, high tail, bounce on alternate frames (Lift)
                f = HighTail(Mouth(Eyes(b, odd ? EyesSparkleB : EyesSparkleA, odd ? EyesSparkleB : EyesSparkleA), "WKKKKW", "WKWWKW"));
                return odd ? GridArt.Lift(f) : f;
            case "grumpy": // brows (K bar above each eye), heavy-lid eyes, flat mouth, tail low on alternate frames
                f = GridArt.SetCells(GridArt.SetCells(b, 10, 8, "KKKK"), 10, 20, "KKKK");
                f = Eyes(f, odd ? ["WWWW", "WKKW", "WWWW"] : ["WKKW", "WKKW", "WWWW"], odd ? ["WWWW", "WKKW", "WWWW"] : ["WKKW", "WKKW", "WWWW"]);
                f = Mouth(f, "WWWWWW", "WKKKKW");
                return odd ? LowTail(f) : f;
            case "scared": // wide eyes (as Held), ears flat, open mouth, one-cell body shiver on alternate frames
                f = Eyes(FlatEars(b), ["KKKW", "KWKW", "KKKW"], ["WKKK", "WKWK", "WKKK"]);
                f = Mouth(f, "WKKKKW", "WKKKKW");
                return odd ? ShiftBodyLeft(f, 19) : f;
            case "curious": // big eyes, small round mouth, left ear perked; head tilt on alternate frames (ears slide a column)
                f = Mouth(Eyes(b, EyesBig, EyesBig), "WWKKWW", "WWKKWW");
                return odd ? ShiftEarsRight(f) : GridArt.SetCells(f, 0, 8, "K");
            case "lonely": // ears low, eyes glance left then right, small frown, low tail
                var look = i == 2 ? new[] { "WWKK", "WWKK", "WWKK" } : i == 3 ? new[] { "WWWW", "KKWW", "KKWW" } : new[] { "KKWW", "KKWW", "KKWW" };
                f = LowEars(Eyes(b, look, look));
                return Mouth(LowTail(f), "WWWWWW", "WKKKKW");
            default:
                throw new ArgumentException("unknown emotion: " + e, nameof(e));
        }
    }
}
