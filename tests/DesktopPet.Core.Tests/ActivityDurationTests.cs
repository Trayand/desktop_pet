using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Core.Tests;

public class ActivityDurationTests
{
    private static SelectionContext Ctx(double scale) => new(1000, 1000, 0, 0, true, null, DurationScale: scale);

    [Fact]
    public void Agent_duration_scale_flows_and_clamps()
    {
        var sim = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
        sim.Place(500, 1032);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(3)), new Random(4), restOnly: true);
        Assert.Equal(1.0, agent.BuildContext().DurationScale);
        agent.SetDurationScale(0.6);
        Assert.Equal(0.6, agent.BuildContext().DurationScale);
        agent.SetDurationScale(double.NaN);
        agent.SetDurationScale(0);
        agent.SetDurationScale(double.PositiveInfinity);
        Assert.Equal(0.6, agent.BuildContext().DurationScale);
        agent.SetDurationScale(100);
        Assert.Equal(4.0, agent.BuildContext().DurationScale);
        agent.SetDurationScale(0.01);
        Assert.Equal(0.25, agent.BuildContext().DurationScale);
    }

    [Fact]
    public void Idle_and_Sit_scale_exactly()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var baseline = new BehaviorSelector(new Random(seed)).Next(Ctx(1.0));
            foreach (var s in new[] { 1.5, 0.6 })
            {
                var scaled = new BehaviorSelector(new Random(seed)).Next(Ctx(s));
                Assert.Equal(baseline.Kind, scaled.Kind);
                if (baseline.Kind is Behavior.Idle or Behavior.Sit)
                    Assert.Equal(baseline.Duration.TotalSeconds * s, scaled.Duration.TotalSeconds, 4);
                else
                    Assert.Equal(baseline.Duration, scaled.Duration);
            }
        }
    }

    [Fact]
    public void Idle_and_Sit_both_observed()
    {
        var kinds = new HashSet<Behavior>();
        for (var seed = 0; seed < 200; seed++) kinds.Add(new BehaviorSelector(new Random(seed)).Next(Ctx(1.0)).Kind);
        Assert.Contains(Behavior.Idle, kinds);
        Assert.Contains(Behavior.Sit, kinds);
    }

    [Fact]
    public void Default_context_scale_is_one() =>
        Assert.Equal(1.0, new SelectionContext(1, 1, 0, 0, true, null).DurationScale);
}
