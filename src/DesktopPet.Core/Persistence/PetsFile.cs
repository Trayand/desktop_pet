namespace DesktopPet.Core.Persistence;

/// <summary>One extra pet in pets.json (pet 0 lives in state.json and is never listed here). Needs use the same 0-100 scale as state.json.</summary>
public sealed record PetRecord(
    int Id,
    string? Name,
    string? Skin,
    int? X = null,
    int? Y = null,
    double? Hunger = null,
    double? Energy = null,
    double? Happiness = null,
    string? NeedsSavedUtc = null);

/// <summary>pets.json, schema 1 (D-23). Extras only; PrimaryName is pet 0's name and is written only while extras exist (D-08, D-15, D-16).</summary>
public sealed record PetsFile(int SchemaVersion, List<PetRecord> Pets, string? PrimaryName = null)
{
    public const int CurrentSchema = 1;
}
