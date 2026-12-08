using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PetAgentReactionTests
{
    private const double Dt = 0.016;

    private static BehaviorPlan IdlePlan() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(30));

    /// <summary>Grounded agent resting on the idle frame; later StartNext calls keep returning long idles.</summary>
    private static (PetAgent Agent, PetSimulation Sim) Settled(int seed = 1, double cx = 500)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), seed, cx);
        agent.PlanOverride = _ => IdlePlan();
        agent.Reset();
        return (agent, sim);
    }

    /// <summary>First StartNext returns <paramref name="first"/>, every later one a long idle.</summary>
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

    // ----- Stun / Annoy -----

    [Fact]
    public void Stun_sets_happy_phase_and_ends_after_duration()
    {
        var (agent, _) = Settled();
        agent.Stun(TimeSpan.FromSeconds(0.8), "happy").ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        agent.View.Anim.ShouldBe("happy");
        Run(agent, 0.7);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 0.2);
        agent.Phase.ShouldNotBe(AgentPhase.Stunned);
    }

    [Fact]
    public void Stun_and_Annoy_refused_while_held_frozen_falling_or_jumping()
    {
        var (held, _) = Settled();
        held.Hold();
        held.Stun(TimeSpan.FromSeconds(1), "happy").ShouldBeFalse();
        held.Annoy(TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(2)).ShouldBeFalse();
        held.Phase.ShouldBe(AgentPhase.Held);

        var (frozen, _) = Settled();
        frozen.SetFrozen(true);
        frozen.Stun(TimeSpan.FromSeconds(1), "happy").ShouldBeFalse();
        frozen.Annoy(TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(2)).ShouldBeFalse();
        frozen.Phase.ShouldBe(AgentPhase.Frozen);

        var (falling, _) = PetAgentTests.Make(PetAgentTests.Single(), 2, 960, 400);
        falling.Phase.ShouldBe(AgentPhase.Falling);
        falling.Stun(TimeSpan.FromSeconds(1), "happy").ShouldBeFalse();
        falling.Annoy(TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(2)).ShouldBeFalse();
        falling.Phase.ShouldBe(AgentPhase.Falling);

        var (jumping, _) = Settled(3);
        Force(jumping, new BehaviorPlan(Behavior.Jump, 1, 0, TimeSpan.Zero));
        if (jumping.Phase == AgentPhase.Jumping)
        {
            jumping.Stun(TimeSpan.FromSeconds(1), "happy").ShouldBeFalse();
            jumping.Phase.ShouldBe(AgentPhase.Jumping);
        }
    }

    [Fact]
    public void Annoy_shakes_then_runs_away_for_at_most_two_seconds()
    {
        var (agent, sim) = Settled();
        var startX = sim.Cx;
        agent.Annoy(TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(2)).ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        agent.View.Anim.ShouldBe("annoyed");
        Run(agent, 0.9);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        sim.Cx.ShouldBe(startX);

        var runTicks = 0;
        for (var i = 0; i < 400; i++)
        {
            agent.Tick(Dt);
            if (agent.Phase == AgentPhase.Running)
            {
                runTicks++;
                agent.View.Anim.ShouldBe("run");
                agent.View.FacingLeft.ShouldBeFalse();
            }
        }
        runTicks.ShouldBeGreaterThan(10);
        (runTicks * Dt).ShouldBeLessThanOrEqualTo(2.05);
        sim.Cx.ShouldBeGreaterThan(startX + 50);
        agent.Phase.ShouldBe(AgentPhase.Resting);
    }

    [Fact]
    public void Stun_twice_second_call_wins()
    {
        var (agent, _) = Settled();
        agent.Stun(TimeSpan.FromSeconds(0.5), "happy").ShouldBeTrue();
        Run(agent, 0.3);
        agent.Stun(TimeSpan.FromSeconds(1.0), "happy").ShouldBeTrue();
        Run(agent, 0.6);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 0.6);
        agent.Phase.ShouldNotBe(AgentPhase.Stunned);
    }

    // ----- Look / Chase -----

    [Fact]
    public void Look_faces_the_cursor_and_rests_on_idle()
    {
        var (agent, _) = Settled();
        agent.SetCursor(-1, null);
        Force(agent, new BehaviorPlan(Behavior.Look, -1, 0, TimeSpan.FromSeconds(2)));
        agent.View.FacingLeft.ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("idle");
        agent.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBe(2, 0.05);
    }

    [Fact]
    public void Chase_walks_toward_cursor_and_stops_within_forty_art_px()
    {
        var (agent, sim) = Settled(1, 500);
        agent.SetCursor(1, new CursorTarget(800, true));
        Force(agent, new BehaviorPlan(Behavior.Chase, 1, 260, TimeSpan.FromSeconds(8)));
        agent.Phase.ShouldBe(AgentPhase.Walking);
        agent.IsChasing.ShouldBeTrue();
        var t = 0.0;
        while (agent.IsChasing && t < 9) { agent.Tick(Dt); t += Dt; }
        agent.IsChasing.ShouldBeFalse();
        t.ShouldBeLessThan(8.1);
        (800 - sim.Cx).ShouldBeLessThanOrEqualTo(40 * sim.Scale + 3);
        (800 - sim.Cx).ShouldBeGreaterThan(20);
    }

    [Fact]
    public void Chase_never_exceeds_eight_seconds()
    {
        var (agent, sim) = Settled(1, 100);
        agent.SetCursor(1, new CursorTarget(1800, true));
        Force(agent, new BehaviorPlan(Behavior.Chase, 1, 1660, TimeSpan.FromSeconds(8)));
        var t = 0.0;
        while (agent.IsChasing && t < 12) { agent.Tick(Dt); t += Dt; }
        agent.IsChasing.ShouldBeFalse();
        t.ShouldBeLessThanOrEqualTo(8.05);
        (1800 - sim.Cx).ShouldBeGreaterThan(40);
    }

    [Fact]
    public void Chase_ends_when_cursor_target_is_lost()
    {
        var (agent, _) = Settled(1, 500);
        agent.SetCursor(1, new CursorTarget(1200, true));
        Force(agent, new BehaviorPlan(Behavior.Chase, 1, 660, TimeSpan.FromSeconds(8)));
        Run(agent, 1);
        agent.IsChasing.ShouldBeTrue();
        agent.SetCursor(0, null);
        agent.Tick(Dt);
        agent.IsChasing.ShouldBeFalse();
        agent.Phase.ShouldNotBe(AgentPhase.Walking);
    }

    [Fact]
    public void Chase_retargets_when_cursor_moves_to_the_other_side()
    {
        var (agent, sim) = Settled(1, 800);
        agent.SetCursor(1, new CursorTarget(1400, true));
        Force(agent, new BehaviorPlan(Behavior.Chase, 1, 560, TimeSpan.FromSeconds(8)));
        Run(agent, 1);
        var before = sim.Cx;
        agent.View.FacingLeft.ShouldBeFalse();
        agent.SetCursor(-1, new CursorTarget(100, true));
        Run(agent, 1);
        agent.View.FacingLeft.ShouldBeTrue();
        sim.Cx.ShouldBeLessThan(before);
    }

    [Fact]
    public void BuildContext_carries_bias_chase_hint_and_look_direction()
    {
        var (agent, sim) = Settled(1, 500);
        var bias = NeedsBias.Neutral;
        agent.SetBias(bias);
        agent.SetCursor(1, new CursorTarget(800, true));
        var ctx = agent.BuildContext();
        ctx.Bias.ShouldBe(bias);
        ctx.LookDirection.ShouldBe(1);
        ctx.Chase.Available.ShouldBeTrue();
        ctx.Chase.Direction.ShouldBe(1);
        ctx.Chase.DistanceArt.ShouldBe((800 - sim.Cx) / sim.Scale - CursorFollow.StopShortArt, 0.01);

        agent.SetCursor(1, new CursorTarget(800, false));
        agent.BuildContext().Chase.Available.ShouldBeFalse();
        agent.SetCursor(1, new CursorTarget(double.NaN, true));
        agent.BuildContext().Chase.Available.ShouldBeFalse();
    }

    // ----- Nap -----

    [Fact]
    public void Nap_has_no_timer_and_survives_ten_minutes()
    {
        var (agent, _) = Settled();
        agent.BeginNap().ShouldBeTrue();
        agent.Activity.ShouldBe(PetActivity.Napping);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("nap");
        agent.UntilBehaviourEnd.ShouldBeNull();
        for (var i = 0; i < (int)(600 / Dt); i++) agent.Tick(Dt);
        agent.Activity.ShouldBe(PetActivity.Napping);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("nap");
        agent.UntilBehaviourEnd.ShouldBeNull();
    }

    [Fact]
    public void EndNap_stretches_for_one_and_a_half_seconds_then_selects()
    {
        var (agent, _) = Settled();
        agent.BeginNap();
        Run(agent, 5);
        agent.EndNap().ShouldBeTrue();
        agent.Activity.ShouldBe(PetActivity.None);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        agent.View.Anim.ShouldBe("idle");
        Run(agent, 1.4);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 0.2);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.EndNap().ShouldBeFalse();
    }

    // ----- between-behaviour guarantees -----

    [Fact]
    public void RestOnly_ignores_look_chase_and_bias_hints()
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var sim = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
            sim.Place(500, 1032);
            var agent = new PetAgent(sim, new BehaviorSelector(new Random(seed)), new Random(seed + 7), restOnly: true);
            agent.SetBias(NeedsBias.Neutral);
            agent.SetCursor(1, new CursorTarget(900, true));
            var kinds = new HashSet<string>();
            for (var i = 0; i < 500; i++)
            {
                agent.Reset();
                kinds.Add(agent.View.Anim);
                agent.Phase.ShouldBe(AgentPhase.Resting);
            }
            kinds.ShouldBeSubsetOf(new[] { "idle", "sit", "sleep" });
        }
    }

    [Fact]
    public void Hold_during_chase_cancels_it_and_release_does_not_resume()
    {
        var (agent, _) = Settled(1, 500);
        agent.SetCursor(1, new CursorTarget(1200, true));
        Force(agent, new BehaviorPlan(Behavior.Chase, 1, 660, TimeSpan.FromSeconds(8)));
        Run(agent, 0.5);
        agent.IsChasing.ShouldBeTrue();
        agent.Hold();
        agent.Phase.ShouldBe(AgentPhase.Held);
        agent.IsChasing.ShouldBeFalse();
        agent.Release(0, 0, false);
        Run(agent, 1);
        agent.IsChasing.ShouldBeFalse();
    }

    [Fact]
    public void Hold_during_nap_clears_activity_and_pet_falls_normally()
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.PlanOverride = _ => IdlePlan();
        agent.Reset();
        agent.BeginNap();
        agent.Hold();
        agent.Activity.ShouldBe(PetActivity.None);
        agent.Phase.ShouldBe(AgentPhase.Held);
        sim.Place(500, 600);
        agent.Release(0, 0, false);
        agent.Phase.ShouldBe(AgentPhase.Falling);
        for (var i = 0; i < 4000 && sim.State != MotionState.Grounded; i++) agent.Tick(Dt);
        sim.State.ShouldBe(MotionState.Grounded);
        agent.Activity.ShouldBe(PetActivity.None);
    }

    [Fact]
    public void Hold_during_annoy_shake_or_run_never_moves_a_held_agent()
    {
        foreach (var holdAt in new[] { 0.5, 1.6 })
        {
            var (agent, sim) = Settled();
            agent.Annoy(TimeSpan.FromSeconds(1), 1, TimeSpan.FromSeconds(2)).ShouldBeTrue();
            Run(agent, holdAt);
            agent.Hold();
            agent.Phase.ShouldBe(AgentPhase.Held);
            var x = sim.Cx;
            Run(agent, 3);
            agent.Phase.ShouldBe(AgentPhase.Held);
            sim.Cx.ShouldBe(x);
        }
    }

    [Fact]
    public void Napping_context_offers_no_chase_or_look()
    {
        var (agent, _) = Settled();
        agent.SetCursor(1, new CursorTarget(900, true));
        agent.BeginNap();
        var ctx = agent.BuildContext();
        ctx.Chase.Available.ShouldBeFalse();
        ctx.LookDirection.ShouldBe(0);
    }
}
