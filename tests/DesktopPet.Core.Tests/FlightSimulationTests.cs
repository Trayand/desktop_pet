using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0023: the simulation's one goal-directed flight state.</summary>
public class FlightSimulationTests
{
    private const double H = 1.0 / 120;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);
    private static readonly SurfaceSegment Top = new(11, 500, 1100, 400);

    private static PetSimulation Sim(double cx = 800, double feet = 1032, double scale = 1, params SurfaceSegment[] tops)
    {
        var sim = PhysicsStepTests.Sim(TestLayouts.Wg(Area).WithSurfaces(tops), scale);
        sim.Place(cx, feet);
        return sim;
    }

    private static SimEvents Run(PetSimulation s, double seconds)
    {
        var ev = SimEvents.None;
        for (var t = 0.0; t < seconds && s.State == MotionState.Flying; t += H) ev |= s.Step(H).Events;
        return ev;
    }

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 0.5)]
    public void Flies_straight_at_scale_and_species_speed_without_gravity(double scale, double speed)
    {
        var s = Sim(400, 1032, scale);
        s.SpeedScale = speed;
        s.BeginFlight(1600, 1032, 120).ShouldBeTrue();
        s.State.ShouldBe(MotionState.Flying);
        for (var i = 0; i < 120; i++) s.Step(H);
        s.Cx.ShouldBe(400 + 120 * speed * scale, 0.5);
        s.FeetY.ShouldBe(1032, 0.001); // no gravity
        s.Vx.ShouldBe(120 * speed * scale, 0.001);
        s.Vy.ShouldBe(0, 0.001);
    }

    [Fact]
    public void Passes_up_through_a_window_top_and_lands_on_it()
    {
        var s = Sim(800, 1032, tops: Top);
        s.BeginFlight(800, 300, 120).ShouldBeTrue();
        Run(s, 10).HasFlag(SimEvents.FlightArrived).ShouldBeTrue();
        s.FeetY.ShouldBe(300); // passed the top at 400 on the way up; nothing under the goal
        s.State.ShouldBe(MotionState.Airborne);

        var t = Sim(800, 1032, tops: Top);
        t.BeginFlight(800, 400, 120);
        Run(t, 10).HasFlag(SimEvents.FlightArrived).ShouldBeTrue();
        t.State.ShouldBe(MotionState.Grounded);
        t.SupportSurfaceId.ShouldBe(11);
        t.FlightGoal.ShouldBeNull();
        t.Vx.ShouldBe(0);
    }

    [Fact]
    public void Leaving_the_work_areas_ends_the_flight_in_the_air()
    {
        var s = Sim(100, 500);
        s.BeginFlight(-500, 500, 120).ShouldBeTrue();
        var ev = Run(s, 10);
        ev.HasFlag(SimEvents.HitWall).ShouldBeTrue();
        s.State.ShouldBe(MotionState.Airborne);
        s.FlightGoal.ShouldBeNull();
        s.Cx.ShouldBeGreaterThanOrEqualTo(23);
    }

    [Fact]
    public void Refused_on_the_whole_desktop_while_held_or_frozen_and_for_bad_input()
    {
        var s = Sim();
        s.BeginFlight(double.NaN, 100, 120).ShouldBeFalse();
        s.BeginFlight(100, 100, 0).ShouldBeFalse();
        s.BeginHold();
        s.BeginFlight(100, 100, 120).ShouldBeFalse();
        var f = Sim();
        f.Freeze(true);
        f.BeginFlight(100, 100, 120).ShouldBeFalse();
        var r = Sim();
        r.SetMode(MovementMode.FreeRoam);
        r.BeginFlight(100, 100, 120).ShouldBeFalse();
    }

    private static PetSimulation Flying()
    {
        var s = Sim(800, 700);
        s.BeginFlight(900, 300, 120).ShouldBeTrue();
        return s;
    }

    [Fact]
    public void Every_other_motion_drops_the_flight_goal()
    {
        Action<PetSimulation>[] moves =
        [
            s => s.BeginHold(),
            s => s.Place(800, 1032),
            s => s.Freeze(true),
            s => s.Release(0, 0, false),
            s => s.BeginClimb(new ClimbableWall(WallSide.Left, 0, 1032, 0)),
            s => s.SetMode(MovementMode.FreeRoam),
            s => s.EndFlight(),
        ];
        foreach (var move in moves)
        {
            var s = Flying();
            move(s);
            s.State.ShouldNotBe(MotionState.Flying);
            s.FlightGoal.ShouldBeNull();
        }

        var j = Flying();
        j.Jump(1).ShouldBeFalse(); // only a grounded pet jumps: the flight goes on
        j.State.ShouldBe(MotionState.Flying);
    }

    [Fact]
    public void A_scale_change_keeps_the_goal_and_a_window_never_carries_a_flying_pet()
    {
        var s = Flying();
        s.Translate(5, 5).ShouldBeFalse();
        s.SetScale(2, 128, 96);
        s.FlightGoal.ShouldBe((900, 300));
        s.SupportSurfaceId.ShouldBeNull();
    }
}
