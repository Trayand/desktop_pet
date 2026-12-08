namespace DesktopPet.Core;

/// <summary>
/// The one bowl portion shared by every pet (Phase 11 D-02, D-24). Holds no per-pet data and no Win32.
/// Time is injected; Core never reads a clock.
/// </summary>
public sealed class BowlFood
{
    public const double LifeMinutes = 30;

    public bool HasFood { get; private set; }
    public DateTimeOffset? PlacedUtc { get; private set; }

    public void Place(DateTimeOffset nowUtc)
    {
        HasFood = true;
        PlacedUtc = nowUtc;
    }

    /// <returns>True when food existed and has now expired (30 minutes).</returns>
    public bool Expire(DateTimeOffset nowUtc)
    {
        if (!HasFood || PlacedUtc is not { } placed) return false;
        if (nowUtc - placed < TimeSpan.FromMinutes(LifeMinutes)) return false;
        Take();
        return true;
    }

    /// <summary>Clears the portion for everyone (eaten).</summary>
    public void Take()
    {
        HasFood = false;
        PlacedUtc = null;
    }
}
