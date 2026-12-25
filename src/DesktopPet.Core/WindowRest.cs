namespace DesktopPet.Core;

/// <summary>A window top a whole-desktop pet rests on: the window's id (HWND value) and where the pet's feet go (centre x, feet y).</summary>
public readonly record struct WindowRestSpot(long WindowId, double Cx, double FeetY);

/// <summary>
/// "Rest on a window" for the whole-desktop mode (<see cref="MovementMode.FreeRoam"/>): now and then a wander ends on the top edge
/// of an open window instead of a random spot, and the pet rests there standing on the edge. Pure: the input is the cached,
/// occlusion-clipped window tops (<see cref="SurfaceGeometry.TopSegments"/>, built from the DWM extended frame bounds of visible,
/// non-minimized, non-cloaked, non-tool windows of other processes) that the controller already keeps for both modes. No window
/// title is read; there is no gravity: the pet is only drawn standing at the edge.
/// </summary>
public static class WindowRest
{
    /// <summary>Share of wanders (walks, not runs) that head for a window top when one is in reach (after the icon roll).</summary>
    public const double DefaultChance = 0.2;

    /// <summary>A visible top narrower than this (art px) is too small to stand on.</summary>
    public const double MinTopArt = 120;

    /// <summary>The pet's body keeps at least this far (art px) from either end of the visible top.</summary>
    public const double EdgeMarginArt = 8;

    /// <summary>Tops farther than this (art px) from the pet are not picked: the pet visits nearby windows.</summary>
    public const double MaxDistanceArt = 900;

    /// <summary>How far (px) the top may be off the spot's feet line and still hold the pet.</summary>
    public const double HoldTolPx = 1;

    private const int Tries = 12;

    /// <summary>
    /// A random reachable spot on a window top: on a visible top piece at least <see cref="MinTopArt"/> wide (and wider than the
    /// body plus margins), with the whole sprite inside the pet's own work area when standing there (so a maximized window, whose
    /// top is the screen edge, and any top the pet would stick out above are skipped), at least <see cref="FreeRoam.MinWanderArt"/>
    /// and at most <see cref="MaxDistanceArt"/> away, and not overlapping a spot another pet claimed. With
    /// <paramref name="minRisePx"/> (ADR 0023, flights) only tops at least that far above the feet. Null when none qualifies.
    /// </summary>
    public static WindowRestSpot? Pick(IReadOnlyList<SurfaceSegment> tops, WorldGeometry world, double cx, double feetY,
        int sizePx, int bodyWidthPx, double scale, IEnumerable<WindowRestSpot>? claimedByOthers, Random rng,
        double minRisePx = double.NegativeInfinity)
    {
        if (tops.Count == 0 || !double.IsFinite(cx) || !double.IsFinite(feetY) || !double.IsFinite(scale) || scale <= 0) return null;
        if (FreeRoam.AreaFor(world, cx, feetY, sizePx) is not { } area) return null;
        var bounds = FreeRoam.BoundsIn(area, sizePx);
        var halfBody = bodyWidthPx / 2.0 + EdgeMarginArt * scale;
        var minTop = Math.Max(MinTopArt * scale, 2 * halfBody);
        var candidates = new List<(long Id, double Lo, double Hi, double Y)>();
        foreach (var s in tops)
        {
            if (s.X1 - s.X0 < minTop) continue;
            double y = s.Y;
            if (y < bounds.MinFeetY || y > bounds.MaxFeetY || feetY - y < minRisePx) continue;
            var lo = Math.Max(s.X0 + halfBody, bounds.MinCx);
            var hi = Math.Min(s.X1 - halfBody, bounds.MaxCx);
            if (hi < lo) continue;
            if (FreeRoam.AreaFor(world, (lo + hi) / 2, y, sizePx) != area) continue;
            candidates.Add((s.Id, lo, hi, y));
        }
        if (candidates.Count == 0) return null;
        var claims = claimedByOthers?.ToList() ?? new List<WindowRestSpot>();
        var min = FreeRoam.MinWanderArt * scale;
        var max = MaxDistanceArt * scale;
        for (var i = 0; i < Tries; i++)
        {
            var c = candidates[rng.Next(candidates.Count)];
            var x = c.Lo + rng.NextDouble() * (c.Hi - c.Lo);
            var dx = x - cx;
            var dy = c.Y - feetY;
            var d = Math.Sqrt(dx * dx + dy * dy);
            if (d < min || d > max) continue;
            var spot = new WindowRestSpot(c.Id, x, c.Y);
            if (claims.Any(o => Overlaps(o, spot, sizePx))) continue;
            return spot;
        }
        return null;
    }

