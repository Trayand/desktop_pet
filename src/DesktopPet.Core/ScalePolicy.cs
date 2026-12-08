namespace DesktopPet.Core;

/// <summary>D-05/D-06 (owner direction 2026-10-30: base 1x, 64 px at 100%): 64 px art at a 1x base, snapped to an integer scale when within 0.25 of one.
/// D-09: a user percent preset (100/150/200) multiplies the DPI scale before snapping.</summary>
public static class ScalePolicy
{
    public const int ArtSize = 64;
    public const double BaseScale = 1.0;
    public const double SnapThreshold = 0.25;

    public static IReadOnlyList<int> UserPercents { get; } = new[] { 100, 150, 200 };

    public static int NormalizeUserPercent(int percent)
    {
        if (percent <= 0) return 100;
        var best = UserPercents[0];
        foreach (var p in UserPercents)
            if (Math.Abs(p - percent) < Math.Abs(best - percent)) best = p;
        return best;
    }

    public static double EffectiveScale(double dpi) => EffectiveScale(dpi, 100);

    public static double EffectiveScale(double dpi, int userPercent)
    {
        var s = dpi / 96.0 * BaseScale * NormalizeUserPercent(userPercent) / 100.0;
        var r = Math.Round(s, MidpointRounding.AwayFromZero);
        return Math.Abs(s - r) <= SnapThreshold + 1e-9 ? r : s;
    }

    public static int WindowSize(int dpi) => WindowSize(dpi, 100);

    public static int WindowSize(int dpi, int userPercent) => (int)Math.Round(ArtSize * EffectiveScale(dpi, userPercent));
}
