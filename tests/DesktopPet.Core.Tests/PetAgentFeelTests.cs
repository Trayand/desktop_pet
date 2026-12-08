using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PetAgentFeelTests
{
    private const double Dt = 0.016;

    private static BehaviorPlan IdlePlan() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(30));

    private static (PetAgent Agent, PetSimulation Sim) Settled(int seed = 1, double cx = 500)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), seed, cx);
        agent.PlanOverride = _ => IdlePlan();
        agent.Reset();
        return (agent, sim);
    }

    private static void Force(PetAgent agent, BehaviorPlan first)
    {
        var used = false;
        agent.PlanOverride = _ =>
        {
            if (used) return IdlePlan();
            used = true;
            return first;
        };
        agent.Reset();
    }

    private static void Run(PetAgent agent, double seconds)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++) agent.Tick(Dt);
    }

    private static (PetAgent Agent, PetSimulation Sim) Chasing(string? arm)
    {
        var (agent, sim) = Settled(1, 500);
        agent.SetCursor(1, new CursorTarget(800, true));
        Force(agent, new BehaviorPlan(Behavior.Chase, 1, 260, TimeSpan.FromSeconds(8)));
        agent.ArmPounce(arm); // after the chase starts: starting a chase goes through Reset, which disarms
        agent.IsChasing.ShouldBeTrue();
        return (agent, sim);
    }

    private static void RunUntilChaseEnds(PetAgent agent)
    {
        var t = 0.0;
        while (agent.IsChasing && t < 9) { agent.Tick(Dt); t += Dt; }
        agent.IsChasing.ShouldBeFalse();
    }

    // ----- TryPlayClip -----

    [Fact]
    public void TryPlayClip_plays_then_returns_to_selection()
    {
        var (agent, _) = Settled();
        agent.TryPlayClip("fidget_yawn", TimeSpan.FromSeconds(1.5)).ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        agent.View.Anim.ShouldBe("fidget_yawn");
        Run(agent, 1.4);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 0.2);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("idle");
    }

    [Fact]
    public void TryPlayClip_refused_outside_calm_grounded_resting()
    {
        var (held, _) = Settled();
        held.Hold();
        held.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();

        var (frozen, _) = Settled();
        frozen.SetFrozen(true);
        frozen.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();

        var (falling, _) = PetAgentTests.Make(PetAgentTests.Single(), 2, 960, 400);
        falling.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();

        var (napping, _) = Settled();
        napping.BeginNap().ShouldBeTrue();
        napping.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();
        napping.View.Anim.ShouldBe("nap");

        var (walking, _) = Settled();
        Force(walking, new BehaviorPlan(Behavior.Walk, 1, 300, TimeSpan.Zero));
        walking.Phase.ShouldBe(AgentPhase.Walking);
        walking.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();

        var (chasing, _) = Chasing(null);
        chasing.TryPlayClip("fidget_look", TimeSpan.FromSeconds(1)).ShouldBeFalse();
    }

    [Fact]
    public void TryPlayClip_refuses_non_actions_and_clamps_duration()
    {
        var (agent, _) = Settled();
        agent.TryPlayClip("bogus", TimeSpan.FromSeconds(1)).ShouldBeFalse();
        agent.TryPlayClip("", TimeSpan.FromSeconds(1)).ShouldBeFalse();
        agent.TryPlayClip(null!, TimeSpan.FromSeconds(1)).ShouldBeFalse();
        agent.Phase.ShouldBe(AgentPhase.Resting);

        agent.TryPlayClip("fidget_look", TimeSpan.MaxValue).ShouldBeTrue();
        agent.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(3.0, 0.05);
        var (b, _) = Settled();
        b.TryPlayClip("fidget_look", TimeSpan.Zero).ShouldBeTrue();
        b.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(0.1, 0.05);
    }

    // ----- SitFor -----

    [Fact]
    public void SitFor_sits_for_clamped_duration_and_is_gated()
    {
        var (agent, _) = Settled();
        agent.SitFor(TimeSpan.FromSeconds(100)).ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("sit");
        agent.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(15, 0.05);

        var (held, _) = Settled();
        held.Hold();
        held.SitFor(TimeSpan.FromSeconds(5)).ShouldBeFalse();
        var (nap, _) = Settled();
        nap.BeginNap();
        nap.SitFor(TimeSpan.FromSeconds(5)).ShouldBeFalse();
    }

    // ----- FaceToward -----

    [Fact]
    public void FaceToward_changes_facing_once_and_is_gated()
    {
        var (agent, _) = Settled();
        agent.FaceToward(-1).ShouldBeTrue();
        agent.View.FacingLeft.ShouldBeTrue();
        agent.FaceToward(1).ShouldBeTrue();
        agent.View.FacingLeft.ShouldBeFalse();
        agent.FaceToward(1).ShouldBeFalse();
        agent.FaceToward(0).ShouldBeFalse();

        var (nap, _) = Settled();
        nap.BeginNap();
        nap.FaceToward(-1).ShouldBeTrue();

        var (walking, _) = Settled();
        Force(walking, new BehaviorPlan(Behavior.Walk, 1, 300, TimeSpan.Zero));
        walking.FaceToward(-1).ShouldBeFalse();
        var (stunned, _) = Settled();
        stunned.Stun(TimeSpan.FromSeconds(1), "happy");
        stunned.FaceToward(-1).ShouldBeFalse();
    }

    // ----- SetSettled -----

    [Fact]
    public void SetSettled_only_picks_idle_or_sit_and_false_restores()
    {
        var (agent, _) = PetAgentTests.Make(PetAgentTests.Single(), 7, 960);
        agent.SetSettled(true);
        for (var i = 0; i < 200; i++)
        {
            agent.Reset();
            agent.View.Anim.ShouldBeOneOf("idle", "sit");
            agent.Phase.ShouldBe(AgentPhase.Resting);
        }

        agent.SetSettled(false);
        var seen = new HashSet<string>();
        for (var i = 0; i < 400; i++)
        {
            agent.Reset();
            seen.Add(agent.View.Anim);
        }
        seen.Any(a => a is not ("idle" or "sit")).ShouldBeTrue();
    }

    // ----- ArmPounce / TakeChaseArrival -----

    [Fact]
    public void Armed_pounce_stuns_for_one_second_on_stop_short_and_is_consumed()
    {
        var (agent, _) = Chasing("jump");
        RunUntilChaseEnds(agent);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        agent.View.Anim.ShouldBe("jump");
        agent.SaveRequested.ShouldBeTrue();
        agent.TakeChaseArrival().ShouldBeTrue();
        agent.TakeChaseArrival().ShouldBeFalse();
        Run(agent, 0.9);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 0.2);
        agent.Phase.ShouldBe(AgentPhase.Resting);

        // Second chase without re-arming: no pounce.
        agent.SetCursor(1, new CursorTarget(1000, true));
        Force(agent, new BehaviorPlan(Behavior.Chase, 1, 260, TimeSpan.FromSeconds(8)));
        RunUntilChaseEnds(agent);
        agent.Phase.ShouldNotBe(AgentPhase.Stunned);
        agent.TakeChaseArrival().ShouldBeTrue();
    }

    [Fact]
    public void Unarmed_stop_short_ends_as_before_but_reports_arrival()
    {
        var (agent, _) = Chasing(null);
        RunUntilChaseEnds(agent);
        agent.Phase.ShouldNotBe(AgentPhase.Stunned);
        agent.TakeChaseArrival().ShouldBeTrue();
        agent.TakeChaseArrival().ShouldBeFalse();
    }

    [Fact]
    public void Bogus_or_null_arm_disarms()
    {
        var (a, _) = Chasing("bogus");
        RunUntilChaseEnds(a);
        a.Phase.ShouldNotBe(AgentPhase.Stunned);
        var (b, _) = Settled(1, 500);
        b.SetCursor(1, new CursorTarget(800, true));
        Force(b, new BehaviorPlan(Behavior.Chase, 1, 260, TimeSpan.FromSeconds(8)));
        b.ArmPounce("jump");
        b.ArmPounce(null);
        RunUntilChaseEnds(b);
        b.Phase.ShouldNotBe(AgentPhase.Stunned);
    }

    [Fact]
    public void Chase_ending_by_time_limit_or_lost_target_is_not_an_arrival()
    {
        var (lost, _) = Chasing("jump");
        Run(lost, 0.3);
        lost.SetCursor(0, null);
        RunUntilChaseEnds(lost);
        lost.TakeChaseArrival().ShouldBeFalse();
        lost.Phase.ShouldNotBe(AgentPhase.Stunned);

        // Far cursor: the 8 s limit ends it first.
        var (timed, _) = Settled(1, 100);
        timed.SetCursor(1, new CursorTarget(1900, true));
        Force(timed, new BehaviorPlan(Behavior.Chase, 1, 1800, TimeSpan.FromSeconds(1)));
        timed.ArmPounce("jump");
        RunUntilChaseEnds(timed);
        timed.TakeChaseArrival().ShouldBeFalse();
    }

    [Fact]
    public void Reset_and_freeze_clear_a_stale_arrival_and_arm()
    {
        var (a, _) = Chasing(null);
        RunUntilChaseEnds(a);
        a.Reset();
        a.TakeChaseArrival().ShouldBeFalse();

        var (b, _) = Chasing(null);
        RunUntilChaseEnds(b);
        b.SetFrozen(true);
        b.TakeChaseArrival().ShouldBeFalse();

        var (c, _) = Chasing("jump");
        c.Hold();
        c.Release(0, 0, false);
        c.SetCursor(1, new CursorTarget(900, true));
        Run(c, 1);
        Force(c, new BehaviorPlan(Behavior.Chase, 1, 260, TimeSpan.FromSeconds(8)));
        RunUntilChaseEnds(c);
        c.Phase.ShouldNotBe(AgentPhase.Stunned);
    }

    // ----- EndNap -----

    [Fact]
    public void EndNap_uses_the_given_stretch_anim_else_idle()
    {
        var (a, _) = Settled();
        a.BeginNap();
        a.EndNap("fidget_stretch").ShouldBeTrue();
        a.View.Anim.ShouldBe("fidget_stretch");
        Run(a, 1.4);
        a.Phase.ShouldBe(AgentPhase.Stunned);
        Run(a, 0.2);
        a.Phase.ShouldBe(AgentPhase.Resting);

        var (b, _) = Settled();
        b.BeginNap();
        b.EndNap("bogus").ShouldBeTrue();
        b.View.Anim.ShouldBe("idle");

        var (c, _) = Settled();
        c.BeginNap();
        c.EndNap().ShouldBeTrue();
        c.View.Anim.ShouldBe("idle");
    }
}
