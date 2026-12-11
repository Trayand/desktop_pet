namespace DesktopPet.Core;

/// <summary>Allowed centre-x and feet-y range that keeps the whole sprite inside one work area.</summary>
public readonly record struct FreeBounds(double MinCx, double MaxCx, double MinFeetY, double MaxFeetY)
{
    public double ClampCx(double cx) => MaxCx < MinCx ? (MinCx + MaxCx) / 2 : Math.Clamp(cx, MinCx, MaxCx);

    public double ClampFeetY(double feetY) => MaxFeetY < MinFeetY ? MaxFeetY : Math.Clamp(feetY, MinFeetY, MaxFeetY);

    public bool Contains(double cx, double feetY) =>
        Math.Abs(ClampCx(cx) - cx) < 1e-9 && Math.Abs(ClampFeetY(feetY) - feetY) < 1e-9;
}

/// <summary>
/// Pure geometry for the "Whole desktop" movement mode (<see cref="MovementMode.FreeRoam"/>): which work area a pet is in,
/// the bounds that keep the whole sprite inside it, and random wander destinations. Physical px, no Win32, no clock.
/// </summary>
public static class FreeRoam
{
    /// <summary>Wander destinations at least this far (art px) from the pet; shorter picks are retried.</summary>
    public const double MinWanderArt = 40;

    /// <summary>
    /// A wander heads the planned horizontal way, up to this angle (radians, about 69 degrees) off it, so every walk keeps a
    /// visible sideways part: the pet is drawn from the side and a walk straight up or down looks like sliding.
    /// </summary>
    public const double MaxWanderAngle = 1.2;

    /// <summary>The work area holding the sprite centre; otherwise the nearest one. Null when the world has no areas.</summary>
    public static PxRect? AreaFor(WorldGeometry world, double cx, double feetY, int sizePx)
    {
        var areas = world.WorkAreas;
        if (areas.Count == 0 || !double.IsFinite(cx) || !double.IsFinite(feetY)) return null;
        var p = new PxPoint((int)Math.Floor(cx), (int)Math.Floor(feetY - sizePx / 2.0));
        foreach (var a in areas)
            if (a.Contains(p)) return a;
        PxRect best = areas[0];
        var bestD = double.MaxValue;
        foreach (var a in areas)
        {
            var px = Math.Clamp(p.X, a.Left, a.Right);
            var py = Math.Clamp(p.Y, a.Top, a.Bottom);
            var d = (double)(p.X - px) * (p.X - px) + (double)(p.Y - py) * (p.Y - py);
            if (d < bestD) { bestD = d; best = a; }
        }
        return best;
    }

    /// <summary>Centre and feet ranges that keep a sizePx square sprite fully inside the area.</summary>
    public static FreeBounds BoundsIn(PxRect area, int sizePx)
    {
        var half = sizePx / 2.0;
        return new FreeBounds(area.Left + half, area.Right - half, area.Top + sizePx, area.Bottom);
    }

    /// <summary>True when both points lie in the same work area (props on another monitor are not walked to).</summary>
    public static bool SameArea(WorldGeometry world, double cx0, double feetY0, double cx1, double feetY1, int sizePx) =>
        AreaFor(world, cx0, feetY0, sizePx) is { } a && AreaFor(world, cx1, feetY1, sizePx) is { } b && a == b;

    /// <summary>
    /// A random wander destination about <paramref name="distancePx"/> away, heading the planned horizontal way
    /// (<paramref name="dir"/> -1 or +1) at a random angle up to <see cref="MaxWanderAngle"/> off it, clamped into the bounds.
    /// A pick whose sideways part was clamped away (planned into the side edge the pet already touches) would be steeper than
    /// <see cref="MaxWanderAngle"/> and slide along that edge; it is only used when no try finds a normal one (an area barely
    /// wider than the pet). Null when no destination at least <paramref name="minPx"/> away exists after a few tries (a cornered
    /// pet rests instead).
    /// </summary>
    public static (double Cx, double FeetY)? PickDestination(FreeBounds bounds, double cx, double feetY, int dir, double distancePx,
        double minPx, Random rng)
    {
        if (!double.IsFinite(cx) || !double.IsFinite(feetY) || !double.IsFinite(distancePx) || distancePx <= 0) return null;
        var d0 = dir < 0 ? -1 : 1;
        var maxSlope = Math.Tan(MaxWanderAngle) + 1e-9;
        (double Cx, double FeetY)? steep = null;
        for (var i = 0; i < 6; i++)
        {
            // Later tries also look the other way, so a pet in a corner or at a side edge still finds open floor.
            var d = i < 3 ? d0 : -d0;
            var angle = (rng.NextDouble() * 2 - 1) * MaxWanderAngle;
            var tx = bounds.ClampCx(cx + d * Math.Cos(angle) * distancePx);
            var ty = bounds.ClampFeetY(feetY + Math.Sin(angle) * distancePx);
            var dx = tx - cx;
            var dy = ty - feetY;
            if (dx * dx + dy * dy < minPx * minPx) continue;
            if (Math.Abs(dy) <= Math.Abs(dx) * maxSlope) return (tx, ty);
            steep ??= (tx, ty);
        }
        return steep;
    }
}
