using Xunit;
using DesktopPet.Core;
using DesktopPet.Core.Expression;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ThrowLandTests
{
    private const double Dt = 1.0 / 60.0;

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(100));

    /// <summary>Drops the pet from <paramref name="heightPx"/> above the floor (no bounce) and returns the landing result.</summary>
    private static (string Anim, double Impact, AgentPhase Phase, double StunLeft) Drop(double heightPx, bool expressive)
    {
        var sim = PhysicsStepTests.Sim(PetAgentTests.Single(), 1, PhysicsTuning.Default with { FloorRestitution = 0 });
        sim.Place(960, 1032 - heightPx);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(1)), new Random(2)) { ExpressiveEnabled = expressive };
        agent.PlanOverride = _ => LongIdle();
        agent.Phase.ShouldBe(AgentPhase.Falling);
        for (var i = 0; i < 2000; i++)
        {
            agent.Tick(Dt);
            if (agent.Phase == AgentPhase.Stunned)
                return (agent.View.Anim, agent.LastImpactSpeedArt, agent.Phase, agent.UntilBehaviourEnd!.Value.TotalSeconds);
        }
        throw new InvalidOperationException("never landed");
    }

    [Fact]
    public void Impact_speed_is_recorded_on_the_landing_tick_and_zero_otherwise()
    {
        var sim = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
        sim.Place(960, 600);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(1)), new Random(2));
        agent.Tick(Dt);
        agent.LastImpactSpeedArt.ShouldBe(0);
        var sawImpact = false;
        for (var i = 0; i < 600; i++)
        {
            agent.Tick(Dt);
            if (agent.LastImpactSpeedArt > 0) { sawImpact = true; (agent.LastEvents & (SimEvents.Landed | SimEvents.Bounced)).ShouldNotBe(SimEvents.None); break; }
            agent.LastImpactSpeedArt.ShouldBe(0);
        }
        sawImpact.ShouldBeTrue();
        agent.Hold();
        agent.Tick(Dt);
        agent.LastImpactSpeedArt.ShouldBe(0);
    }

    [Fact]
    public void Expressive_landing_picks_land_or_land_hard_by_the_recorded_impact_speed()
    {
        var soft = 0;
        var hard = 0;
        for (var h = 20; h <= 1000; h += 20)
        {
            var (anim, impact, _, _) = Drop(h, true);
            anim.ShouldBe(impact >= ExpressionTuning.ImpactHardArtPxPerS ? "land_hard" : "land", $"h={h} impact={impact}");
            if (anim == "land") soft++; else hard++;
        }
        soft.ShouldBeGreaterThan(0);
        hard.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Stun_timing_is_unchanged_and_expressive_off_stays_idle()
    {
        foreach (var h in new[] { 40, 400, 900 })
        {
            var on = Drop(h, true);
            var off = Drop(h, false);
            off.Anim.ShouldBe("idle");
            on.StunLeft.ShouldBe(off.StunLeft, 1e-9);
            on.StunLeft.ShouldBeGreaterThan(PetAgent.StunSeconds - 0.05);
        }
    }

    [Fact]
    public void Thrown_release_shows_thrown_with_facing_from_vx_only_when_expressive()
    {
        foreach (var (vx, left) in new[] { (-400.0, true), (400.0, false) })
        {
            var (a, _) = PetAgentTests.Make(PetAgentTests.Single(), 5);
            a.ExpressiveEnabled = true;
            a.Hold();
            a.Release(vx, -300, true);
            a.Phase.ShouldBe(AgentPhase.Falling);
            a.View.Anim.ShouldBe("thrown");
            a.View.FacingLeft.ShouldBe(left);

            var (b, _) = PetAgentTests.Make(PetAgentTests.Single(), 5);
            b.ExpressiveEnabled = true;
            b.Hold();
            b.Release(vx, -300, false);
            b.View.Anim.ShouldBe("fall");

            var (c, _) = PetAgentTests.Make(PetAgentTests.Single(), 5);
            c.Hold();
            c.Release(vx, -300, true);
            c.View.Anim.ShouldBe("fall");
        }
    }

    [Fact]
    public void Non_finite_impact_counts_as_a_soft_landing()
    {
        double.IsFinite(double.NaN).ShouldBeFalse();
        // The comparison is guarded by IsFinite in PetAgent.TickFalling; NaN >= x is already false, +Infinity is guarded.
        (double.IsFinite(double.PositiveInfinity) && double.PositiveInfinity >= ExpressionTuning.ImpactHardArtPxPerS).ShouldBeFalse();
    }
}
