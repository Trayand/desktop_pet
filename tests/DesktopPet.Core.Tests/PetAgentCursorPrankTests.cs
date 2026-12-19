using DesktopPet.Core.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// The pet's part of the cursor prank (owner feedback 2026-12-11): it walks (or jumps) to the cursor so its mouth ends on it, then
/// carries it away a few body lengths and stops. The cursor itself is never moved here; these tests follow the mouth point.
/// </summary>
public class PetAgentCursorPrankTests
{
    private const double Dt = 0.016;
    private const double Fwd = 18, Up = 40, Radius = 6;

    private static (PetAgent A, PetSimulation S) Platform(double cx = 600, double feet = 1032, WorldGeometry? w = null)
    {
        var (a, s) = PetAgentTests.Make(w ?? PetAgentTests.Single(), 3, cx, feet);
        for (var i = 0; i < 4000 && s.State != MotionState.Grounded; i++) a.Tick(Dt);
        s.State.ShouldBe(MotionState.Grounded);
        a.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        a.Reset();
        a.SetPrankMouth(Fwd, Up);
        return (a, s);
    }

    private static (PetAgent A, PetSimulation S) Free(double cx = 960, double feet = 600)
    {
        var sim = PhysicsStepTests.Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        sim.Place(cx, feet);
        var a = new PetAgent(sim, new BehaviorSelector(new Random(7)), new Random(8));
        a.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        a.SetMovementMode(MovementMode.FreeRoam);
        sim.Place(cx, feet);
        a.Reset();
        a.SetPrankMouth(Fwd, Up);
        return (a, sim);
    }

    private static (double X, double Y) Mouth(PetAgent a, PetSimulation s) =>
        (s.Cx + (a.View.FacingLeft ? -Fwd : Fwd), s.FeetY - Up);

    private static double Dist((double X, double Y) m, double x, double y) => Math.Sqrt((m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y));

    private static void RunUntil(PetAgent a, Func<bool> done, double maxSeconds = 20)
    {
        for (var i = 0; i < (int)(maxSeconds / Dt) && !done(); i++) a.Tick(Dt);
    }

    // ---- taskbar and windows ----

