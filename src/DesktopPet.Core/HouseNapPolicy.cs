namespace DesktopPet.Core;

/// <summary>
/// Owner feedback: when a spontaneous house nap may start. Never on Calm, at most once per <see cref="Cooldown"/> per pet,
/// and only when the single-occupant house is free or already this pet's. Pure: time is injected.
/// </summary>
public static class HouseNapPolicy
{
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(10);

    public static bool Allow(ActivityLevel level, TimeSpan now, TimeSpan? lastNapAt, int? houseOccupant, int petId) =>
        level != ActivityLevel.Calm
        && (lastNapAt is not { } last || now - last >= Cooldown)
        && (houseOccupant is null || houseOccupant == petId);
}
