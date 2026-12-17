using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0015: the floating balloon house (planner, proximity rule, regrow schedule and the phase cycle).</summary>
public class BalloonFlightTests
{
    private const int Size = 100;
    private static readonly PxRect Work = new(0, 0, 1920, 1040);
    private static readonly BalloonPet[] NoPets = [];
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    private static BalloonFlight Flight(int seed = 1) => new(new BalloonDriftPlanner(new Random(seed)));

    private static BalloonContext Ctx(double groundCx = 500, double groundFeet = 1040, bool occupied = false,
        IReadOnlyList<BalloonPet>? pets = null, PxRect? work = null) =>
        new(work ?? Work, Size, groundCx, groundFeet, occupied, pets ?? NoPets);

    /// <summary>Enables and runs the lift-off to the end: the house is floating and resting.</summary>
    private static BalloonFlight Floating(out TimeSpan now)
    {
        var f = Flight();
        f.Enable(500, 1040, S(0));
        f.Step(S(0), Ctx()).ShouldBe(BalloonEvents.Redraw);
        f.Phase.ShouldBe(BalloonPhase.Lifting);
        f.Step(S(5), Ctx());
        f.Phase.ShouldBe(BalloonPhase.Floating);
        now = S(5);
        return f;
    }

    // ---- proximity rule

    [Fact]
    public void A_pet_on_the_ground_pops_it_by_horizontal_distance_alone()
    {
        var below = new BalloonPet(650, 1000, AlongGround: true);
        BalloonProximity.IsClose(below, 500, 300, Size).ShouldBeTrue(); // 150 px across, 700 px below: still close
        BalloonProximity.IsClose(below with { Cx = 701 }, 500, 300, Size).ShouldBeFalse();
    }

    [Fact]
    public void A_free_roaming_pet_uses_the_2d_distance_to_the_house_and_balloons()
    {
        var flier = new BalloonPet(500, 1000, AlongGround: false);
        BalloonProximity.IsClose(flier, 500, 300, Size).ShouldBeFalse(); // far below
        BalloonProximity.IsClose(flier with { CenterY = 300 }, 500, 300, Size).ShouldBeTrue();
        BalloonProximity.IsClose(flier with { Cx = 650, CenterY = 150 }, 500, 300, Size).ShouldBeTrue();
    }

    // ---- planner

    [Fact]
    public void Range_keeps_house_and_balloons_inside_the_work_area_above_its_floor()
    {
        var r = BalloonDriftPlanner.Range(Work, Size);
        r.MinCx.ShouldBe(50);
        r.MaxCx.ShouldBe(1870);
        r.MinFeet.ShouldBe(200); // the balloons' top touches the top of the work area
        r.MaxFeet.ShouldBe(940); // one house size above the floor (taskbar below is never used)
    }

    [Fact]
    public void Planned_spots_stay_in_range_and_include_the_top_of_the_monitor()
    {
        var p = new BalloonDriftPlanner(new Random(7));
        var r = BalloonDriftPlanner.Range(Work, Size);
        double cx = 960, feet = 900, highest = feet;
        for (var i = 0; i < 200; i++)
        {
            (cx, feet) = p.NextSpot(cx, feet, Work, Size, NoPets);
            cx.ShouldBeInRange(r.MinCx, r.MaxCx);
            feet.ShouldBeInRange(r.MinFeet, r.MaxFeet);
            highest = Math.Min(highest, feet);
        }
        highest.ShouldBeLessThan(r.MinFeet + Size);
    }

    [Fact]
    public void Planned_spots_are_seeded_and_keep_clear_of_pets()
    {
        var pets = new[] { new BalloonPet(960, 1000, AlongGround: true) };
        var a = new BalloonDriftPlanner(new Random(3));
        var b = new BalloonDriftPlanner(new Random(3));
        for (var i = 0; i < 50; i++)
        {
            var sa = a.NextSpot(400, 600, Work, Size, pets);
            sa.ShouldBe(b.NextSpot(400, 600, Work, Size, pets));
            if (sa != (400, 600)) Math.Abs(sa.Cx - 960).ShouldBeGreaterThan(BalloonDriftPlanner.PetClearanceSizes * Size);
        }
    }

    [Fact]
    public void Rest_glide_and_regrow_times_are_in_their_ranges()
    {
        var p = new BalloonDriftPlanner(new Random(11));
        for (var i = 0; i < 100; i++)
        {
            p.NextRest().ShouldBeInRange(S(5), S(20));
            p.NextRegrow().ShouldBeInRange(S(40), S(60));
        }
        BalloonDriftPlanner.GlideFor(0, Size).ShouldBe(S(1));
        BalloonDriftPlanner.GlideFor(10_000, Size).ShouldBe(S(3));
    }

    // ---- cycle

