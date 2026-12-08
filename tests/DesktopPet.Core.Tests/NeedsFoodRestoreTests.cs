using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

/// <summary>The exact calls PetController makes on launch to restore bowl food (W7/W1).</summary>
public class NeedsFoodRestoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static NeedsTracker Make() => new(new Needs(70, 70, 70), Now);

    [Fact]
    public void Food_placed_10_minutes_ago_survives_restore()
    {
        var t = Make();
        t.PlaceFood(Now.AddMinutes(-10));
        t.ExpireFood(Now).ShouldBeFalse();
        t.HasFood.ShouldBeTrue();
        t.FoodPlacedUtc.ShouldBe(Now.AddMinutes(-10));
    }

    [Fact]
    public void Food_placed_31_minutes_ago_expires_on_restore()
    {
        var t = Make();
        t.PlaceFood(Now.AddMinutes(-31));
        t.ExpireFood(Now).ShouldBeTrue();
        t.HasFood.ShouldBeFalse();
    }
}
