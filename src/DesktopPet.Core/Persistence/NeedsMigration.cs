using System.Globalization;

namespace DesktopPet.Core.Persistence;

/// <summary>Pure v1 to v2 upgrade and ASVS V5 sanitizing of persisted state (D-19, D-21). Time is injected.</summary>
public static class NeedsMigration
{
    public const int CurrentSchema = 2;
    public const double DefaultNeed = 70;
    private const int MaxCoordinate = 100_000;
    private static readonly DateTimeOffset MinDate = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static PetStateFile Upgrade(PetStateFile v1, DateTimeOffset nowUtc) =>
        new(CurrentSchema, v1.PetX, v1.PetY, DefaultNeed, DefaultNeed, DefaultNeed,
            nowUtc.ToString("o", CultureInfo.InvariantCulture));

    public static PetStateFile Sanitize(PetStateFile s, DateTimeOffset nowUtc)
    {
        var placed = CleanDate(s.BowlFoodPlacedUtc, nowUtc);
        return s with
        {
            SchemaVersion = CurrentSchema,
            PetX = InRange(s.PetX),
            PetY = InRange(s.PetY),
            Hunger = CleanNeed(s.Hunger),
            Energy = CleanNeed(s.Energy),
            Happiness = CleanNeed(s.Happiness),
            NeedsSavedUtc = CleanDate(s.NeedsSavedUtc, nowUtc),
            HouseX = InRange(s.HouseX),
            HouseY = InRange(s.HouseY),
            BowlX = InRange(s.BowlX),
            BowlY = InRange(s.BowlY),
            BowlFoodPlacedUtc = placed,
            BowlHasFood = s.BowlHasFood && placed is not null,
        };
    }

    public static int? InRange(int? v) => v is { } n && Math.Abs((long)n) <= MaxCoordinate ? n : null;

    private static double? CleanNeed(double? v) =>
        v is null ? null : double.IsFinite(v.Value) ? Math.Clamp(v.Value, 0, 100) : DefaultNeed;

    private static string? CleanDate(string? text, DateTimeOffset nowUtc)
    {
        if (text is null) return null;
        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d)) return null;
        if (d < MinDate || d > nowUtc.AddDays(1)) return null;
        return text;
    }
}
