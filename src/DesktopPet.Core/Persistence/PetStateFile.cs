namespace DesktopPet.Core.Persistence;

/// <summary>
/// Persisted pet state, schema v2. PetX/PetY are the window top-left; HouseX/HouseY/BowlX/BowlY are
/// feet-centre X and feet Y in physical virtual-screen pixels (D-11).
/// </summary>
public sealed record PetStateFile(
    int SchemaVersion,
    int? PetX,
    int? PetY,
    double? Hunger = null,
    double? Energy = null,
    double? Happiness = null,
    string? NeedsSavedUtc = null,
    int? HouseX = null,
    int? HouseY = null,
    int? BowlX = null,
    int? BowlY = null,
    bool BowlHasFood = false,
    string? BowlFoodPlacedUtc = null,
    string? SkippedUpdateVersion = null,
    string? LastNotifiedVersion = null);
