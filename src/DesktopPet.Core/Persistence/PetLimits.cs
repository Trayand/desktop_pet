namespace DesktopPet.Core.Persistence;

/// <summary>Roster limits (D-01). MaxPets is provisional until the spike (plan 11-05) decides it; HardCeiling is never exceeded.</summary>
public static class PetLimits
{
    public const int DefaultCount = 1;
    public const int HardCeiling = 5;
    // 11-SPIKE.md: Status deferred (spike not run, no interactive desktop), so the D-01 provisional 3 stands.
    public const int MaxPets = 3;
    public const int MaxNameLength = 24;
}
