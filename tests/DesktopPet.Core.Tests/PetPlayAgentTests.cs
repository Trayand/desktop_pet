using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>"Pets play together": the agent's play entry points (move, pose, nap) in both movement modes.</summary>
public class PetPlayAgentTests
{
    private const double Dt = 0.016;

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));

    private static (PetAgent Agent, PetSimulation Sim) Setup(double cx = 300, double feet = 1032)
    {
        var (a, s) = PetAgentTests.Make(PetAgentTests.Single(), 1, cx, feet);
        for (var i = 0; i < 4000 && s.State != MotionState.Grounded; i++) a.Tick(Dt);
        s.State.ShouldBe(MotionState.Grounded);
        a.PlanOverride = _ => LongIdle();
        a.Reset();
        return (a, s);
    }

    private static (PetAgent Agent, PetSimulation Sim) Free(double cx, double feet)
    {
        var sim = PhysicsStepTests.Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        sim.Place(cx, feet);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(3)), new Random(4));
        agent.PlanOverride = _ => LongIdle();
        agent.SetMovementMode(MovementMode.FreeRoam);
        sim.Place(cx, feet);
        agent.Reset();
        return (agent, sim);
    }

    private static void Run(PetAgent a, double seconds, Func<bool>? until = null)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            if (until?.Invoke() == true) return;
            a.Tick(Dt);
        }
    }

    [Fact]
    public void A_calm_resting_pet_is_free_to_play()
    {
        var (a, _) = Setup();
        a.CalmForPlay.ShouldBeTrue();
        a.AsleepOutside.ShouldBeFalse();
        a.InPlay.ShouldBeFalse();
    }

    [Fact]
    public void Play_move_runs_along_the_floor_arrives_and_holds_idle_then_chooses_normally()
    {
        var (a, s) = Setup();
        a.PlayMoveTo(700, 1032, run: true).ShouldBeTrue();
        a.PlayMoving.ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.Running);
        a.View.Anim.ShouldBe("run");
        a.View.FacingLeft.ShouldBeFalse();
        Run(a, 10, () => !a.PlayMoving);
        a.PlayMoving.ShouldBeFalse();
        s.Cx.ShouldBeInRange(695, 712);
        a.InPlay.ShouldBeTrue(); // the idle hold
        a.PlayPosing.ShouldBeFalse();
        a.View.Anim.ShouldBe("idle");
        Run(a, PetAgent.PlayHoldSeconds + 0.5);
        a.InPlay.ShouldBeFalse();
    }

    [Fact]
    public void Play_move_retargets_while_running()
    {
        var (a, s) = Setup(500);
        a.PlayMoveTo(900, 1032, run: true).ShouldBeTrue();
        Run(a, 0.3);
        a.PlayMoveTo(200, 1032, run: true).ShouldBeTrue(); // the runner turned: follow it the other way
        a.View.FacingLeft.ShouldBeTrue();
        Run(a, 10, () => !a.PlayMoving);
        s.Cx.ShouldBeInRange(190, 205);
    }

    [Fact]
    public void Play_move_goes_straight_there_on_the_whole_desktop()
    {
        var (a, s) = Free(400, 600);
        a.PlayMoveTo(700, 800, run: false).ShouldBeTrue();
        a.Phase.ShouldBe(AgentPhase.Walking);
        Run(a, 15, () => !a.PlayMoving);
        s.Cx.ShouldBe(700, 3);
        s.FeetY.ShouldBe(800, 3);
        a.InPlay.ShouldBeTrue();
    }

    [Fact]
    public void Play_pose_holds_the_action_facing_the_partner_then_an_idle_hold()
    {
        var (a, _) = Setup();
        a.PlayPose("struggle", TimeSpan.FromSeconds(1.2), -1).ShouldBeTrue();
        a.View.Anim.ShouldBe("struggle");
        a.View.FacingLeft.ShouldBeTrue();
        a.PlayPosing.ShouldBeTrue();
        a.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(1.2, 0.01); // the loop wakes at the pose end
        Run(a, 1.3);
        a.PlayPosing.ShouldBeFalse();
        a.InPlay.ShouldBeTrue();
        a.View.Anim.ShouldBe("idle");
        Run(a, PetAgent.PlayHoldSeconds);
        a.InPlay.ShouldBeFalse();
    }

    [Fact]
    public void Play_pose_rejects_unknown_actions_and_clamps_long_ones()
    {
        var (a, _) = Setup();
        a.PlayPose("dance", TimeSpan.FromSeconds(1), 1).ShouldBeFalse();
        a.PlayPose("happy", TimeSpan.FromSeconds(60), 1).ShouldBeTrue();
        a.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(PetAgent.PlayPoseMaxSeconds, 0.01);
    }

    [Fact]
    public void Play_nap_sleeps_where_it_stands_and_extends_a_sleeping_partner()
    {
        var (a, _) = Setup();
        a.PlayNap(TimeSpan.FromSeconds(60), 1).ShouldBeTrue();
        a.View.Anim.ShouldBe("sleep");
        a.AsleepOutside.ShouldBeTrue();
        a.CalmForPlay.ShouldBeFalse();
        a.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(60, 0.01);
        // Already asleep: a cuddle partner sleeps on for at least as long.
        Run(a, 10);
        a.PlayNap(TimeSpan.FromSeconds(120), -1).ShouldBeTrue();
        a.View.FacingLeft.ShouldBeTrue();
        a.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(120, 0.05);
        a.PlayNap(TimeSpan.FromSeconds(1000), 0).ShouldBeTrue();
        a.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(PetAgent.PlayNapMaxSeconds, 0.05);
    }

    [Fact]
    public void A_house_sleep_or_reading_nap_is_not_asleep_outside()
    {
        var (a, _) = Setup();
        a.NapHere(TimeSpan.FromSeconds(60)).ShouldBeTrue();
        a.AsleepOutside.ShouldBeFalse(); // reading nap belongs to "React to how you work"
        a.PlayPose("happy", TimeSpan.FromSeconds(1), 1).ShouldBeFalse();
        a.PlayMoveTo(800, 1032, false).ShouldBeFalse();
    }

    [Fact]
    public void Picking_the_pet_up_ends_play_and_held_or_frozen_pets_refuse()
    {
        var (a, _) = Setup();
        a.PlayMoveTo(800, 1032, true).ShouldBeTrue();
        a.Hold();
        a.InPlay.ShouldBeFalse();
        a.PlayMoving.ShouldBeFalse();
        a.PlayPose("happy", TimeSpan.FromSeconds(1), 1).ShouldBeFalse();
        a.PlayMoveTo(900, 1032, true).ShouldBeFalse();
        var (b, _) = Setup();
        b.SetFrozen(true);
        b.PlayMoveTo(900, 1032, true).ShouldBeFalse();
        b.PlayNap(TimeSpan.FromSeconds(30), 1).ShouldBeFalse();
    }

    [Fact]
    public void End_play_stops_a_play_move_at_once()
    {
        var (a, s) = Setup();
        a.PlayMoveTo(900, 1032, true).ShouldBeTrue();
        Run(a, 0.2);
        a.EndPlay();
        a.PlayMoving.ShouldBeFalse();
        a.InPlay.ShouldBeFalse();
        a.Phase.ShouldBe(AgentPhase.Resting); // LongIdle: it stops (the run's momentum slides it a little)
        Run(a, 1);
        var x = s.Cx;
        Run(a, 1);
        s.Cx.ShouldBe(x, 1);
        x.ShouldBeLessThan(400);
    }

    [Fact]
    public void A_wall_ends_a_play_move_with_the_hold()
    {
        var (a, s) = Setup(1800);
        a.PlayMoveTo(5000, 1032, true).ShouldBeTrue();
        Run(a, 10, () => !a.PlayMoving);
        a.PlayMoving.ShouldBeFalse();
        s.Cx.ShouldBeLessThan(1920);
        a.InPlay.ShouldBeTrue();
    }
}
