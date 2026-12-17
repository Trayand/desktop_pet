namespace DesktopPet.Core.Prank;

/// <summary>
/// The rows of the body searched for the mouth, as fractions of the body's height from its top (0 = top, 1 = feet). With
/// <paramref name="HeadCrown"/> above zero, the search also stays inside the columns of the body's top rows (that fraction of
/// the height): the width of the head, for a pet that faces the viewer and can spread a wing ahead of its face.
/// </summary>
public readonly record struct MouthBand(double Top, double Bottom, double HeadCrown = 0)
{
    /// <summary>The upper half: the head of every side-on pet whose head is its highest part.</summary>
    public static MouthBand Default { get; } = new(0, MouthAnchor.HeadBand);
}

/// <summary>
/// Where a pet holds the cursor in the cursor prank: the front edge of the head in one sprite frame. Pure pixel maths over a
/// premultiplied BGRA frame (top-down, stride = width * 4), so it works for every built-in pet and skin pack at any size.
/// Only the pet's body counts: the largest 8-connected group of solid pixels. Loose bits drawn into the frame (whisker strokes,
/// sparkles, sweat drops, a "!" or Zz) are other groups and are skipped (ADR-0012). The head is a band of the body's rows
/// (<see cref="MouthBand.Default"/>: the upper half); the mouth is the front-most body column there, at the mean height of the
/// body pixels on that column (the nose or muzzle tip for a side-on pet).
/// </summary>
public static class MouthAnchor
{
    /// <summary>Alpha at or above this counts as solid (soft anti-aliased edges are skipped).</summary>
    public const byte SolidAlpha = 96;

    /// <summary>Fraction of the body height, from the top, searched for the mouth by default.</summary>
    public const double HeadBand = 0.5;

    /// <summary>
    /// ADR-0012: built-in pets whose highest front part is not the head. The rabbit's ears lean ahead of its nose when it runs, so
    /// its band starts below the ear tips. The penguin swings a flipper forward just below its beak, so its band stops above the
    /// flipper. The owl faces the viewer and spreads a wing ahead of its face when it runs or jumps, so
    /// its band stops above the wings. Every other pet uses <see cref="MouthBand.Default"/>.
    /// </summary>
    public static MouthBand BandFor(HouseGuest species) => species switch
    {
        HouseGuest.Rabbit => new MouthBand(0.3, 0.6),
        HouseGuest.Elephant => new MouthBand(0.3, 0.55),
        HouseGuest.Penguin => new MouthBand(0, 0.4),
        HouseGuest.Owl =>new MouthBand(0.15, 0.45, HeadCrown: 0.2),
        _ => MouthBand.Default,
    };

    /// <summary>The mouth with the default band (see <see cref="Locate(ReadOnlySpan{byte}, int, int, PxRect, bool, MouthBand)"/>).</summary>
    public static PxPoint? Locate(ReadOnlySpan<byte> bgra, int width, int height, PxRect opaque, bool facesLeft) =>
        Locate(bgra, width, height, opaque, facesLeft, MouthBand.Default);

