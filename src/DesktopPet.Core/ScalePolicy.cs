namespace DesktopPet.Core;

/// <summary>D-05/D-06 (owner direction 2026-10-30: base 1x, 64 px at 100%): 64 px art at a 1x base; the DPI factor is snapped
/// to an integer scale when within 0.25 of one.
/// D-09 (owner direction 2026-12-11: 50% to 150% in steps of 10): the user percent multiplies the snapped DPI scale exactly,
/// so every step is a visible size change (50% is 32 px at 96 DPI). Frames are scaled nearest-neighbour.</summary>
public static class ScalePolicy
{
    public const int ArtSize = 64;
    public const double BaseScale = 1.0;
    public const double SnapThreshold = 0.25;
    public const int MinUserPercent = 50;
    public const int MaxUserPercent = 150;
    public const int UserPercentStep = 10;
    public const int DefaultUserPercent = 100;

    public static IReadOnlyList<int> UserPercents { get; } = new[] { 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150 };

    /// <summary>Snaps to the nearest allowed percent. Zero or negative means "unset" and gives 100. Values outside the range
    /// clamp to 50 or 150. A tie (for example 85) goes to the smaller size (80).</summary>
    public static int NormalizeUserPercent(int percent)
    {
        if (percent <= 0) return DefaultUserPercent;
        var best = UserPercents[0];
        foreach (var p in UserPercents)
            if (Math.Abs(p - percent) < Math.Abs(best - percent)) best = p;
        return best;
    }

    public static double EffectiveScale(double dpi) => EffectiveScale(dpi, DefaultUserPercent);

    public static double EffectiveScale(double dpi, int userPercent)
    {
        var d = dpi / 96.0 * BaseScale;
        var r = Math.Round(d, MidpointRounding.AwayFromZero);
        var snapped = Math.Abs(d - r) <= SnapThreshold + 1e-9 ? r : d;
        return snapped * NormalizeUserPercent(userPercent) / 100.0;
    }

    public static int WindowSize(int dpi) => WindowSize(dpi, DefaultUserPercent);

    public static int WindowSize(int dpi, int userPercent) => (int)Math.Round(ArtSize * EffectiveScale(dpi, userPercent));
}
