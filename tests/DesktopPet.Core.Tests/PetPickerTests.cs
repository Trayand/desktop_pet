using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PetPickerTests
{
    private static PetSnapshot S(int id, double x, double y = 0, bool visible = true, bool held = false) =>
        new(id, x, y, 70, visible, held, false, false);

    [Fact]
    public void Speaker_is_nearest_visible_non_held_pet_with_lowest_id_on_ties()
    {
        PetPicker.Speaker(new[] { S(0, 100), S(1, 10), S(2, 50) }, 0, 0).ShouldBe(1);
        PetPicker.Speaker(new[] { S(2, -10), S(0, 10), S(1, 10) }, 0, 0).ShouldBe(0);
        PetPicker.Speaker(new[] { S(0, 10, visible: false), S(1, 99, held: true) }, 0, 0).ShouldBeNull();
        PetPicker.Speaker(Array.Empty<PetSnapshot>(), 0, 0).ShouldBeNull();
    }

    [Fact]
    public void PrankActor_follows_the_same_rule_and_ignores_held_or_hidden_pets()
    {
        PetPicker.PrankActor(new[] { S(0, 5, held: true), S(1, 6, visible: false), S(2, 500) }, 0, 0).ShouldBe(2);
        PetPicker.PrankActor(new[] { S(0, 5), S(1, 4) }, 0, 0).ShouldBe(1);
        PetPicker.PrankActor(new[] { S(0, 5, held: true) }, 0, 0).ShouldBeNull();
    }

    [Fact]
    public void Non_finite_positions_are_skipped_and_a_non_finite_target_picks_the_lowest_id()
    {
        PetPicker.Speaker(new[] { S(0, double.NaN), S(1, 5) }, 0, 0).ShouldBe(1);
        PetPicker.Speaker(new[] { S(2, 5), S(1, 9) }, double.NaN, 0).ShouldBe(1);
    }
}