    /// <summary>
    /// The mouth point in frame pixels, or null when the frame has no solid pixels. <paramref name="facesLeft"/> is the way the
    /// art in THIS frame faces (after any mirroring): the front edge is the left-most body column then, otherwise the right-most.
    /// </summary>
    public static PxPoint? Locate(ReadOnlySpan<byte> bgra, int width, int height, PxRect opaque, bool facesLeft, MouthBand band)
    {
        if (width <= 0 || height <= 0 || bgra.Length < width * height * 4) return null;
        var left = Math.Clamp(opaque.Left, 0, width);
        var right = Math.Clamp(opaque.Right, 0, width);
        var top = Math.Clamp(opaque.Top, 0, height);
        var bottom = Math.Clamp(opaque.Bottom, 0, height);
        if (right <= left || bottom <= top) return null;

        var body = MainBody(bgra, width, left, top, right, bottom, out var bTop, out var bBottom);
        if (body is null) return null;
        int bw = right - left, ml = left;
        bool Solid(int x, int y) => body[(y - top) * bw + (x - ml)];

        var bandTop = bTop + (int)Math.Floor((bBottom - bTop) * Math.Clamp(band.Top, 0, 1));
        var bandBottom = Math.Max(bandTop + 1, bTop + (int)Math.Ceiling((bBottom - bTop) * Math.Clamp(band.Bottom, 0, 1)));
        bandBottom = Math.Min(bandBottom, bBottom);
        if (bandBottom <= bandTop) return null;

        if (band.HeadCrown > 0)
        {
            // Keep to the head's columns: the span of the body's crown rows.
            var crownBottom = Math.Max(bTop + 1, bTop + (int)Math.Ceiling((bBottom - bTop) * Math.Clamp(band.HeadCrown, 0, 1)));
            int cl = int.MaxValue, cr = int.MinValue;
            for (var y = bTop; y < crownBottom; y++)
                for (var x = left; x < right; x++)
                    if (Solid(x, y)) { cl = Math.Min(cl, x); cr = Math.Max(cr, x); }
            if (cr >= cl)
            {
                left = cl;
                right = cr + 1;
            }
        }

        // Pass 1: the front-most body column inside the band.
        var front = -1;
        for (var y = bandTop; y < bandBottom; y++)
        {
            if (facesLeft)
            {
                var limit = front < 0 ? right : front;
                for (var x = left; x < limit; x++)
                    if (Solid(x, y)) { front = x; break; }
            }
            else
            {
                var limit = front < 0 ? left - 1 : front;
                for (var x = right - 1; x > limit; x--)
                    if (Solid(x, y)) { front = x; break; }
            }
        }
        if (front < 0) return null;

        // Pass 2: the mean row of the body pixels within 2 px of that column (a flat muzzle gives its middle, not its top).
        long sum = 0;
        var n = 0;
        var lo = facesLeft ? front : Math.Max(left, front - 2);
        var hi = facesLeft ? Math.Min(right - 1, front + 2) : front;
        for (var y = bandTop; y < bandBottom; y++)
        {
            for (var x = lo; x <= hi; x++)
            {
                if (!Solid(x, y)) continue;
                sum += y;
                n++;
                break;
            }
        }
        var my = n > 0 ? (int)Math.Round((double)sum / n) : bandTop;

        // Pass 3 (ADR-0012): that mean can fall in a notch of a concave muzzle (open jaws, a beak over a chin); snap to the body
        // pixel of the muzzle window nearest to it (the front column, then the top one, on a tie), so the cursor is held by
        // the pet itself. A mean that already sits on the front column's body stays put.
        if (my >= bandTop && my < bandBottom && Solid(front, my)) return new PxPoint(front, my);
        var bestX = front;
        var bestY = my;
        var bestD = int.MaxValue;
        for (var y = bandTop; y < bandBottom; y++)
        {
            for (var x = lo; x <= hi; x++)
            {
                if (!Solid(x, y)) continue;
                var d = (y - my) * (y - my) + (x - front) * (x - front);
                if (d < bestD || (d == bestD && x == front && bestX != front)) { bestD = d; bestX = x; bestY = y; }
            }
        }
        return new PxPoint(bestX, bestY);
    }

    /// <summary>
    /// ADR-0012: the steady mouth of a whole strip, the mean of its frames' mouths (frame pixels), or null when no frame has one.
    /// While the pet carries the cursor, the cursor rides this point: the body's walk moves it smoothly, and the head's bob
    /// from frame to frame plays around it instead of yanking the cursor up to 30 px per frame on a large pet.
    /// </summary>
    public static PxPoint? Steady(IEnumerable<PxPoint?> frameMouths)
    {
        long sx = 0, sy = 0;
        var n = 0;
        foreach (var m in frameMouths)
        {
            if (m is not { } p) continue;
            sx += p.X;
            sy += p.Y;
            n++;
        }
        return n == 0 ? null : new PxPoint((int)Math.Round((double)sx / n), (int)Math.Round((double)sy / n));
    }

    /// <summary>
    /// The largest 8-connected group of solid pixels inside the rectangle, as a mask over it (row-major, width right - left), and
    /// its top and bottom rows (bottom exclusive). Null when there is no solid pixel.
    /// </summary>
    private static bool[]? MainBody(ReadOnlySpan<byte> bgra, int width, int left, int top, int right, int bottom, out int bTop, out int bBottom)
    {
        bTop = bBottom = 0;
        int w = right - left, h = bottom - top;
        var label = new int[w * h];
        var stack = new Stack<int>();
        int id = 0, best = 0, bestN = 0, bestTop = 0, bestBottom = 0;
        for (var i = 0; i < label.Length; i++)
        {
            if (label[i] != 0 || bgra[((top + i / w) * width + left + i % w) * 4 + 3] < SolidAlpha) continue;
            id++;
            int n = 0, cTop = int.MaxValue, cBottom = int.MinValue;
            label[i] = id;
            stack.Push(i);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                n++;
                int cx = c % w, cy = c / w;
                if (cy < cTop) cTop = cy;
                if (cy > cBottom) cBottom = cy;
                for (var dy = -1; dy <= 1; dy++)
                {
                    var y = cy + dy;
                    if (y < 0 || y >= h) continue;
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var x = cx + dx;
                        if (x < 0 || x >= w) continue;
                        var j = y * w + x;
                        if (label[j] != 0 || bgra[((top + y) * width + left + x) * 4 + 3] < SolidAlpha) continue;
                        label[j] = id;
                        stack.Push(j);
                    }
                }
            }
            if (n > bestN) { bestN = n; best = id; bestTop = cTop; bestBottom = cBottom; }
        }
        if (best == 0) return null;
        var mask = new bool[w * h];
        for (var i = 0; i < mask.Length; i++) mask[i] = label[i] == best;
        bTop = top + bestTop;
        bBottom = top + bestBottom + 1;
        return mask;
    }
}