    [Fact]
    public void Level_cursor_the_pet_walks_until_its_mouth_is_on_it()
    {
        var (a, s) = Platform();
        double cx = 900, cy = 1032 - Up;
        a.BeginCursorPrank(cx, cy, Radius).ShouldBeTrue();
        a.CursorPrank.ShouldBe(CursorPrankStage.Approach);
        a.Phase.ShouldBeOneOf(AgentPhase.Walking, AgentPhase.Running);
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Approach);
        a.CursorPrank.ShouldBe(CursorPrankStage.Wait);
        Dist(Mouth(a, s), cx, cy).ShouldBeLessThanOrEqualTo(Radius);
        a.View.FacingLeft.ShouldBeFalse();
    }

    [Fact]
    public void Cursor_to_the_left_faces_left_and_lines_up_the_mouth()
    {
        var (a, s) = Platform(900);
        double cx = 500, cy = 1032 - Up + 3;
        a.BeginCursorPrank(cx, cy, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Approach);
        a.CursorPrank.ShouldBe(CursorPrankStage.Wait);
        a.View.FacingLeft.ShouldBeTrue();
        Dist(Mouth(a, s), cx, cy).ShouldBeLessThanOrEqualTo(Radius);
    }

    [Fact]
    public void Cursor_above_within_jump_reach_the_pet_jumps_and_its_mouth_passes_the_cursor()
    {
        var (a, s) = Platform();
        var rise = 0.8 * s.JumpHeightPx;
        double cx = 760, cy = 1032 - Up - rise;
        a.BeginCursorPrank(cx, cy, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Approach);
        a.CursorPrank.ShouldBe(CursorPrankStage.Jump);
        var best = double.MaxValue;
        RunUntil(a, () =>
        {
            best = Math.Min(best, Dist(Mouth(a, s), cx, cy));
            return a.CursorPrank != CursorPrankStage.Jump;
        }, 3);
        best.ShouldBeLessThanOrEqualTo(Radius + 2);
        // Nobody grabbed: on landing the pet gives up and carries on normally.
        a.CursorPrank.ShouldBe(CursorPrankStage.GaveUp);
        s.State.ShouldBe(MotionState.Grounded);
    }

    [Theory]
    [InlineData(-1.0)]  // far above: out of jump reach
    [InlineData(+60.0)] // below the mouth
    public void Unreachable_cursor_is_refused_and_nothing_changes(double dyFromMouth)
    {
        var (a, s) = Platform();
        var y = dyFromMouth < 0 ? 1032 - Up - 2 * s.JumpHeightPx : 1032 - Up + dyFromMouth;
        var phase = a.Phase;
        var cx0 = s.Cx;
        a.BeginCursorPrank(800, y, Radius).ShouldBeFalse();
        a.CursorPrank.ShouldBe(CursorPrankStage.None);
        a.Phase.ShouldBe(phase);
        a.Tick(Dt);
        s.Cx.ShouldBe(cx0, 0.5);
    }

    [Fact]
    public void Cursor_beyond_the_floor_edge_is_refused()
    {
        var (a, _) = Platform(300, 452, TestLayouts.Wg(new PxRect(0, 0, 700, 452)));
        a.BeginCursorPrank(750, 452 - Up, Radius).ShouldBeFalse();
    }

    [Fact]
    public void Cursor_on_a_window_top_the_pet_does_not_stand_on_is_refused()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)).WithSurfaces(new[] { new SurfaceSegment(7, 400, 900, 700) });
        var (a, s) = Platform(600, 700, w);
        s.SupportSurfaceId.ShouldBe(7);
        a.BeginCursorPrank(1100, 700 - Up, Radius).ShouldBeFalse(); // past the end of its window top
        a.BeginCursorPrank(800, 700 - Up, Radius).ShouldBeTrue();
    }

    [Fact]
    public void Busy_pet_refuses()
    {
        var (a, _) = Platform();
        a.BeginNap().ShouldBeTrue();
        a.BeginCursorPrank(800, 1032 - Up, Radius).ShouldBeFalse();

        var (b, _) = Platform();
        b.Hold();
        b.BeginCursorPrank(800, 1032 - Up, Radius).ShouldBeFalse();
    }

    [Fact]
    public void Carry_walks_on_a_few_body_lengths_with_the_mouth_moving_smoothly_then_stops()
    {
        var (a, s) = Platform();
        a.BeginCursorPrank(800, 1032 - Up, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank == CursorPrankStage.Wait);
        a.BeginPrankCarry();
        a.CursorPrank.ShouldBe(CursorPrankStage.Carry);
        var start = Mouth(a, s);
        var last = start;
        var t = 0.0;
        RunUntil(a, () =>
        {
            var m = Mouth(a, s);
            Dist(m, last.X, last.Y).ShouldBeLessThan(CursorGrabMachine.PullStepPx); // one 33 ms tick moves less than one step
            last = m;
            t += Dt;
            return a.CursorPrank != CursorPrankStage.Carry;
        }, 3);
        a.CursorPrank.ShouldBe(CursorPrankStage.Done);
        t.ShouldBeLessThan(CursorGrabMachine.MaxDuration.TotalSeconds);
        (last.X - start.X).ShouldBeGreaterThanOrEqualTo(s.BodyWidthPx * 1.5); // walked on, the way it was facing
        s.State.ShouldBe(MotionState.Grounded);
        a.EndCursorPrank(cheer: true);
        a.CursorPrank.ShouldBe(CursorPrankStage.None);
        a.Phase.ShouldBe(AgentPhase.Stunned);
        a.View.Anim.ShouldBe("happy");
    }

    [Fact]
    public void Carry_with_no_room_ahead_backs_away_still_facing_the_cursor()
    {
        var (a, s) = Platform(1840);
        a.BeginCursorPrank(1900, 1032 - Up, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank == CursorPrankStage.Wait);
        var x0 = s.Cx;
        a.BeginPrankCarry();
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Carry, 3);
        s.Cx.ShouldBeLessThan(x0 - s.BodyWidthPx);
        a.View.FacingLeft.ShouldBeFalse();
    }

    [Fact]
    public void A_grab_from_a_jump_comes_down_with_the_pet_then_walks_away()
    {
        var (a, s) = Platform();
        var rise = 0.6 * s.JumpHeightPx;
        double cx = 760, cy = 1032 - Up - rise;
        a.BeginCursorPrank(cx, cy, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank == CursorPrankStage.Jump && Dist(Mouth(a, s), cx, cy) <= Radius);
        a.BeginPrankCarry();
        a.CursorPrank.ShouldBe(CursorPrankStage.CarryAir);
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.CarryAir, 3);
        a.CursorPrank.ShouldBe(CursorPrankStage.Carry);
        s.FeetY.ShouldBe(1032, 1);
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Carry, 3);
        a.CursorPrank.ShouldBe(CursorPrankStage.Done);
    }

    [Fact]
    public void Picking_the_pet_up_ends_its_part_and_a_late_end_changes_nothing()
    {
        var (a, _) = Platform();
        a.BeginCursorPrank(900, 1032 - Up, Radius).ShouldBeTrue();
        a.Tick(Dt);
        a.Hold();
        a.CursorPrank.ShouldBe(CursorPrankStage.GaveUp);
        a.EndCursorPrank(cheer: false);
        a.CursorPrank.ShouldBe(CursorPrankStage.None);
        a.Phase.ShouldBe(AgentPhase.Held);
    }

    [Fact]
    public void End_without_cheer_during_the_approach_resumes_normal_choices()
    {
        var (a, s) = Platform();
        a.BeginCursorPrank(1200, 1032 - Up, Radius).ShouldBeTrue();
        RunUntil(a, () => false, 0.3);
        a.EndCursorPrank(cheer: false);
        a.CursorPrank.ShouldBe(CursorPrankStage.None);
        a.Phase.ShouldBe(AgentPhase.Resting); // the idle plan
        RunUntil(a, () => false, 0.6); // friction settles the leftover speed
        var x = s.Cx;
        RunUntil(a, () => false, 1);
        s.Cx.ShouldBe(x, 0.5); // no longer walking to the cursor
    }

    [Fact]
    public void Waiting_without_a_grab_gives_up_after_a_moment()
    {
        var (a, s) = Platform();
        a.BeginCursorPrank(s.Cx + Fwd, 1032 - Up, Radius).ShouldBeTrue();
        a.CursorPrank.ShouldBe(CursorPrankStage.Wait);
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Wait, 3);
        a.CursorPrank.ShouldBe(CursorPrankStage.GaveUp);
    }

    // ---- whole desktop ----

    [Fact]
    public void Whole_desktop_walks_straight_to_a_cursor_anywhere_in_its_work_area()
    {
        var (a, s) = Free();
        double cx = 1300, cy = 250;
        a.BeginCursorPrank(cx, cy, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Approach);
        a.CursorPrank.ShouldBe(CursorPrankStage.Wait);
        Dist(Mouth(a, s), cx, cy).ShouldBeLessThanOrEqualTo(Radius);
    }

    [Fact]
    public void Whole_desktop_carry_walks_away_and_stops()
    {
        var (a, s) = Free();
        a.BeginCursorPrank(700, 400, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank == CursorPrankStage.Wait);
        a.View.FacingLeft.ShouldBeTrue();
        var x0 = s.Cx;
        a.BeginPrankCarry();
        RunUntil(a, () => a.CursorPrank != CursorPrankStage.Carry, 3);
        a.CursorPrank.ShouldBe(CursorPrankStage.Done);
        s.Cx.ShouldBeLessThan(x0 - s.BodyWidthPx * 1.5);
    }

    [Fact]
    public void Whole_desktop_cursor_the_head_cannot_reach_is_refused()
    {
        var (a, _) = Free();
        a.BeginCursorPrank(960, 2, Radius).ShouldBeFalse(); // above the work area top: the head never gets there
        a.BeginCursorPrank(4000, 500, Radius).ShouldBeFalse(); // another monitor (outside every work area)
    }

    // ---- ADR-0012: the cursor keeps matching the picture ----

    private static (PetAgent A, PetSimulation S) PlatformAt(double scale, HouseGuest species)
    {
        var (a, s) = PetAgentTests.Make(PetAgentTests.Single(), 3, 600, 1032, scale);
        for (var i = 0; i < 4000 && s.State != MotionState.Grounded; i++) a.Tick(Dt);
        a.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        a.SetSpecies(SpeciesTraits.For(species, 21));
        a.Reset();
        a.SetPrankMouth(Fwd * scale, Up * scale);
        return (a, s);
    }

    [Theory]
    [InlineData(1.0, HouseGuest.Cat)]
    [InlineData(2.25, HouseGuest.Rabbit)] // 150 % display scale, 150 % pet, the fastest species: 366 px/s before ADR-0012
    [InlineData(3.0, HouseGuest.Cat)]     // 200 % display scale, 150 % pet: 390 px/s before ADR-0012
    [InlineData(4.5, HouseGuest.Rabbit)]
    public void The_carry_walk_never_outpaces_the_cursor_step(double scale, HouseGuest species)
    {
        var (a, s) = PlatformAt(scale, species);
        a.BeginCursorPrank(s.Cx + Fwd * scale, 1032 - Up * scale, Radius * scale).ShouldBeTrue();
        a.CursorPrank.ShouldBe(CursorPrankStage.Wait);
        a.BeginPrankCarry();
        var x = s.Cx;
        var maxStep = 0.0;
        for (var i = 0; i < 60 && a.CursorPrank == CursorPrankStage.Carry; i++)
        {
            a.Tick(0.033);
            maxStep = Math.Max(maxStep, Math.Abs(s.Cx - x));
            x = s.Cx;
        }
        maxStep.ShouldBeGreaterThan(0);
        maxStep.ShouldBeLessThanOrEqualTo(PetAgent.PrankCarryMaxPxPerSecond * 0.033 + 0.5);
        (PetAgent.PrankCarryMaxPxPerSecond * 0.033).ShouldBeLessThan(CursorGrabMachine.PullStepPx);
    }

    [Fact]
    public void After_the_grab_the_pet_holds_still_in_its_run_pose_before_it_walks_off()
    {
        var (a, s) = Platform();
        a.BeginCursorPrank(800, 1032 - Up, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank == CursorPrankStage.Wait);
        RunUntil(a, () => false, 0.4); // the arrival's leftover speed settles
        a.CursorPrank.ShouldBe(CursorPrankStage.Wait);
        var x0 = s.Cx;
        a.BeginPrankCarry();
        a.View.Anim.ShouldBe("run");
        RunUntil(a, () => false, PetAgent.PrankGripSeconds - 0.02);
        s.Cx.ShouldBe(x0, 0.5); // the grip: the cursor settles into the run pose's mouth first
        RunUntil(a, () => false, 0.2);
        s.Cx.ShouldBeGreaterThan(x0 + 2);
    }

    [Fact]
    public void A_grab_in_the_air_stops_the_rise_and_floats_down_no_faster_than_the_cursor_step()
    {
        var (a, s) = PlatformAt(3.0, HouseGuest.Cat);
        var rise = 0.4 * s.JumpHeightPx;
        double cx = 760, cy = 1032 - Up * 3 - rise;
        a.BeginCursorPrank(cx, cy, Radius * 3).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank == CursorPrankStage.Jump && s.Vy < -100);
        a.CursorPrank.ShouldBe(CursorPrankStage.Jump);
        a.BeginPrankCarry();
        a.CursorPrank.ShouldBe(CursorPrankStage.CarryAir);
        s.Vy.ShouldBe(0); // caught: no longer rising at jump speed
        var y = s.FeetY;
        for (var i = 0; i < 200 && a.CursorPrank == CursorPrankStage.CarryAir; i++)
        {
            a.Tick(0.033);
            Math.Abs(s.FeetY - y).ShouldBeLessThanOrEqualTo(PetAgent.PrankCarryMaxPxPerSecond * 0.033 + 0.5);
            y = s.FeetY;
        }
        a.CursorPrank.ShouldBe(CursorPrankStage.Carry);
        s.AirSpeedCapPx.ShouldNotBeNull();
        a.Tick(0.033);
        s.AirSpeedCapPx.ShouldBeNull(); // normal physics again once the pet is down
    }

    // ---- ADR-0018: the drawn shift ----

    private static (PetAgent A, PetSimulation S) Shifted()
    {
        var (a, s) = Platform();
        a.BeginCursorPrank(800, 1032 - Up, Radius).ShouldBeTrue();
        RunUntil(a, () => a.CursorPrank == CursorPrankStage.Wait);
        a.BeginPrankCarry();
        a.PinPrankMouth(Fwd - 5, Up - 30); // the carry pose holds its mouth elsewhere
        a.PrankPinActive.ShouldBeTrue();
        return (a, s);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_shift_left_when_the_prank_ends_eases_to_zero(bool cheer)
    {
        var (a, _) = Shifted();
        var before = a.PrankDrawOffset;
        a.EndCursorPrank(cheer);
        a.PrankDrawOffset.ShouldBe(before); // no snap at the let-go
        var last = Math.Abs(before.Y);
        for (var i = 0; i < 200; i++)
        {
            a.Tick(Dt);
            var y = Math.Abs(a.PrankDrawOffset.Y);
            (last - y).ShouldBeLessThanOrEqualTo(PetAgent.PrankPinEasePxPerSecond * Dt + 1e-9);
            last = y;
        }
        a.PrankPinActive.ShouldBeFalse();
    }

    [Theory]
    [InlineData("hold")]
    [InlineData("freeze")]
    [InlineData("reset")]
    [InlineData("mode")]
    [InlineData("scale")]
    public void A_pick_up_freeze_reset_mode_or_scale_change_drops_the_shift_at_once(string what)
    {
        var (a, s) = Shifted();
        a.EndCursorPrank(false);
        switch (what)
        {
            case "hold": a.Hold(); break;
            case "freeze": a.SetFrozen(true); break;
            case "reset": a.Reset(); break;
            case "mode": a.SetMovementMode(MovementMode.FreeRoam); break;
            default: s.SetScale(s.Scale * 1.5, s.SizePx, s.BodyWidthPx); break;
        }
        a.PrankDrawOffset.ShouldBe((0.0, 0.0));
    }
}
