using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 D-24 golden for NeedsTracker food behaviour, committed BEFORE the shared-food seam (plan 11-08).
/// Uses the existing public API only.
/// </summary>
public class NeedsFoodGoldenTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);

    private static NeedsTracker New() => new(new Needs(50, 50, 50), T0);

    [Fact]
    public void PlaceFood_sets_flag_and_timestamp()
    {
        var t = New();
        t.HasFood.ShouldBeFalse();
        t.FoodPlacedUtc.ShouldBeNull();
        t.PlaceFood(T0);
        t.HasFood.ShouldBeTrue();
        t.FoodPlacedUtc.ShouldBe(T0);
    }

    [Fact]
    public void ExpireFood_is_exactly_thirty_minutes()
    {
        var t = New();
        t.PlaceFood(T0);
        t.ExpireFood(T0 + TimeSpan.FromMinutes(29) + TimeSpan.FromSeconds(59)).ShouldBeFalse();
        t.HasFood.ShouldBeTrue();
        t.FoodPlacedUtc.ShouldBe(T0);
        t.ExpireFood(T0 + TimeSpan.FromMinutes(30)).ShouldBeTrue();
        t.HasFood.ShouldBeFalse();
        t.FoodPlacedUtc.ShouldBeNull();
        t.ExpireFood(T0 + TimeSpan.FromMinutes(60)).ShouldBeFalse();
    }

    [Fact]
    public void Feed_clears_food_and_timestamp()
    {
        var t = New();
        t.PlaceFood(T0);
        t.Feed();
        t.HasFood.ShouldBeFalse();
        t.FoodPlacedUtc.ShouldBeNull();
    }

    [Fact]
    public void Restore_starts_without_food_and_replaying_PlaceFood_reproduces_state()
    {
        var before = New();
        var placed = T0 + TimeSpan.FromMinutes(5);
        before.PlaceFood(placed);

        var restored = NeedsTracker.Restore(new Needs(50, 50, 50), T0, T0 + TimeSpan.FromMinutes(10),
            out _, out _);
        restored.HasFood.ShouldBeFalse();
        restored.FoodPlacedUtc.ShouldBeNull();

        restored.PlaceFood(before.FoodPlacedUtc!.Value);
        restored.HasFood.ShouldBe(before.HasFood);
        restored.FoodPlacedUtc.ShouldBe(before.FoodPlacedUtc);
        restored.ExpireFood(placed + TimeSpan.FromMinutes(30)).ShouldBeTrue();
    }
}
