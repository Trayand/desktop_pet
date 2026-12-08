namespace DesktopPet.Core;

/// <summary>D-07: 180 ms ease-out cubic glide from the drop point to the snapped position.</summary>
public static class SnapGlide
{
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(180);

    public static PxPoint PositionAt(PxPoint from, PxPoint to, TimeSpan elapsed)
    {
        var p = Math.Clamp(elapsed.TotalMilliseconds / Duration.TotalMilliseconds, 0.0, 1.0);
        if (p >= 1.0) return to;
        var q = 1.0 - p;
        var eased = 1.0 - q * q * q;
        return new PxPoint(
            from.X + (int)Math.Round((to.X - from.X) * eased, MidpointRounding.AwayFromZero),
            from.Y + (int)Math.Round((to.Y - from.Y) * eased, MidpointRounding.AwayFromZero));
    }
}
