namespace DesktopPet.Core.Prank;

/// <summary>
/// Where a pet holds the cursor in the cursor prank: the front edge of the head in one sprite frame. Pure pixel maths over a
/// premultiplied BGRA frame (top-down, stride = width * 4), so it works for every built-in pet and skin pack at any size.
/// The head is the upper half of the opaque bounds; the mouth is the front-most solid column there, at the mean height of the
/// solid pixels on that column (the nose or muzzle tip for a side-on pet).
/// </summary>
public static class MouthAnchor
{
    /// <summary>Alpha at or above this counts as solid (soft anti-aliased edges and whiskers are skipped).</summary>
    public const byte SolidAlpha = 96;

    /// <summary>Fraction of the opaque height, from the top, searched for the mouth.</summary>
    public const double HeadBand = 0.5;

    /// <summary>
    /// The mouth point in frame pixels, or null when the frame has no solid pixels. <paramref name="facesLeft"/> is the way the
    /// art in THIS frame faces (after any mirroring): the front edge is the left-most solid column then, otherwise the right-most.
    /// </summary>
    public static PxPoint? Locate(ReadOnlySpan<byte> bgra, int width, int height, PxRect opaque, bool facesLeft)
    {
        if (width <= 0 || height <= 0 || bgra.Length < width * height * 4) return null;
        var left = Math.Clamp(opaque.Left, 0, width);
        var right = Math.Clamp(opaque.Right, 0, width);
        var top = Math.Clamp(opaque.Top, 0, height);
        var bottom = Math.Clamp(opaque.Bottom, 0, height);
        if (right <= left || bottom <= top) return null;
        var bandBottom = Math.Max(top + 1, top + (int)Math.Ceiling((bottom - top) * HeadBand));

        // Pass 1: the front-most solid column inside the head band.
        var front = -1;
        for (var y = top; y < bandBottom; y++)
        {
            var row = y * width * 4;
            if (facesLeft)
            {
                var limit = front < 0 ? right : front;
                for (var x = left; x < limit; x++)
                    if (bgra[row + x * 4 + 3] >= SolidAlpha) { front = x; break; }
            }
            else
            {
                var limit = front < 0 ? left - 1 : front;
                for (var x = right - 1; x > limit; x--)
                    if (bgra[row + x * 4 + 3] >= SolidAlpha) { front = x; break; }
            }
        }
        if (front < 0) return null;

        // Pass 2: the mean row of the solid pixels within 2 px of that column (a flat muzzle gives its middle, not its top).
        long sum = 0;
        var n = 0;
        var lo = facesLeft ? front : Math.Max(left, front - 2);
        var hi = facesLeft ? Math.Min(right - 1, front + 2) : front;
        for (var y = top; y < bandBottom; y++)
        {
            var row = y * width * 4;
            for (var x = lo; x <= hi; x++)
            {
                if (bgra[row + x * 4 + 3] < SolidAlpha) continue;
                sum += y;
                n++;
                break;
            }
        }
        var my = n > 0 ? (int)Math.Round((double)sum / n) : top;
        return new PxPoint(front, my);
    }
}
