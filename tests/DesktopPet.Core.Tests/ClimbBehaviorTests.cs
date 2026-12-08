using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ClimbBehaviorTests
{
    private const double Dt = 0.016;

    private static WorldGeometry Narrow() => TestLayouts.Wg(new PxRect(0, 0, 700, 452));

    /// <summary>Runs until the agent is Clinging after a ClimbApproach; null when this seed never climbs.</summary>
    private static (PetAgent Agent, PetSimulation Sim, bool ApproachOk)? RunToCling(int seed)
    {
        var (a, s) = PetAgentTests.Make(Narrow(), seed, 350, 452);
        var approachOk = true;
        var sawApproach = false;
        for (var i = 0; i < (int)(20 * 60 / Dt); i++)
        {
            a.Tick(Dt);
            if (a.Phase == AgentPhase.ClimbApproach)
            {
                sawApproach = true;
                approachOk &= a.View.Anim == "walk" && a.View.Moving;
            }
            if (a.Phase == AgentPhase.Clinging && sawApproach) return (a, s, approachOk);
            if (a.Phase == AgentPhase.Clinging) sawApproach = false;
        }
        return null;
    }

    [Fact]
    public void Approach_then_cling_flush_to_the_wall_facing_it()
    {
        var found = 0;
        for (var seed = 1; seed <= 20; seed++)
        {
            if (RunToCling(seed) is not { } r) continue;
            found++;
            r.ApproachOk.ShouldBeTrue();
            r.Agent.View.Anim.ShouldBe("climb");
            r.Agent.View.Moving.ShouldBeTrue();
            r.Sim.State.ShouldBe(MotionState.Climbing);
            var left = r.Sim.Wall!.Value.Side == WallSide.Left;
            r.Agent.View.FacingLeft.ShouldBe(left);
            r.Sim.Cx.ShouldBe(left ? 24 : 700 - 24);
        }
        found.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Cling_lasts_the_plan_stays_under_the_cap_and_moves_at_sixty()
    {
        var checkedOne = 0;
        for (var seed = 1; seed <= 20; seed++)
        {
            if (RunToCling(seed) is not { } r) continue;
            var (a, s, _) = r;
            var start = a.Now;
            var wall = s.Wall!.Value;
            var capY = wall.FloorY - 0.7 * (wall.FloorY - wall.TopY);
            var prevY = s.FeetY;
            var moved = 0;
            var maxSpeedErr = 0.0;
            while (a.Phase == AgentPhase.Clinging)
            {
                a.Tick(Dt);
                if (a.Phase != AgentPhase.Clinging) break;
                s.FeetY.ShouldBeGreaterThanOrEqualTo(capY - 0.01);
                s.FeetY.ShouldBeLessThanOrEqualTo(wall.FloorY + 0.01);
                var dy = Math.Abs(s.FeetY - prevY);
                // full-step moves only (skip cap/flip transition ticks)
                if (dy > 0.5) { maxSpeedErr = Math.Max(maxSpeedErr, Math.Abs(dy / Dt - 60)); moved++; }
                prevY = s.FeetY;
            }
            var secs = (a.Now - start).TotalSeconds;
            if (s.State == MotionState.Airborne || a.Phase == AgentPhase.Falling)
            {
                secs.ShouldBeInRange(1.9, 6.1);
                checkedOne++;
            }
            moved.ShouldBeGreaterThan(0);
            maxSpeedErr.ShouldBeLessThan(60 * 0.2); // substep quantisation of a 16 ms tick
        }
        checkedOne.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Detach_pushes_outward_then_falls_stuns_and_blocks_sleep()
    {
        var found = false;
        for (var seed = 1; seed <= 20 && !found; seed++)
        {
            if (RunToCling(seed) is not { } r) continue;
            var (a, s, _) = r;
            var side = s.Wall!.Value.Side;
            while (a.Phase == AgentPhase.Clinging) a.Tick(Dt);
            if (a.Phase != AgentPhase.Falling) continue; // floor reached instead
            found = true;
            a.View.Anim.ShouldBe("fall");
            s.Thrown.ShouldBeFalse();
            (side == WallSide.Left ? s.Vx > 0 : s.Vx < 0).ShouldBeTrue();
            Math.Abs(s.Vx).ShouldBe(PetAgent.DetachPushArt, 1.0);
            var guard = 0;
            while (a.Phase == AgentPhase.Falling && guard++ < 5000) a.Tick(Dt);
            a.Phase.ShouldBe(AgentPhase.Stunned);
            var landed = a.Now;
            var sleepEarly = false;
            for (var i = 0; i < 300; i++)
            {
                a.Tick(Dt);
                if (a.Phase == AgentPhase.Resting && a.View.Anim == "sleep" && a.Now - landed < TimeSpan.FromSeconds(5)) sleepEarly = true;
            }
            sleepEarly.ShouldBeFalse();
        }
        found.ShouldBeTrue();
    }

    [Fact]
    public void Reaching_the_floor_while_clinging_ends_without_a_push()
    {
        var found = false;
        for (var seed = 1; seed <= 200 && !found; seed++)
        {
            if (RunToCling(seed) is not { } r) continue;
            var (a, s, _) = r;
            while (a.Phase == AgentPhase.Clinging) a.Tick(Dt);
            if (a.Phase == AgentPhase.Falling) continue;
            found = true;
            s.State.ShouldBe(MotionState.Grounded);
            s.Vx.ShouldBe(0);
            a.Phase.ShouldNotBe(AgentPhase.Stunned);
        }
        found.ShouldBeTrue();
    }

    [Fact]
    public void Thrown_wall_grab_clings_one_to_three_seconds_then_detaches()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var (a, s) = PetAgentTests.Make(PetAgentTests.Single(), seed, 1800, 250);
            a.Release(400, 0, true);
            var guard = 0;
            while (a.Phase == AgentPhase.Falling && guard++ < 2000) a.Tick(Dt);
            a.Phase.ShouldBe(AgentPhase.Clinging);
            a.View.Anim.ShouldBe("climb");
            s.State.ShouldBe(MotionState.Climbing);
            var start = a.Now;
            while (a.Phase == AgentPhase.Clinging) a.Tick(Dt);
            ((a.Now - start).TotalSeconds).ShouldBeInRange(0.9, 3.1);
            a.Phase.ShouldBe(AgentPhase.Falling);
            guard = 0;
            while (a.Phase == AgentPhase.Falling && guard++ < 5000) a.Tick(Dt);
            a.Phase.ShouldBe(AgentPhase.Stunned);
        }
    }

    [Fact]
    public void Slow_throw_bounces_and_never_clings()
    {
        var (a, s) = PetAgentTests.Make(PetAgentTests.Single(), 1, 1800, 250);
        a.Release(250, 0, true);
        for (var i = 0; i < 200; i++)
        {
            a.Tick(Dt);
            if (s.State != MotionState.Airborne) break;
            a.Phase.ShouldBe(AgentPhase.Falling);
        }
        a.Phase.ShouldNotBe(AgentPhase.Clinging);
    }

    [Fact]
    public void Wide_world_centre_offers_no_climbable_wall()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 1080));
        var (a, _) = PetAgentTests.Make(w, 1, 960, 1080);
        var ctx = a.BuildContext();
        ctx.ClimbWallDirection.ShouldBe(0);
        ctx.RoomLeftArt.ShouldBe(600, 2);
        ctx.RoomRightArt.ShouldBe(600, 2);
        ctx.SleepAllowed.ShouldBeTrue();

        var (n, _) = PetAgentTests.Make(Narrow(), 1, 350, 452);
        n.BuildContext().ClimbWallDirection.ShouldNotBe(0);
    }
}
