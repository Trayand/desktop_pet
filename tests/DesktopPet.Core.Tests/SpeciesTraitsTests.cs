using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class SpeciesTraitsTests
{
    [Theory]
    [InlineData(HouseGuest.Cat)]
    [InlineData(HouseGuest.Hamster)]
    [InlineData(HouseGuest.Dog)]
    [InlineData(HouseGuest.Gecko)]
    [InlineData(HouseGuest.Other)]
    public void Older_pets_and_skin_packs_behave_as_before(HouseGuest g) =>
        SpeciesTraits.For(g, 12).ShouldBe(SpeciesTraits.Neutral with { WindowClimb = g is HouseGuest.Cat or HouseGuest.Gecko ? 1 : 0 }); // ADR 0029: only the window climb differs

    [Fact]
    public void The_goose_moves_as_before_and_can_fly() =>
        SpeciesTraits.For(HouseGuest.Goose, 12).ShouldBe(SpeciesTraits.Neutral with { Fly = 0.7 });

    [Fact]
    public void Exactly_the_four_winged_pets_fly() =>
        Enum.GetValues<HouseGuest>().Where(g => SpeciesTraits.For(g, 12).Fly > 0)
            .ShouldBe([HouseGuest.Goose, HouseGuest.Duck, HouseGuest.Owl, HouseGuest.Dragon], ignoreOrder: true);

    [Fact]
    public void Every_new_animal_has_habits_of_its_own()
    {
        HouseGuest[] fresh = [HouseGuest.Pig, HouseGuest.Elephant, HouseGuest.Turtle, HouseGuest.Duck, HouseGuest.Rabbit,
            HouseGuest.Frog, HouseGuest.Penguin, HouseGuest.Owl, HouseGuest.Fox, HouseGuest.RedPanda, HouseGuest.Panda,
            HouseGuest.Monkey, HouseGuest.Capybara, HouseGuest.Hedgehog, HouseGuest.Sheep, HouseGuest.Otter,
            HouseGuest.Axolotl, HouseGuest.Dragon, HouseGuest.Snake];
        fresh.Select(g => SpeciesTraits.For(g, 12)).Distinct().Count().ShouldBe(fresh.Length);
        foreach (var g in fresh) SpeciesTraits.For(g, 12).Speed.ShouldBeInRange(0.6, 1.3); // walk deadlines still hold
    }

    [Fact]
    public void The_owl_sleeps_more_by_day_than_by_night() =>
        SpeciesTraits.For(HouseGuest.Owl, 12).Sleep.ShouldBeGreaterThan(SpeciesTraits.For(HouseGuest.Owl, 23).Sleep);

    [Fact]
    public void A_slow_species_walks_slower_and_a_turtle_never_runs_or_jumps_on_its_own()
    {
        var sim = PhysicsStepTests.Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        sim.SpeedScale.ShouldBe(1);
        var turtle = SpeciesTraits.For(HouseGuest.Turtle, 12);
        (turtle.Run, turtle.Jump, turtle.Climb).ShouldBe((0, 0, 0));
        var sel = new BehaviorSelector(new Random(1)) { Traits = turtle };
        for (var i = 0; i < 500; i++)
            sel.Next(new SelectionContext(500, 500, 1, 10, true, null)).Kind.ShouldNotBeOneOf(Behavior.Run, Behavior.Jump, Behavior.Climb);
    }
}