    [Fact]
    public void Off_by_default_and_does_nothing()
    {
        var f = Flight();
        f.Phase.ShouldBe(BalloonPhase.Off);
        f.Step(S(100), Ctx()).ShouldBe(BalloonEvents.None);
        f.NeedsFrames.ShouldBeFalse();
    }

    [Fact]
    public void Enabling_lifts_off_then_floats_and_rests_without_frames()
    {
        var f = Floating(out var now);
        f.Balloons.ShouldBe(BalloonFlight.Bunch);
        f.FeetY.ShouldBeLessThan(1040 - Size);
        f.NeedsFrames.ShouldBeFalse();
        f.Step(now + S(1), Ctx()).ShouldBe(BalloonEvents.None); // resting: nothing to draw
    }

    [Fact]
    public void After_the_rest_it_glides_smoothly_to_a_new_spot_then_rests_again()
    {
        var f = Floating(out var now);
        var t = now + S(21);
        var ev = f.Step(t, Ctx());
        ev.HasFlag(BalloonEvents.MovedSpot).ShouldBeTrue();
        f.IsGliding.ShouldBeTrue();
        f.NeedsFrames.ShouldBeTrue();
        var (fromCx, toCx) = (f.Cx, f.TargetCx);
        f.Step(t + S(0.5), Ctx());
        f.Cx.ShouldBeInRange(Math.Min(fromCx, toCx), Math.Max(fromCx, toCx));
        f.Step(t + S(3), Ctx()).ShouldBe(BalloonEvents.Redraw);
        f.IsGliding.ShouldBeFalse();
        f.Cx.ShouldBe(toCx);
        f.NeedsFrames.ShouldBeFalse();
    }

    [Fact]
    public void A_pet_close_by_pops_it_then_it_falls_to_the_ground_spot()
    {
        var f = Floating(out var now);
        var pets = new[] { new BalloonPet(f.Cx + 50, 1000, AlongGround: true) };
        f.Step(now, Ctx(pets: pets)).ShouldBe(BalloonEvents.Popped | BalloonEvents.Redraw);
        f.Phase.ShouldBe(BalloonPhase.Popped);
        f.Balloons.ShouldBe(0);
        f.NeedsFrames.ShouldBeTrue();
        f.Step(now + S(0.3), Ctx()).ShouldBe(BalloonEvents.Redraw);
        f.Phase.ShouldBe(BalloonPhase.Falling);
        var start = f.FeetY;
        f.Step(now + S(0.4), Ctx());
        f.FeetY.ShouldBeGreaterThan(start);
        f.FeetY.ShouldBeLessThan(1040);
        var landed = f.Step(now + S(5), Ctx(groundCx: 510, groundFeet: 1040));
        landed.HasFlag(BalloonEvents.Landed).ShouldBeTrue();
        f.Phase.ShouldBe(BalloonPhase.Regrowing);
        (f.Cx, f.FeetY).ShouldBe((510, 1040));
        f.NeedsFrames.ShouldBeFalse();
    }

    [Fact]
    public void The_fall_lands_on_a_ground_spot_that_changed_meanwhile()
    {
        var f = Floating(out var now);
        f.Pop(now).ShouldBeTrue();
        f.Step(now + S(0.3), Ctx());
        // A window top appeared under the house during the fall.
        f.Step(now + S(5), Ctx(groundFeet: 700)).HasFlag(BalloonEvents.Landed).ShouldBeTrue();
        f.FeetY.ShouldBe(700);
    }

    [Fact]
    public void Balloons_regrow_one_at_a_time_then_it_lifts_again()
    {
        var f = Floating(out var now);
        f.Pop(now);
        f.Step(now + S(0.3), Ctx());
        f.Step(now + S(5), Ctx());
        f.Phase.ShouldBe(BalloonPhase.Regrowing);
        var t = now + S(5);
        f.Step(t + S(30), Ctx()).ShouldBe(BalloonEvents.None); // nothing before 40 s
        var grown = 0;
        for (var s = 1; s <= 400 && f.Phase == BalloonPhase.Regrowing; s++)
        {
            var ev = f.Step(t + S(s), Ctx());
            if (ev.HasFlag(BalloonEvents.Grew)) grown++;
            f.Balloons.ShouldBe(grown);
        }
        grown.ShouldBe(5);
        f.Phase.ShouldBe(BalloonPhase.Lifting);
    }

    [Fact]
    public void A_full_regrow_takes_about_four_minutes()
    {
        var f = Floating(out var now);
        f.Pop(now);
        f.Step(now + S(0.3), Ctx());
        f.Step(now + S(5), Ctx());
        var t = now + S(5);
        var s = 0;
        while (f.Balloons < 5 && s < 1000) f.Step(t + S(++s), Ctx());
        s.ShouldBeInRange(200, 300);
    }

