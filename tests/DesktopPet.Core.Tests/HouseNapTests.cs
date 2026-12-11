using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class HouseNapTests
{
    private const double Dt = 0.016;

    private static int Wishes(bool enabled, out List<TimeSpan> lengths)
    {
        lengths = new List<TimeSpan>();
        var n = 0;
        for (var seed = 1; seed <= 200; seed++)
        {
            var (agent, _) = PetAgentTests.Make(PetAgentTests.Single(), seed, 500);
            agent.HouseNapsEnabled = enabled;
            agent.PlanOverride = _ => new BehaviorPlan(Behavior.Sleep, 0, 0, TimeSpan.FromSeconds(20));
            agent.Reset();
            if (agent.TakeHouseNapWish() is { } w) { n++; lengths.Add(w); }
            agent.TakeHouseNapWish().ShouldBeNull("the wish is taken once");
        }
        return n;
    }

    [Fact]
    public void About_half_of_ordinary_sleeps_wish_for_a_30_to_90_s_house_nap()
    {
        var n = Wishes(true, out var lengths);
        n.ShouldBeInRange(70, 130);
        lengths.ShouldAllBe(l => l >= TimeSpan.FromSeconds(30) && l <= TimeSpan.FromSeconds(90));
    }

    [Fact]
    public void Without_the_opt_in_no_sleep_wishes_for_the_house()
    {
        Wishes(false, out _).ShouldBe(0);
    }

    [Fact]
    public void A_nap_request_walks_to_a_reachable_house_and_keeps_its_length()
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 1, 500);
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Sleep, 0, 0, TimeSpan.FromSeconds(300));
        agent.Reset();
        var home = new PropTarget(sim.Cx + 200, sim.FeetY, null);
        agent.CanReachProp(home).ShouldBeTrue();
        agent.CanReachProp(new PropTarget(sim.Cx + 200, sim.FeetY - 300, null)).ShouldBeFalse();
        agent.SetHome(home);
        agent.RequestHome(TimeSpan.FromSeconds(45), run: false);
        agent.UntilBehaviourEnd!.Value.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(0.25));
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Walking);
        for (var i = 0; i < 2000 && agent.Activity != PetActivity.SleepingInHouse; i++) agent.Tick(Dt);
        agent.Activity.ShouldBe(PetActivity.SleepingInHouse);
        agent.HouseNapLength.ShouldBe(TimeSpan.FromSeconds(45));
    }

    [Theory]
    [InlineData(ActivityLevel.Calm, null, null, false)]
    [InlineData(ActivityLevel.Normal, null, null, true)]
    [InlineData(ActivityLevel.Chaotic, null, 0, true)]
    [InlineData(ActivityLevel.Normal, null, 1, false)]
    [InlineData(ActivityLevel.Normal, 595.0, null, false)]
    [InlineData(ActivityLevel.Normal, 600.0, null, true)]
    public void Policy_skips_calm_respects_the_cooldown_and_the_single_occupant(ActivityLevel level, double? sinceLast, int? occupant, bool allowed)
    {
        var now = TimeSpan.FromHours(1);
        TimeSpan? last = sinceLast is { } s ? now - TimeSpan.FromSeconds(s) : null;
        HouseNapPolicy.Allow(level, now, last, occupant, 0).ShouldBe(allowed);
    }
}
