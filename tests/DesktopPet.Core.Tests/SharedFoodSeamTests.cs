using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Phase 11 D-02/D-24 shared-food seam behaviour (plan 11-08).</summary>
public class SharedFoodSeamTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);

    private static NeedsTracker New() => new(new Needs(50, 50, 50), T0);

    [Fact]
    public void Unattached_tracker_matches_golden_sequence()
    {
        var t = New();
        t.PlaceFood(T0);
        t.ExpireFood(T0 + TimeSpan.FromMinutes(29) + TimeSpan.FromSeconds(59)).ShouldBeFalse();
        t.HasFood.ShouldBeTrue();
        t.ExpireFood(T0 + TimeSpan.FromMinutes(30)).ShouldBeTrue();
        t.HasFood.ShouldBeFalse();
        t.PlaceFood(T0);
        t.Feed();
        t.HasFood.ShouldBeFalse();
    }

    [Fact]
    public void Two_trackers_see_the_same_portion()
    {
        var bowl = new BowlFood();
        var a = New(); var b = New();
        a.AttachSharedFood(bowl); b.AttachSharedFood(bowl);
        var placed = T0 + TimeSpan.FromMinutes(1);
        a.PlaceFood(placed);
        b.HasFood.ShouldBeTrue();
        b.FoodPlacedUtc.ShouldBe(placed);
    }

    [Fact]
    public void Feed_by_one_clears_for_both_and_does_not_feed_the_other()
    {
        var bowl = new BowlFood();
        var a = New(); var b = New();
        a.AttachSharedFood(bowl); b.AttachSharedFood(bowl);
        a.PlaceFood(T0);
        var before = b.Current.Hunger;
        a.Feed();
        a.Current.Hunger.ShouldBe(85);
        b.HasFood.ShouldBeFalse();
        b.Current.Hunger.ShouldBe(before);
    }

    [Fact]
    public void Expiry_is_single_and_shared()
    {
        var bowl = new BowlFood();
        var a = New(); var b = New();
        a.AttachSharedFood(bowl); b.AttachSharedFood(bowl);
        a.PlaceFood(T0);
        b.ExpireFood(T0 + TimeSpan.FromMinutes(29) + TimeSpan.FromSeconds(59)).ShouldBeFalse();
        a.HasFood.ShouldBeTrue();
        b.ExpireFood(T0 + TimeSpan.FromMinutes(30)).ShouldBeTrue();
        a.HasFood.ShouldBeFalse();
        a.ExpireFood(T0 + TimeSpan.FromMinutes(31)).ShouldBeFalse();
    }

    [Fact]
    public void Restore_then_attach_empty_bowl_does_not_resurrect_food_but_prefilled_bowl_shows_food()
    {
        var restored = NeedsTracker.Restore(new Needs(50, 50, 50), T0, T0 + TimeSpan.FromMinutes(1), out _, out _);
        restored.AttachSharedFood(new BowlFood());
        restored.HasFood.ShouldBeFalse();

        var seeded = new BowlFood();
        seeded.Place(T0);
        restored.AttachSharedFood(seeded);
        restored.HasFood.ShouldBeTrue();
        restored.FoodPlacedUtc.ShouldBe(T0);
    }

    [Fact]
    public void Detach_returns_to_private_empty_portion()
    {
        var bowl = new BowlFood();
        var a = New();
        a.AttachSharedFood(bowl);
        a.PlaceFood(T0);
        a.DetachSharedFood();
        a.HasFood.ShouldBeFalse();
        bowl.HasFood.ShouldBeTrue();
    }
}
