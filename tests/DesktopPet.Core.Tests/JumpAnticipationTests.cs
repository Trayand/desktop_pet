using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class JumpAnticipationTests
{
    private const double Dt = 0.016;

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(100));

    private static (PetAgent Agent, PetSimulation Sim) CrouchingAgent(bool expressive = true)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 3);
        agent.ExpressiveEnabled = expressive;
        var first = true;
        agent.PlanOverride = _ =>
        {
            if (!first) return LongIdle();
            first = false;
            return new BehaviorPlan(Behavior.Jump, 1, 0, TimeSpan.FromSeconds(1));
        };
        agent.Reset();
        return (agent, sim);
    }

    [Fact]
    public void PreJumpSeconds_is_short()
    {
        PetAgent.PreJumpSeconds.ShouldBeLessThanOrEqualTo(0.15);
        PetAgent.PreJumpSeconds.ShouldBe(0.12);
    }

    [Fact]
    public void Expressive_off_jumps_immediately()
    {
        var (agent, sim) = CrouchingAgent(false);
        agent.Phase.ShouldBe(AgentPhase.Jumping);
        agent.View.Anim.ShouldBe("jump");
        sim.Vy.ShouldBeLessThan(0);
    }

    [Fact]
    public void Expressive_on_crouches_then_applies_the_impulse_when_the_timer_ends()
    {
        var (agent, sim) = CrouchingAgent();
        agent.Phase.ShouldBe(AgentPhase.Crouching);
        agent.View.Anim.ShouldBe("jump_ant");
        agent.View.Moving.ShouldBeFalse();
        agent.View.FacingLeft.ShouldBeFalse();
        var t0 = agent.Now;
        var ticks = 0;
        while (agent.Phase == AgentPhase.Crouching && ticks < 100)
        {
            sim.Vy.ShouldBe(0);
            agent.Tick(Dt);
            ticks++;
        }
        agent.Phase.ShouldBe(AgentPhase.Jumping);
        agent.View.Anim.ShouldBe("jump");
        sim.Vy.ShouldBeLessThan(0);
        (agent.Now - t0).TotalSeconds.ShouldBe(PetAgent.PreJumpSeconds, Dt + 1e-9);
    }

    [Fact]
    public void Crouching_guards_refuse_reactions_save_moving_and_offers()
    {
        var (agent, sim) = CrouchingAgent();
        agent.Phase.ShouldBe(AgentPhase.Crouching);
        agent.SetFood(new PropTarget(sim.Cx + 100, sim.FeetY, sim.SupportSurfaceId));
        agent.SetCursor(1, new CursorTarget(sim.Cx + 300, true));
        agent.Stun(TimeSpan.FromSeconds(1), "happy").ShouldBeFalse();
        agent.Annoy(TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(1)).ShouldBeFalse();
        agent.BeginNap().ShouldBeFalse();
        agent.SaveRequested.ShouldBeFalse();
        agent.View.Moving.ShouldBeFalse();
        var ctx = agent.BuildContext();
        ctx.Food.Available.ShouldBeFalse();
        ctx.Chase.Available.ShouldBeFalse();
        ctx.ReachDirection.ShouldBe(0);

        var before = agent.UntilBehaviourEnd!.Value;
        before.TotalSeconds.ShouldBeGreaterThan(0);
        before.TotalSeconds.ShouldBeLessThanOrEqualTo(PetAgent.PreJumpSeconds);
        agent.Tick(Dt);
        agent.UntilBehaviourEnd!.Value.ShouldBeLessThan(before);
    }

    [Fact]
    public void Hold_then_cancel_or_release_never_launches_the_pending_jump()
    {
        foreach (var how in new[] { "cancel", "release", "reset", "freeze" })
        {
            var (agent, sim) = CrouchingAgent();
            agent.Phase.ShouldBe(AgentPhase.Crouching);
            agent.Hold();
            switch (how)
            {
                case "cancel": agent.Cancel(); break;
                case "release": agent.Release(0, 0, false); break;
                case "reset": agent.Reset(); break;
                case "freeze": agent.SetFrozen(true); break;
            }
            for (var i = 0; i < 62; i++)
            {
                agent.Tick(Dt);
                agent.Phase.ShouldNotBe(AgentPhase.Jumping, how);
                agent.Phase.ShouldNotBe(AgentPhase.Crouching, how);
                sim.Vy.ShouldBeGreaterThanOrEqualTo(0, how);
            }
        }
    }

    [Fact]
    public void Direct_cancel_reset_and_freeze_while_crouching_drop_the_jump()
    {
        foreach (var how in new[] { "cancel", "reset", "freeze" })
        {
            var (agent, sim) = CrouchingAgent();
            agent.Phase.ShouldBe(AgentPhase.Crouching);
            switch (how)
            {
                case "cancel": agent.Cancel(); break;
                case "reset": agent.Reset(); break;
                case "freeze": agent.SetFrozen(true); break;
            }
            agent.Phase.ShouldNotBe(AgentPhase.Crouching, how);
            for (var i = 0; i < 62; i++)
            {
                agent.Tick(Dt);
                agent.Phase.ShouldNotBe(AgentPhase.Jumping, how);
                sim.Vy.ShouldBe(0, how);
            }
        }
    }

    [Fact]
    public void Surface_lost_during_crouch_falls_back_without_throwing()
    {
        var (agent, sim) = CrouchingAgent();
        agent.Phase.ShouldBe(AgentPhase.Crouching);
        sim.SetWorld(TestLayouts.Wg(new PxRect(0, 0, 1920, 400)));
        for (var i = 0; i < 20; i++) agent.Tick(Dt);
        agent.Phase.ShouldNotBe(AgentPhase.Crouching);
    }

    [Fact]
    public void Reach_hops_stay_immediate_even_when_expressive()
    {
        var world = TestLayouts.Wg(new PxRect(0, 0, 1920, 600)).WithSurfaces([new SurfaceSegment(42, 250, 650, 550)]);
        var (agent, sim) = PetAgentTests.Make(world, 12, 100, 600);
        agent.ExpressiveEnabled = true;
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        for (var i = 0; i < 400; i++) agent.Tick(Dt);
        agent.SetFood(new PropTarget(500, 550, 42));
        var step = 0;
        agent.PlanOverride = c => step++ switch
        {
            0 => new BehaviorPlan(Behavior.Eat, c.Food.Direction, c.Food.DistanceArt, TimeSpan.FromSeconds(6), c.Food.ViaReach),
            _ when c.Food.Available && !c.Food.ViaReach && step < 6
                => new BehaviorPlan(Behavior.Eat, c.Food.Direction, c.Food.DistanceArt, TimeSpan.FromSeconds(6)),
            _ => LongIdle(),
        };
        agent.Reset();
        var ate = false;
        for (var i = 0; i < 3000 && !ate; i++)
        {
            agent.Tick(Dt);
            agent.Phase.ShouldNotBe(AgentPhase.Crouching);
            if (agent.Activity == PetActivity.Eating) ate = true;
        }
        ate.ShouldBeTrue();
        sim.SupportSurfaceId.ShouldBe(42L);
    }

    [Fact]
    public void AgentPhase_set_is_closed_and_new_phases_are_appended()
    {
        var values = Enum.GetValues<AgentPhase>();
        values.Length.ShouldBe(14); // ADR 0023 appended FlyUp and GlideDown, ADR 0029 WindowClimb
        ((int)AgentPhase.Crouching).ShouldBe(10);
        values[^1].ShouldBe(AgentPhase.WindowClimb);
        ((int)AgentPhase.Frozen).ShouldBe(9);
    }
}
