namespace DesktopPet.Core;

/// <summary>ADR 0015: a pet as the balloon house sees it. <see cref="AlongGround"/>: only the horizontal distance counts
/// (a pet on the floor or a window top, or one walking home, cannot reach the sky).</summary>
public readonly record struct BalloonPet(double Cx, double CenterY, bool AlongGround);

/// <summary>ADR 0015: when a pet is close enough to pop the balloons.</summary>
public static class BalloonProximity
{
    /// <summary>About two house sizes.</summary>
    public const double ReachSizes = 2.0;

    /// <param name="houseCx">Centre of the house.</param>
    /// <param name="houseFeetY">Bottom of the house (the balloons sit one house size above it).</param>
    public static bool IsClose(BalloonPet pet, double houseCx, double houseFeetY, int size, double reachSizes = ReachSizes)
    {
        var reach = reachSizes * Math.Max(1, size);
        var dx = pet.Cx - houseCx;
        if (pet.AlongGround) return Math.Abs(dx) <= reach;
        var dy = pet.CenterY - (houseFeetY - size); // middle of the house plus its balloons
        return dx * dx + dy * dy <= reach * reach;
    }

    public static bool AnyClose(IReadOnlyList<BalloonPet> pets, double houseCx, double houseFeetY, int size)
    {
        foreach (var p in pets)
            if (IsClose(p, houseCx, houseFeetY, size)) return true;
        return false;
    }
}

/// <summary>
/// ADR 0015: where the floating house drifts next, how long it rests and how long a balloon takes to regrow.
/// Pure and seeded, so the choices are testable. Spots keep the whole house and its balloons inside the work area
/// (never over the taskbar, never off the monitor) and stay clear of pets, so drifting never pops it by itself.
/// </summary>
public sealed class BalloonDriftPlanner
{
    public static readonly TimeSpan MinRest = TimeSpan.FromSeconds(5), MaxRest = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan MinGlide = TimeSpan.FromSeconds(1), MaxGlide = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan MinRegrow = TimeSpan.FromSeconds(40), MaxRegrow = TimeSpan.FromSeconds(60);

    /// <summary>Longest single drift, in house sizes.</summary>
    public const double MaxStepSizes = 3.5;

    /// <summary>A candidate spot this close to a pet (in house sizes) is skipped.</summary>
    public const double PetClearanceSizes = 3.0;

    private const int Tries = 8;
    private readonly Random _rng;

    public BalloonDriftPlanner(Random rng) => _rng = rng;

    public TimeSpan NextRest() => Between(MinRest, MaxRest);

    public TimeSpan NextRegrow() => Between(MinRegrow, MaxRegrow);

    private TimeSpan Between(TimeSpan lo, TimeSpan hi) => lo + (hi - lo) * _rng.NextDouble();

    /// <summary>The range of house centres and house bottoms that keeps the house and balloons (two sizes tall) in
    /// <paramref name="work"/> and at least one house size above its floor.</summary>
    public static (double MinCx, double MaxCx, double MinFeet, double MaxFeet) Range(PxRect work, int size)
    {
        var half = size / 2.0;
        double minCx = work.Left + half, maxCx = work.Right - half;
        if (minCx > maxCx) minCx = maxCx = (work.Left + work.Right) / 2.0;
        var minFeet = Math.Min(work.Top + 2.0 * size, work.Bottom);
        var maxFeet = Math.Max(minFeet, work.Bottom - (double)size);
        return (minCx, maxCx, minFeet, maxFeet);
    }

    public static (double Cx, double FeetY) Clamp(double cx, double feetY, PxRect work, int size)
    {
        var r = Range(work, size);
        return (Math.Clamp(cx, r.MinCx, r.MaxCx), Math.Clamp(feetY, r.MinFeet, r.MaxFeet));
    }

    /// <summary>A smooth glide of one to three seconds, longer for longer drifts.</summary>
    public static TimeSpan GlideFor(double distancePx, int size)
    {
        var f = Math.Clamp(distancePx / (MaxStepSizes * Math.Max(1, size)), 0, 1);
        return MinGlide + (MaxGlide - MinGlide) * f;
    }

    /// <summary>The next spot, or the current one (clamped) when no candidate is clear of the pets.</summary>
    public (double Cx, double FeetY) NextSpot(double cx, double feetY, PxRect work, int size, IReadOnlyList<BalloonPet> pets)
    {
        var (minCx, maxCx, minFeet, maxFeet) = Range(work, size);
        var here = Clamp(cx, feetY, work, size);
        for (var i = 0; i < Tries; i++)
        {
            var dx = (_rng.NextDouble() * 2 - 1) * 3.0 * size;
            // Biased upward: it likes the top of the monitor.
            var dy = (_rng.NextDouble() * 2 - 1.4) * 2.0 * size;
            var len = Math.Sqrt(dx * dx + dy * dy);
            var max = MaxStepSizes * size;
            if (len > max) { dx *= max / len; dy *= max / len; }
            var to = (Cx: Math.Clamp(here.Cx + dx, minCx, maxCx), FeetY: Math.Clamp(here.FeetY + dy, minFeet, maxFeet));
            if (Math.Abs(to.Cx - here.Cx) < 1 && Math.Abs(to.FeetY - here.FeetY) < 1) continue;
            var clear = true;
            foreach (var p in pets)
                if (BalloonProximity.IsClose(p, to.Cx, to.FeetY, size, PetClearanceSizes)) { clear = false; break; }
            if (clear) return to;
        }
        return here;
    }
}
