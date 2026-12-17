namespace DesktopPet.Core.Persistence;

/// <summary>Roster limits (D-01). MaxPets was raised to the ceiling in 0.4.0 at the owner's request; idle CPU with five pets is not measured yet.</summary>
public static class PetLimits
{
    public const int DefaultCount = 1;
    public const int HardCeiling = 5;
    // 11-SPIKE.md: Status deferred (spike not run, no interactive desktop), so the D-01 provisional 3 stands.
    public const int MaxPets = 5;
    public const int MaxNameLength = 24;
}
