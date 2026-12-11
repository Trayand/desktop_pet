// Tiny deterministic 64x64 pixel rasteriser for the v3 side-view cat. Shapes are unioned into a mask; painting a mask
// draws a 1 px outline around the union and fills it with a per-pixel colour (palette chars of GridArt.Palette).
namespace ArtGen.Core;

internal readonly record struct V(double X, double Y)
{
    public static V operator +(V a, V b) => new(a.X + b.X, a.Y + b.Y);
    public static V operator -(V a, V b) => new(a.X - b.X, a.Y - b.Y);
    public static V operator *(V a, double k) => new(a.X * k, a.Y * k);
    public static V Lerp(V a, V b, double t) => a + (b - a) * t;
}

internal sealed class Mask
{
    public const int N = 64;
    public readonly bool[,] M = new bool[N, N];

    private Mask Where(Func<double, double, bool> inside)
    {
        for (var y = 0; y < N; y++)
            for (var x = 0; x < N; x++)
                if (inside(x + 0.5, y + 0.5)) M[y, x] = true;
        return this;
    }

    public Mask Ellipse(V c, double rx, double ry) =>
        Where((x, y) => Sq((x - c.X) / rx) + Sq((y - c.Y) / ry) <= 1.0);

    /// <summary>Tapered thick segment.</summary>
    public Mask Capsule(V a, V b, double ra, double rb) => Where((x, y) =>
    {
        var d = b - a;
        var len = d.X * d.X + d.Y * d.Y;
        var t = len < 1e-9 ? 0 : Math.Clamp(((x - a.X) * d.X + (y - a.Y) * d.Y) / len, 0, 1);
        return Sq(x - a.X - d.X * t) + Sq(y - a.Y - d.Y * t) <= Sq(ra + (rb - ra) * t);
    });

    public Mask Path(IReadOnlyList<V> p, double r0, double r1)
    {
        for (var i = 0; i + 1 < p.Count; i++)
            Capsule(p[i], p[i + 1], r0 + (r1 - r0) * i / (p.Count - 1), r0 + (r1 - r0) * (i + 1) / (p.Count - 1));
        return this;
    }

    public Mask Triangle(V a, V b, V c) => Where((x, y) =>
    {
        static double Side(V p, V q, double x, double y) => (q.X - p.X) * (y - p.Y) - (q.Y - p.Y) * (x - p.X);
        var s0 = Side(a, b, x, y); var s1 = Side(b, c, x, y); var s2 = Side(c, a, x, y);
        return (s0 >= 0 && s1 >= 0 && s2 >= 0) || (s0 <= 0 && s1 <= 0 && s2 <= 0);
    });

    private static double Sq(double v) => v * v;
}

internal sealed class Canvas
{
    public const int N = Mask.N;
    public char[,] P = Blank();

    private static char[,] Blank()
    {
        var g = new char[N, N];
        for (var y = 0; y < N; y++) for (var x = 0; x < N; x++) g[y, x] = '.';
        return g;
    }

    public void Set(int x, int y, char c) { if (x >= 0 && x < N && y >= 0 && y < N) P[y, x] = c; }

    /// <summary>Sets a pixel only on top of already painted art.</summary>
    public void Ink(int x, int y, char c) { if (x >= 0 && x < N && y >= 0 && y < N && P[y, x] != '.') P[y, x] = c; }

    /// <summary>Small bitmap, top-left at (x,y); '.' is skipped.</summary>
    public void Stamp(int x, int y, params string[] rows)
    {
        for (var j = 0; j < rows.Length; j++)
            for (var i = 0; i < rows[j].Length; i++)
                if (rows[j][i] != '.') Set(x + i, y + j, rows[j][i]);
    }

    public void Paint(Mask m, Func<double, double, char> fill)
    {
        for (var y = 0; y < N; y++)
            for (var x = 0; x < N; x++)
            {
                if (m.M[y, x]) continue;
                if ((x > 0 && m.M[y, x - 1]) || (x < N - 1 && m.M[y, x + 1]) || (y > 0 && m.M[y - 1, x]) || (y < N - 1 && m.M[y + 1, x]))
                    P[y, x] = 'K';
            }
        for (var y = 0; y < N; y++)
            for (var x = 0; x < N; x++)
                if (m.M[y, x]) P[y, x] = fill(x + 0.5, y + 0.5);
    }

    /// <summary>Quarter turns clockwise about the canvas centre (lossless).</summary>
    public void Rotate(int quarters)
    {
        for (var t = 0; t < (quarters & 3); t++)
        {
            var r = Blank();
            for (var y = 0; y < N; y++) for (var x = 0; x < N; x++) r[x, N - 1 - y] = P[y, x];
            P = r;
        }
    }

    /// <summary>Moves the art so its lowest pixel sits <paramref name="gap"/> rows above the bottom row.</summary>
    public void Settle(int gap)
    {
        var low = -1;
        for (var y = 0; y < N; y++) for (var x = 0; x < N; x++) if (P[y, x] != '.') low = y;
        var dy = N - 1 - gap - low;
        var r = Blank();
        for (var y = 0; y < N; y++) for (var x = 0; x < N; x++) if (P[y, x] != '.' && y + dy >= 0 && y + dy < N) r[y + dy, x] = P[y, x];
        P = r;
    }
}