    /// <summary>
    /// ADR 0028: the spot on one given window's visible top nearest to (<paramref name="wantCx"/>, <paramref name="wantFeetY"/>),
    /// under the same rules as <see cref="Pick"/> (piece wide enough, whole sprite inside the pet's own work area, at least
    /// <paramref name="minRisePx"/> above the feet, at most <see cref="MaxDistanceArt"/> away, no overlap with another pet's claim),
    /// with x moved inside the piece. Draws no random number. Null when the window's top cannot hold the pet there.
    /// </summary>
    public static WindowRestSpot? Fit(IReadOnlyList<SurfaceSegment> tops, WorldGeometry world, long windowId, double wantCx,
        double wantFeetY, double cx, double feetY, int sizePx, int bodyWidthPx, double scale,
        IEnumerable<WindowRestSpot>? claimedByOthers, double minRisePx)
    {
        if (!double.IsFinite(wantCx) || !double.IsFinite(wantFeetY) || !double.IsFinite(cx) || !double.IsFinite(feetY)
            || !double.IsFinite(scale) || scale <= 0) return null;
        if (FreeRoam.AreaFor(world, cx, feetY, sizePx) is not { } area) return null;
        var bounds = FreeRoam.BoundsIn(area, sizePx);
        var halfBody = bodyWidthPx / 2.0 + EdgeMarginArt * scale;
        var minTop = Math.Max(MinTopArt * scale, 2 * halfBody);
        var claims = claimedByOthers?.ToList() ?? new List<WindowRestSpot>();
        WindowRestSpot? best = null;
        var bestDistance = double.MaxValue;
        foreach (var s in tops)
        {
            if (s.Id != windowId || Math.Abs(s.Y - wantFeetY) > HoldTolPx || s.X1 - s.X0 < minTop) continue;
            double y = s.Y;
            if (y < bounds.MinFeetY || y > bounds.MaxFeetY || feetY - y < minRisePx) continue;
            var lo = Math.Max(s.X0 + halfBody, bounds.MinCx);
            var hi = Math.Min(s.X1 - halfBody, bounds.MaxCx);
            if (hi < lo) continue;
            if (FreeRoam.AreaFor(world, (lo + hi) / 2, y, sizePx) != area) continue;
            var x = Math.Clamp(wantCx, lo, hi);
            var dx = x - cx;
            var dy = y - feetY;
            if (Math.Sqrt(dx * dx + dy * dy) > MaxDistanceArt * scale) continue;
            var spot = new WindowRestSpot(s.Id, x, y);
            if (claims.Any(o => Overlaps(o, spot, sizePx))) continue;
            var distance = Math.Abs(x - wantCx);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = spot;
        }
        return best;
    }

    /// <summary>True when two pets standing on these spots would overlap (one sprite size apart or less on both axes).</summary>
    public static bool Overlaps(WindowRestSpot a, WindowRestSpot b, int sizePx) =>
        Math.Abs(a.Cx - b.Cx) < sizePx && Math.Abs(a.FeetY - b.FeetY) < sizePx;

    /// <summary>
    /// True while the window still holds the pet at the spot: a visible top piece of the same window at the same height still
    /// carries the whole body. False when the window moved, was resized, closed, minimized, hidden, cloaked or covered there.
    /// </summary>
    public static bool StillHolds(IReadOnlyList<SurfaceSegment> tops, WindowRestSpot spot, int bodyWidthPx)
    {
        if (!double.IsFinite(spot.Cx) || !double.IsFinite(spot.FeetY)) return false;
        var half = bodyWidthPx / 2.0;
        foreach (var s in tops)
            if (s.Id == spot.WindowId && Math.Abs(s.Y - spot.FeetY) <= HoldTolPx
                && s.X0 <= spot.Cx - half && spot.Cx + half <= s.X1) return true;
        return false;
    }
}
