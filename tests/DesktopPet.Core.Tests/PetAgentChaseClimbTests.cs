using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PetAgentChaseClimbTests
{
    private const double Dt = 0.016;

    private static WorldGeometry Narrow() => TestLayouts.Wg(new PxRect(0, 0, 700, 452));

    private static WorldGeometry Floor600(params SurfaceSegment[] segs) =>
        TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces(segs);

    private static BehaviorPlan IdlePlan() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(3));

    private static CursorTarget Above(double x, double y) => new(x, true, y, true);

    /// <summary>Grounded, resting agent (idle forced) so BuildContext sees a settled pet.</summary>
    private static (PetAgent Agent, PetSimulation Sim) Setup(WorldGeometry w, double cx, double feet, int seed = 1)
    {
        var (a, s) = PetAgentTests.Make(w, seed, cx, feet);
        for (var i = 0; i < 4000 && s.State != MotionState.Grounded; i++) a.Tick(Dt);
        s.State.ShouldBe(MotionState.Grounded);
        a.PlanOverride = _ => IdlePlan();
        a.Reset();
        return (a, s);
    }

    /// <summary>Forces the next decision with <paramref name="make"/> then idles afterwards; returns the context seen.</summary>
    private static SelectionContext Force(PetAgent a, Func<SelectionContext, BehaviorPlan> make)
    {
        SelectionContext seen = default;
        var called = false;
        a.PlanOverride = c =>
        {
            seen = c;
            called = true;
            a.PlanOverride = _ => IdlePlan();
            return make(c);
        };
        a.Reset();
        called.ShouldBeTrue();
        return seen;
    }

    private static BehaviorPlan ChasePlan(SelectionContext c) =>
        new(Behavior.Chase, c.Chase.Direction, c.Chase.DistanceArt, TimeSpan.FromSeconds(8), c.Chase.ViaReach, c.Chase.ViaWall);

    private static void RunUntil(PetAgent a, Func<bool> done, double maxSeconds = 20)
    {
        for (var i = 0; i < (int)(maxSeconds / Dt) && !done(); i++) a.Tick(Dt);
    }

    // ----- Task 2: routing -----

    [Fact]
    public void Wall_hint_for_above_target()
    {
        var (a, _) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(150, 150));
        var ctx = a.BuildContext();
        ctx.Chase.Available.ShouldBeTrue();
        ctx.Chase.ViaWall.ShouldBeTrue();
        ctx.Chase.ViaReach.ShouldBeFalse();
        ctx.Chase.Direction.ShouldBe(-1);
        ctx.Chase.DistanceArt.ShouldBe(ctx.ClimbWallDistanceArt);
    }

    [Fact]
    public void Hop_hint_for_above_target_and_hop_beats_wall()
    {
        var seg = new SurfaceSegment(42, 250, 650, 550);
        var (a, _) = Setup(Floor600(seg), 100, 600);
        a.SetCursor(0, Above(400, 100));
        var ctx = a.BuildContext();
        ctx.ReachDirection.ShouldBe(1);
        ctx.ClimbWallDirection.ShouldNotBe(0); // a wall is available too
        ctx.Chase.Available.ShouldBeTrue();
        ctx.Chase.ViaReach.ShouldBeTrue();
        ctx.Chase.ViaWall.ShouldBeFalse();
        ctx.Chase.Direction.ShouldBe(ctx.ReachDirection);
        ctx.Chase.DistanceArt.ShouldBe(ctx.ReachApproachArt);
    }

    [Fact]
    public void Occluder_rects_remove_the_wall_offer_without_surfaces()
    {
        var world = Narrow();
        world.Surfaces.Count.ShouldBe(0);
        var (a, _) = Setup(world, 150, 452);
        a.SetCursor(0, Above(150, 150));
        a.BuildContext().Chase.ViaWall.ShouldBeTrue();

        // (a) maximized window
        a.SetOccluders([new PxRect(0, 0, 700, 452)]);
        a.BuildContext().Chase.Available.ShouldBeFalse();
        // (b) top within SizePx of the work-area top
        a.SetOccluders([new PxRect(0, 20, 400, 452)]);
        a.BuildContext().Chase.Available.ShouldBeFalse();
        // (c) partial window over the column
        a.SetOccluders([new PxRect(0, 300, 300, 452)]);
        a.BuildContext().Chase.Available.ShouldBeFalse();
        // (d) window that does not touch the column
        a.SetOccluders([new PxRect(300, 100, 600, 452)]);
        a.BuildContext().Chase.ViaWall.ShouldBeTrue();
        // (e) taskbar below the feet
        a.SetOccluders([new PxRect(0, 452, 700, 492)]);
        a.BuildContext().Chase.ViaWall.ShouldBeTrue();
        // (e2) auto-hidden taskbar sliver 1 px over the feet is within tolerance
        a.SetOccluders([new PxRect(0, 451, 700, 492)]);
        a.BuildContext().Chase.ViaWall.ShouldBeTrue();
        a.SetOccluders([new PxRect(0, 440, 700, 492)]);
        a.BuildContext().Chase.Available.ShouldBeFalse();
        // (f) empty lists restore
        a.SetOccluders([new PxRect(0, 0, 700, 452)]);
        a.SetOccluders([]);
        a.BuildContext().Chase.ViaWall.ShouldBeTrue();
        // (g) inverted or absurd rects are ignored
        a.SetOccluders([new PxRect(700, 0, 0, 452), new PxRect(0, 452, 700, 0), new PxRect(-500000, 0, 500000, 452)]);
        a.BuildContext().Chase.ViaWall.ShouldBeTrue();
        a.SetOccluders(null!);
        a.BuildContext().Chase.ViaWall.ShouldBeTrue();
    }

    [Fact]
    public void Standing_on_a_window_top_offers_no_wall()
    {
        var seg = new SurfaceSegment(8, 100, 600, 402);
        var (a, s) = Setup(Narrow().WithSurfaces([seg]), 350, 402);
        for (var i = 0; i < 200; i++) a.Tick(Dt);
        s.SupportSurfaceId.ShouldBe(8L);
        a.SetCursor(0, Above(350, 100));
        var ctx = a.BuildContext();
        ctx.Chase.ViaWall.ShouldBeFalse();
    }

    [Fact]
    public void Legacy_level_target_gives_the_old_floor_hint_and_above_never_does()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, new CursorTarget(600, true));
        var h = a.BuildContext().Chase;
        h.Available.ShouldBeTrue();
        h.ViaReach.ShouldBeFalse();
        h.ViaWall.ShouldBeFalse();
        h.Direction.ShouldBe(1);
        h.DistanceArt.ShouldBe(Math.Max(0, (600 - s.Cx) / s.Scale - CursorFollow.StopShortArt), 1e-9);

        // Above target with no route: default hint, never a floor chase.
        var (b, _) = Setup(TestLayouts.Wg(new PxRect(0, 0, 3000, 452)), 1500, 452);
        b.SetCursor(0, Above(2900, 100));
        b.BuildContext().Chase.ShouldBe(default);
    }

    [Fact]
    public void Bad_or_unfit_states_give_no_above_hint()
    {
        var (a, _) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(150, double.NaN)); // dropped by SetCursor
        a.BuildContext().Chase.Available.ShouldBeFalse();
        a.SetCursor(0, new CursorTarget(150, true, double.PositiveInfinity, true));
        a.BuildContext().Chase.Available.ShouldBeFalse();

        a.SetCursor(0, Above(150, 100));
        a.BeginNap().ShouldBeTrue();
        a.BuildContext().Chase.Available.ShouldBeFalse();
        a.EndNap();

        var (f, _) = Setup(Narrow(), 150, 452);
        f.SetCursor(0, Above(150, 100));
        f.SetFrozen(true);
        f.BuildContext().Chase.Available.ShouldBeFalse();

        var (air, _) = Setup(Narrow(), 150, 452);
        air.SetCursor(0, Above(150, 100));
        air.Hold();
        air.Release(0, -300, true);
        air.BuildContext().Chase.Available.ShouldBeFalse();

        var (c, _) = Setup(Narrow(), 150, 452);
        c.ExpressiveEnabled = true;
        c.PlanOverride = _ => new BehaviorPlan(Behavior.Jump, 1, 0, TimeSpan.Zero);
        c.Reset();
        c.Phase.ShouldBe(AgentPhase.Crouching);
        c.SetCursor(0, Above(150, 100));
        c.BuildContext().Chase.Available.ShouldBeFalse();
    }

    [Fact]
    public void Hop_route_walks_to_takeoff_flies_and_lands_within_the_cap()
    {
        var seg = new SurfaceSegment(42, 250, 650, 550);
        var (a, s) = Setup(Floor600(seg), 100, 600);
        a.SetCursor(0, Above(400, 100));
        var ctx = Force(a, ChasePlan);
        ctx.Chase.ViaReach.ShouldBeTrue();
        a.IsChasing.ShouldBeTrue();
        a.IsClimbChase.ShouldBeFalse();
        var start = a.Now;
        var sawFlight = false;
        long? landed = null;
        for (var i = 0; i < 4000 && landed is null; i++)
        {
            a.Tick(Dt);
            if (a.Phase == AgentPhase.Jumping) { sawFlight = true; a.IsChasing.ShouldBeTrue(); }
            if (s.State == MotionState.Grounded && s.SupportSurfaceId is long id) landed = id;
        }
        sawFlight.ShouldBeTrue();
        landed.ShouldBe(42L);
        a.IsChasing.ShouldBeFalse();
        (a.Now - start).TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.ChaseTotalMaxSeconds);
    }

    [Fact]
    public void Hop_approach_is_capped_at_eight_seconds()
    {
        // A forced hop with a 500 art px approach (11 s at 45 px/s) must be abandoned by the 8 s cap.
        var (a, _) = Setup(Floor600(), 100, 600);
        a.SetCursor(0, Above(900, 100));
        var start = a.Now;
        Force(a, _ => new BehaviorPlan(Behavior.Chase, 1, 500, TimeSpan.FromSeconds(8), ViaReach: true));
        a.IsChasing.ShouldBeTrue();
        RunUntil(a, () => !a.IsChasing, 10);
        a.IsChasing.ShouldBeFalse();
        (a.Now - start).TotalSeconds.ShouldBeInRange(7.9, 8.1);
    }

    [Fact]
    public void No_hint_never_starts_a_route_and_interruptions_clear_it()
    {
        var (a, _) = Setup(Narrow(), 150, 452);
        a.IsChasing.ShouldBeFalse();
        for (var i = 0; i < 50; i++) a.Tick(Dt);
        a.IsChasing.ShouldBeFalse();

        foreach (var interrupt in new Action<PetAgent>[]
                 { x => x.Hold(), x => x.SetFrozen(true), x => x.Reset(), x => x.Stun(TimeSpan.FromSeconds(1), "idle") })
        {
            var seg = new SurfaceSegment(42, 250, 650, 550);
            var (h, _) = Setup(Floor600(seg), 100, 600);
            h.SetCursor(0, Above(400, 100));
            Force(h, ChasePlan);
            for (var i = 0; i < 10; i++) h.Tick(Dt);
            h.IsChasing.ShouldBeTrue();
            interrupt(h);
            h.IsChasing.ShouldBeFalse();
        }
    }

    [Fact]
    public void Hop_into_a_wall_never_grabs_it_and_the_route_ends_within_the_cap()
    {
        // A plain jump never grabs a wall (only a throw does), so the BeginCling Hop-clear is purely defensive.
        var (a, s) = Setup(Narrow(), 60, 452);
        a.SetCursor(0, Above(60, 100));
        var start = a.Now;
        Force(a, c => new BehaviorPlan(Behavior.Chase, -1, 0, TimeSpan.FromSeconds(8), ViaReach: true));
        a.IsChasing.ShouldBeTrue();
        for (var i = 0; i < 2000 && a.IsChasing; i++)
        {
            a.Tick(Dt);
            a.Phase.ShouldNotBe(AgentPhase.Clinging);
        }
        a.IsChasing.ShouldBeFalse();
        a.IsClimbChase.ShouldBeFalse();
        (a.Now - start).TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.ChaseTotalMaxSeconds);
    }

    [Fact]
    public void Pounce_armed_during_a_route_changes_nothing()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 200));
        Force(a, ChasePlan);
        a.ArmPounce("jump");
        var sawStunJump = false;
        var arrival = false;
        for (var i = 0; i < 2000; i++)
        {
            a.Tick(Dt);
            if (a.Phase == AgentPhase.Stunned && a.View.Anim == "jump") sawStunJump = true;
            arrival |= a.TakeChaseArrival();
        }
        sawStunJump.ShouldBeFalse();
        arrival.ShouldBeFalse();
    }

    [Fact]
    public void Icon_play_is_not_blocked_after_a_route()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 200));
        Force(a, ChasePlan);
        RunUntil(a, () => !a.IsChasing && a.Phase != AgentPhase.ClimbApproach, 20);
        a.IsChasing.ShouldBeFalse();
        for (var i = 0; i < 400 && s.State != MotionState.Grounded; i++) a.Tick(Dt);
        a.SetCursor(0, null);
        a.SetPlayTarget(new PropTarget(s.Cx + 100, s.FeetY, s.SupportSurfaceId));
        // settle on the ground state then ask for a context
        for (var i = 0; i < 400; i++) a.Tick(Dt);
        a.BuildContext().Play.Available.ShouldBeTrue();
    }

    // ----- Task 3: wall climb -----

    [Fact]
    public void Wall_route_approach_then_cling_flush_then_up_only_then_detach_and_land()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 200));
        var ctx = Force(a, ChasePlan);
        ctx.Chase.ViaWall.ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.ClimbApproach);
        a.View.Anim.ShouldBe("walk");
        a.IsChasing.ShouldBeTrue();
        a.IsClimbChase.ShouldBeTrue();

        var start = a.Now;
        RunUntil(a, () => a.Phase == AgentPhase.Clinging, 9);
        a.Phase.ShouldBe(AgentPhase.Clinging);
        a.View.Anim.ShouldBe("climb");
        a.View.FacingLeft.ShouldBeTrue();
        s.Cx.ShouldBe(24);
        a.IsChasing.ShouldBeTrue();

        var prev = s.FeetY;
        var rising = 0;
        var holdTicks = 0;
        var inHold = false;
        while (a.Phase == AgentPhase.Clinging)
        {
            a.IsChasing.ShouldBeTrue();
            a.Tick(Dt);
            if (a.Phase != AgentPhase.Clinging) break;
            s.FeetY.ShouldBeLessThanOrEqualTo(prev + 1e-9); // never moves down: no random flip
            if (s.FeetY < prev - 0.5) rising++;
            if (Math.Abs(s.FeetY - prev) < 1e-9 && s.FeetY - 32 <= 200 + 1) { inHold = true; holdTicks++; }
            prev = s.FeetY;
        }
        rising.ShouldBeGreaterThan(0);
        inHold.ShouldBeTrue();
        holdTicks.ShouldBeLessThanOrEqualTo((int)(PetAgent.ChaseHoldSeconds / Dt) + 2);
        (s.FeetY - 32).ShouldBeLessThanOrEqualTo(200 + 1);
        a.Phase.ShouldBe(AgentPhase.Falling);
        a.IsChasing.ShouldBeFalse();
        (a.Now - start).TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.ChaseTotalMaxSeconds);
        RunUntil(a, () => s.State == MotionState.Grounded, 5);
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(452, 1.0);
    }

    [Fact]
    public void Wall_route_hold_shows_the_still_cling_pose_and_steps_only_while_moving()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 200));
        Force(a, ChasePlan);
        RunUntil(a, () => a.Phase == AgentPhase.Clinging, 9);
        a.Phase.ShouldBe(AgentPhase.Clinging);
        a.View.Anim.ShouldBe("climb");

        var prev = s.FeetY;
        var climbTicks = 0;
        var clingTicks = 0;
        TimeSpan? clingStart = null;
        while (a.Phase == AgentPhase.Clinging)
        {
            a.Tick(Dt);
            if (a.Phase != AgentPhase.Clinging) break;
            var moved = Math.Abs(s.FeetY - prev) > 1e-9;
            prev = s.FeetY;
            var view = a.View;
            if (view.Anim == "cling")
            {
                clingTicks++;
                clingStart ??= view.AnimStart;
                view.AnimStart.ShouldBe(clingStart.Value); // one still pose for the whole hold, never restarted
                s.ClimbVelocityArt.ShouldBe(0);
            }
            else
            {
                view.Anim.ShouldBe("climb");
                moved.ShouldBeTrue(); // the climb strip only plays while the body moves
                climbTicks++;
            }
        }
        climbTicks.ShouldBeGreaterThan(0);
        clingTicks.ShouldBeGreaterThan(0);
        clingTicks.ShouldBeLessThanOrEqualTo((int)(PetAgent.ChaseHoldSeconds / Dt) + 2);
        a.Phase.ShouldBe(AgentPhase.Falling);
        a.View.Anim.ShouldBe("fall");
    }

    [Fact]
    public void Wander_cling_keeps_stepping_because_it_always_moves()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        Force(a, c => new BehaviorPlan(Behavior.Climb, -1, 0, TimeSpan.FromSeconds(4)));
        RunUntil(a, () => a.Phase == AgentPhase.Clinging, 9);
        a.Phase.ShouldBe(AgentPhase.Clinging);
        var ticks = 0;
        while (a.Phase == AgentPhase.Clinging)
        {
            a.Tick(Dt);
            if (a.Phase != AgentPhase.Clinging) break;
            a.View.Anim.ShouldBe("climb");
            s.ClimbVelocityArt.ShouldNotBe(0);
            ticks++;
        }
        ticks.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Unreachable_cursor_height_is_capped_by_the_cling_limit()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 0));
        Force(a, ChasePlan);
        var start = a.Now;
        RunUntil(a, () => a.Phase == AgentPhase.Clinging, 9);
        var clingStart = a.Now;
        RunUntil(a, () => a.Phase != AgentPhase.Clinging, 10);
        (a.Now - clingStart).TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.ChaseClimbMaxSeconds + Dt + 1e-9);
        (a.Now - start).TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.ChaseTotalMaxSeconds);
        a.IsChasing.ShouldBeFalse();
    }

    [Fact]
    public void Climb_cap_reached_is_a_separate_hold_not_a_flip()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 0));
        Force(a, ChasePlan);
        RunUntil(a, () => a.Phase == AgentPhase.Clinging, 9);
        var capFeet = 452 - 0.7 * 452;
        var sawCap = false;
        var clingStart = a.Now;
        while (a.Phase == AgentPhase.Clinging)
        {
            a.Tick(Dt);
            if (a.Phase != AgentPhase.Clinging) break;
            if ((a.LastEvents & SimEvents.ClimbCapReached) != 0) sawCap = true;
            s.FeetY.ShouldBeLessThanOrEqualTo(452);
            s.FeetY.ShouldBeGreaterThanOrEqualTo(capFeet - 0.01);
        }
        sawCap.ShouldBeTrue();
        (a.Now - clingStart).TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.ChaseClimbMaxSeconds + Dt + 1e-9);
    }

    [Fact]
    public void Wall_approach_is_abandoned_after_eight_seconds()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 1000, 452));
        var (a, s) = Setup(world, 396 + 24, 452);
        a.SetCursor(0, Above(30, 100));
        var ctx = Force(a, ChasePlan);
        ctx.Chase.ViaWall.ShouldBeTrue();
        var start = a.Now;
        RunUntil(a, () => a.Phase != AgentPhase.ClimbApproach, 10);
        a.Phase.ShouldNotBe(AgentPhase.ClimbApproach);
        a.IsChasing.ShouldBeFalse();
        (a.Now - start).TotalSeconds.ShouldBeLessThanOrEqualTo(8.2);
        s.Cx.ShouldBeGreaterThan(24); // never reached the wall
    }

    [Fact]
    public void Cover_during_approach_ends_the_route()
    {
        foreach (var rect in new[] { new PxRect(0, 0, 700, 452), new PxRect(0, 20, 400, 452) })
        {
            var (a, _) = Setup(Narrow(), 150, 452);
            a.SetCursor(0, Above(30, 200));
            Force(a, ChasePlan);
            for (var i = 0; i < 20; i++) a.Tick(Dt);
            a.Phase.ShouldBe(AgentPhase.ClimbApproach);
            a.SetOccluders([rect]);
            a.Tick(Dt);
            a.Phase.ShouldNotBe(AgentPhase.ClimbApproach);
            a.Phase.ShouldNotBe(AgentPhase.Clinging);
            a.IsChasing.ShouldBeFalse();
            RunUntil(a, () => false, 3);
            a.Phase.ShouldNotBe(AgentPhase.Clinging);
        }
    }

    [Fact]
    public void Cover_during_cling_detaches_and_falls_to_the_floor()
    {
        var (a, s) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 100));
        Force(a, ChasePlan);
        RunUntil(a, () => a.Phase == AgentPhase.Clinging, 9);
        RunUntil(a, () => s.FeetY < 400, 5);
        a.Phase.ShouldBe(AgentPhase.Clinging);
        a.SetOccluders([new PxRect(0, 0, 700, 452)]);
        a.Tick(Dt);
        a.Phase.ShouldBe(AgentPhase.Falling);
        a.IsChasing.ShouldBeFalse();
        RunUntil(a, () => s.State == MotionState.Grounded, 5);
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(452, 1.0);
    }

    [Fact]
    public void Lost_target_ends_the_route_and_non_above_target_keeps_it()
    {
        // mid-approach, null target
        var (a, _) = Setup(Narrow(), 150, 452);
        a.SetCursor(0, Above(30, 200));
        Force(a, ChasePlan);
        for (var i = 0; i < 20; i++) a.Tick(Dt);
        a.SetCursor(0, null);
        a.Tick(Dt);
        a.Phase.ShouldNotBe(AgentPhase.ClimbApproach);
        a.IsChasing.ShouldBeFalse();

        // mid-approach, ChaseAllowed false
        var (b, _) = Setup(Narrow(), 150, 452);
        b.SetCursor(0, Above(30, 200));
        Force(b, ChasePlan);
        for (var i = 0; i < 20; i++) b.Tick(Dt);
        b.SetCursor(0, new CursorTarget(30, false, 200, true));
        b.Tick(Dt);
        b.IsChasing.ShouldBeFalse();

        // mid-cling, null target detaches
        var (c, cs) = Setup(Narrow(), 150, 452);
        c.SetCursor(0, Above(30, 100));
        Force(c, ChasePlan);
        RunUntil(c, () => c.Phase == AgentPhase.Clinging, 9);
        c.SetCursor(0, null);
        c.Tick(Dt);
        c.Phase.ShouldBe(AgentPhase.Falling);
        c.IsChasing.ShouldBeFalse();

        // Above false but alive keeps the route and the remembered Y
        var (d, ds) = Setup(Narrow(), 150, 452);
        d.SetCursor(0, Above(30, 200));
        Force(d, ChasePlan);
        RunUntil(d, () => d.Phase == AgentPhase.Clinging, 9);
        d.SetCursor(0, new CursorTarget(30, true));
        RunUntil(d, () => d.Phase != AgentPhase.Clinging || ds.FeetY - 32 <= 200, 10);
        d.IsClimbChase.ShouldBeTrue();
        d.Phase.ShouldBe(AgentPhase.Clinging);
        (ds.FeetY - 32).ShouldBeLessThanOrEqualTo(201);
    }

    private sealed record LoopResult(double MinFeet, int HoldTicks, bool ReachedMid, bool DeliveredBelowStrict, bool Landed);

    private static LoopResult ClimbLoop(bool climbChasingHysteresis)
    {
        const int cursorX = 20, cursorY = 200;
        var (a, s) = Setup(Narrow(), 150, 452);
        var follow = new CursorFollow();
        // start: the first decision comes from the real follow with the pet at the floor
        var d0 = follow.Evaluate(new CursorInputs(new PxPoint(cursorX, cursorY), s.Cx, s.FeetY, 0, 0, 64, 1.0, false, AllowAbove: true), TimeSpan.Zero);
        d0.ChaseAbove.ShouldBeTrue();
        a.SetCursor(d0.LookDirection, Above(cursorX, cursorY));
        Force(a, ChasePlan);

        var minFeet = s.FeetY;
        var holdTicks = 0;
        var delivered = false;
        var wasChasing = false;
        var prevFeet = s.FeetY;
        for (var i = 0; i < (int)(16 / Dt); i++)
        {
            var now = a.Now;
            var d = follow.Evaluate(new CursorInputs(new PxPoint(cursorX, cursorY), s.Cx, s.FeetY, 0, 0, 64, 1.0, false,
                AllowAbove: true, Chasing: a.IsChasing, ClimbChasing: climbChasingHysteresis && a.IsClimbChase), now);
            CursorTarget? t = d.ChaseAbove ? Above(cursorX, cursorY) : d.ChaseAllowed ? new CursorTarget(cursorX, true) : null;
            a.SetCursor(d.LookDirection, t);
            if (s.FeetY < 452 - 156 && t is { Above: true } && a.IsClimbChase) delivered = true;
            a.Tick(Dt);
            if (a.IsChasing && !wasChasing) follow.NoteChaseStarted(a.Now);
            wasChasing = a.IsChasing;
            minFeet = Math.Min(minFeet, s.FeetY);
            if (a.Phase == AgentPhase.Clinging && Math.Abs(s.FeetY - prevFeet) < 1e-9 && s.FeetY - 32 <= 201) holdTicks++;
            prevFeet = s.FeetY;
            if (!a.IsChasing && s.State == MotionState.Grounded && a.Now.TotalSeconds > 2) break;
        }
        return new LoopResult(minFeet, holdTicks, minFeet - 32 <= 201, delivered, s.State == MotionState.Grounded);
    }

    [Fact]
    public void Real_cursor_follow_keeps_the_climb_alive_to_mid_height_then_holds_then_lands()
    {
        var r = ClimbLoop(true);
        r.DeliveredBelowStrict.ShouldBeTrue();
        r.ReachedMid.ShouldBeTrue();
        r.HoldTicks.ShouldBeGreaterThanOrEqualTo(1);
        r.HoldTicks.ShouldBeLessThanOrEqualTo((int)(PetAgent.ChaseHoldSeconds / Dt) + 2);
        r.Landed.ShouldBeTrue();
    }

    [Fact]
    public void Without_hysteresis_the_target_would_have_dropped_mid_climb()
    {
        var r = ClimbLoop(false);
        r.ReachedMid.ShouldBeFalse();
    }

    [Fact]
    public void Interruptions_clear_a_wall_route()
    {
        foreach (var interrupt in new Action<PetAgent>[] { x => x.Hold(), x => x.SetFrozen(true), x => x.Reset() })
        {
            var (a, _) = Setup(Narrow(), 150, 452);
            a.SetCursor(0, Above(30, 100));
            Force(a, ChasePlan);
            RunUntil(a, () => a.Phase == AgentPhase.Clinging, 9);
            RunUntil(a, () => false, 0.5);
            a.IsClimbChase.ShouldBeTrue();
            interrupt(a);
            a.IsChasing.ShouldBeFalse();
            a.IsClimbChase.ShouldBeFalse();
        }
    }

    [Fact]
    public void Floor_chase_stops_when_the_target_turns_above()
    {
        var (a, _) = Setup(TestLayouts.Wg(new PxRect(0, 0, 3000, 452)), 200, 452);
        a.SetCursor(0, new CursorTarget(2500, true));
        Force(a, c => new BehaviorPlan(Behavior.Chase, c.Chase.Direction, c.Chase.DistanceArt, TimeSpan.FromSeconds(8)));
        for (var i = 0; i < 20; i++) a.Tick(Dt);
        a.IsChasing.ShouldBeTrue();
        a.SetCursor(0, Above(2500, 100));
        a.Tick(Dt);
        a.IsChasing.ShouldBeFalse();
    }
}