    [Fact]
    public void A_pet_sleeping_inside_keeps_it_grounded_until_it_leaves()
    {
        var f = Flight();
        f.Enable(500, 1040, S(0));
        f.Step(S(0), Ctx(occupied: true)).ShouldBe(BalloonEvents.None);
        f.Step(S(500), Ctx(occupied: true)).ShouldBe(BalloonEvents.None);
        f.Phase.ShouldBe(BalloonPhase.Regrowing);
        f.Step(S(501), Ctx()).ShouldBe(BalloonEvents.Redraw);
        f.Phase.ShouldBe(BalloonPhase.Lifting);
    }

    [Fact]
    public void A_pet_going_in_mid_air_lands_the_house_at_once()
    {
        var f = Floating(out var now);
        var ev = f.Step(now, Ctx(groundCx: 505, groundFeet: 1040, occupied: true));
        ev.ShouldBe(BalloonEvents.Landed | BalloonEvents.Redraw | BalloonEvents.Popped);
        f.Airborne.ShouldBeFalse();
        (f.Cx, f.FeetY).ShouldBe((505, 1040));

        var g = Floating(out now);
        g.Pop(now);
        g.Step(now + S(0.3), Ctx());
        g.Step(now + S(0.35), Ctx(occupied: true)).ShouldBe(BalloonEvents.Landed | BalloonEvents.Redraw); // already popped: no second pop
        g.Airborne.ShouldBeFalse();
    }

    [Fact]
    public void It_does_not_lift_off_next_to_a_pet()
    {
        var f = Flight();
        f.Enable(500, 1040, S(0));
        var pets = new[] { new BalloonPet(520, 1000, AlongGround: true) };
        f.Step(S(0), Ctx(pets: pets)).ShouldBe(BalloonEvents.None);
        f.Phase.ShouldBe(BalloonPhase.Regrowing);
        f.Step(S(30), Ctx()).ShouldBe(BalloonEvents.Redraw);
        f.Phase.ShouldBe(BalloonPhase.Lifting);
    }

    [Fact]
    public void A_pet_close_during_lift_off_pops_it()
    {
        var f = Flight();
        f.Enable(500, 1040, S(0));
        f.Step(S(0), Ctx());
        f.Step(S(0.5), Ctx(pets: [new BalloonPet(500, 900, AlongGround: false)])).HasFlag(BalloonEvents.Popped).ShouldBeTrue();
    }

    [Fact]
    public void Dropping_a_floating_house_keeps_the_balloons_and_rests_before_lifting()
    {
        var f = Floating(out var now);
        f.Dropped(800, 1040, now);
        f.Phase.ShouldBe(BalloonPhase.Regrowing);
        f.Balloons.ShouldBe(5);
        f.Airborne.ShouldBeFalse();
        f.Step(now + S(1), Ctx(groundCx: 800)).ShouldBe(BalloonEvents.None);
        f.Step(now + S(21), Ctx(groundCx: 800)).ShouldBe(BalloonEvents.Redraw);
        f.Phase.ShouldBe(BalloonPhase.Lifting);
    }

    [Fact]
    public void Settle_finishes_a_glide_or_a_fall_at_once()
    {
        var f = Floating(out var now);
        f.Step(now + S(21), Ctx());
        f.IsGliding.ShouldBeTrue();
        var to = (f.TargetCx, f.TargetFeetY);
        f.Settle(500, 1040, now + S(21.1));
        (f.Cx, f.FeetY).ShouldBe(to);
        f.NeedsFrames.ShouldBeFalse();

        f.Pop(now + S(22));
        f.Settle(600, 1040, now + S(22.1));
        f.Phase.ShouldBe(BalloonPhase.Regrowing);
        (f.Cx, f.FeetY).ShouldBe((600, 1040));
    }

    [Fact]
    public void Disable_ends_the_cycle_without_a_pop()
    {
        var f = Floating(out var now);
        f.Disable();
        f.Phase.ShouldBe(BalloonPhase.Off);
        f.Pop(now).ShouldBeFalse();
        f.Step(now, Ctx(pets: [new BalloonPet(500, 1000, true)])).ShouldBe(BalloonEvents.None);
    }

    [Fact]
    public void A_smaller_work_area_brings_a_floating_house_back_inside()
    {
        var f = Floating(out var now);
        var small = new PxRect(0, 0, 400, 600);
        var ev = f.Step(now + S(1), Ctx(work: small));
        ev.HasFlag(BalloonEvents.Redraw).ShouldBeTrue();
        var r = BalloonDriftPlanner.Range(small, Size);
        f.Cx.ShouldBeInRange(r.MinCx, r.MaxCx);
        f.FeetY.ShouldBeInRange(r.MinFeet, r.MaxFeet);
    }
}
