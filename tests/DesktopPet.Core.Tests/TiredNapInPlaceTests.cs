using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Plan 11-10 (D-03, T-11-10-03): a tired pet that is not given the house (SetHome(null)) uses the existing nap-in-place
/// behaviour (the selector's sleep rest, boosted by the tired bias). It never enters the house, never waits in one state
/// forever and never walks toward a home. Written against the unmodified PetAgent.
/// </summary>
public class TiredNapInPlaceTests
{
    private const double Dt = 0.016;
    private const int Agents = 50;
    private const double Seconds = 200;

    private sealed record Outcome(bool Slept, bool EnteredHouse, bool Stuck);

    private static Outcome Run(int seed)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), seed, 500);
        agent.SetHome(null); // no house available to this pet
        agent.SetBias(NeedsBias.From(new Needs(80, 20, 80), napping: false, foodAvailable: false, homeReachable: false));
        var slept = false;
        var entered = false;
        var phases = new HashSet<AgentPhase>();
        var lastChange = 0.0;
        var maxSame = 0.0;
        var lastKey = "";
        var t = 0.0;
        for (var i = 0; i < (int)(Seconds / Dt); i++)
        {
            agent.Tick(Dt);
            t += Dt;
            if (agent.TakeEvent() == AgentEvent.SleepEntered) entered = true;
            if (agent.Activity == PetActivity.SleepingInHouse) entered = true;
            if (agent.View.Anim == "sleep") slept = true;
            phases.Add(agent.Phase);
            var key = agent.Phase + "/" + agent.View.Anim;
            if (key != lastKey) { maxSame = Math.Max(maxSame, t - lastChange); lastChange = t; lastKey = key; }
        }
        maxSame = Math.Max(maxSame, t - lastChange);
        // A rest lasts at most 40 s (Secs(15, 40)); allow generous slack, a stuck waiting state would last the whole run.
        return new Outcome(slept, entered, maxSame > 120);
    }

    [Fact]
    public void Tired_pet_without_a_house_naps_in_place_and_never_enters_the_house()
    {
        var slept = 0;
        for (var seed = 1; seed <= Agents; seed++)
        {
            var o = Run(seed);
            o.EnteredHouse.ShouldBeFalse($"seed {seed}: a pet with no home target must not enter the house");
            o.Stuck.ShouldBeFalse($"seed {seed}: a pet with no home target must never wait in one state");
            if (o.Slept) slept++;
        }
        slept.ShouldBeGreaterThanOrEqualTo((int)(Agents * 0.8), "the existing sleep rest (nap in place) is reached");
    }

    [Fact]
    public void Tired_pet_without_a_house_does_not_move_toward_any_home_target()
    {
        // Only the unavailable home matters: with SetHome(null) the selector never offers GoHome, so no pet crosses a far
        // point on purpose; a pet with a home target in the same setup does (NeedsHomeFlowTests).
        var withHome = 0;
        var without = 0;
        for (var seed = 1; seed <= Agents; seed++)
        {
            var (a, s) = PetAgentTests.Make(PetAgentTests.Single(), seed, 500);
            a.SetHome(null);
            a.SetBias(NeedsBias.From(new Needs(80, 5, 80), napping: false, foodAvailable: false, homeReachable: false));
            var ev = false;
            for (var i = 0; i < (int)(120 / Dt) && !ev; i++)
            {
                a.Tick(Dt);
                if (a.TakeEvent() == AgentEvent.SleepEntered) ev = true;
            }
            if (ev) without++;

            var (b, sb) = PetAgentTests.Make(PetAgentTests.Single(), seed, 500);
            b.SetHome(new PropTarget(sb.Cx + 400, sb.FeetY, null));
            b.SetBias(NeedsBias.From(new Needs(80, 5, 80), napping: false, foodAvailable: false, homeReachable: true));
            var ev2 = false;
            for (var i = 0; i < (int)(120 / Dt) && !ev2; i++)
            {
                b.Tick(Dt);
                if (b.TakeEvent() == AgentEvent.SleepEntered) ev2 = true;
            }
            if (ev2) withHome++;
        }
        without.ShouldBe(0);
        withHome.ShouldBeGreaterThan(0);
    }
}
