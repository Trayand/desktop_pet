using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0027: the rabbit, frog and fox jump higher; everyone else jumps exactly as before.</summary>
public class JumpHeightTests
{
    private static PetSimulation SimFor(HouseGuest g, WorldGeometry w, double scale = 1)
    {
        var s = PhysicsStepTests.Sim(w, scale);
        s.JumpHeightScale = SpeciesTraits.For(g, 12).JumpHeight;
        return s;
    }

    private static WorldGeometry Floor600() => TestLayouts.Wg(new PxRect(0, 0, 1920, 600));

    [Fact]
    public void Only_rabbit_frog_and_fox_jump_higher()
    {
        foreach (var g in Enum.GetValues<HouseGuest>())
        {
            var h = SpeciesTraits.For(g, 12).JumpHeight;
            if (g == HouseGuest.Rabbit) h.ShouldBe(1.6);
            else if (g == HouseGuest.Frog) h.ShouldBe(1.8);
            else if (g == HouseGuest.Fox) h.ShouldBe(1.4);
            else h.ShouldBe(1.0, g.ToString());
        }
        SpeciesTraits.Neutral.JumpHeight.ShouldBe(1.0);
    }

    [Fact]
    public void Other_species_keep_the_plain_jump_exactly()
    {
        foreach (var g in Enum.GetValues<HouseGuest>().Where(g => g is not (HouseGuest.Rabbit or HouseGuest.Frog or HouseGuest.Fox)))
        {
            var s = SimFor(g, Floor600());
            s.JumpHeightPx.ShouldBe(540.0 * 540.0 / (2 * 1800.0), 0);
            s.JumpTravelPx(0)!.Value.ShouldBe(PhysicsStepTests.Sim(Floor600()).JumpTravelPx(0)!.Value, 0);
            s.Place(100, 600);
            s.Jump(1).ShouldBeTrue();
            s.Vy.ShouldBe(-540.0, 0);
        }
    }

    [Theory]
    [InlineData(HouseGuest.Rabbit, 1.6)]
    [InlineData(HouseGuest.Frog, 1.8)]
    [InlineData(HouseGuest.Fox, 1.4)]
    public void Height_scales_with_the_multiplier_and_impulse_with_its_root(HouseGuest g, double m)
    {
        var s = SimFor(g, Floor600());
        s.JumpHeightPx.ShouldBe(81 * m, 1e-9);
        s.Place(100, 600);
        s.Jump(1).ShouldBeTrue();
        s.Vy.ShouldBe(-540 * Math.Sqrt(m), 1e-9);
    }

    [Fact]
    public void Height_still_scales_with_pet_size()
    {
        SimFor(HouseGuest.Frog, Floor600(), 2).JumpHeightPx.ShouldBe(81 * 1.8 * 2, 1e-9);
        SimFor(HouseGuest.Rabbit, Floor600(), 0.5).JumpHeightPx.ShouldBe(81 * 1.6 * 0.5, 1e-9);
    }

    [Fact]
    public void Planner_reaches_a_higher_top_for_a_frog_than_a_cat()
    {
        var seg = new[] { new SurfaceSegment(5, 200, 600, 520) }; // rise 80: above 0.85 * 81 = 68.85, under 0.85 * 145.8
        var cat = SimFor(HouseGuest.Cat, Floor600());
        var frog = SimFor(HouseGuest.Frog, Floor600());
        ReachPlanner.Pick(seg, 100, 600, null, 48, 1, cat).ShouldBeNull();
        ReachPlanner.Pick(seg, 100, 600, null, 48, 1, frog).ShouldNotBeNull();
    }

    [Fact]
    public void A_frog_jump_peaks_at_its_species_height()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 600));
        var s = SimFor(HouseGuest.Frog, w);
        s.Place(100, 600);
        s.Jump(1).ShouldBeTrue();
        var apex = 600.0;
        for (var i = 0; i < 400 && s.State == MotionState.Airborne; i++)
        {
            s.Step(1.0 / 60);
            apex = Math.Min(apex, s.FeetY);
        }
        (600 - apex).ShouldBeInRange(140, 147);
    }

    [Fact]
    public void A_high_jump_near_the_top_of_the_work_area_stays_covered()
    {
        // Only 90 px of headroom above a 64 px body on a 150 px floor; the frog would rise about 146.
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 150));
        var s = SimFor(HouseGuest.Frog, w);
        s.Place(960, 150);
        s.Jump(1).ShouldBeTrue();
        for (var i = 0; i < 600; i++)
        {
            s.Step(1.0 / 60);
            w.CoversBody(s.Cx, s.FeetY, 48, 64).ShouldBeTrue($"step {i}: feet {s.FeetY}");
        }
        s.State.ShouldBe(MotionState.Grounded);
    }
}
