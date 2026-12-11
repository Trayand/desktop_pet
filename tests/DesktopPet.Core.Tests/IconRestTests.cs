using DesktopPet.Core.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Whole desktop: now and then a wander ends on a desktop icon and the pet rests on it (read-only, not a prank).</summary>
public class IconRestTests
{
    private const double Dt = 0.016;
    private const int Size = 64;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);

    private static (PetAgent Agent, PetSimulation Sim) Free(double cx = 960, double feet = 600, int seed = 7, WorldGeometry? world = null)
    {
        var sim = PhysicsStepTests.Sim(world ?? TestLayouts.Wg(Area));
        sim.Place(cx, feet);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(seed)), new Random(seed + 1000));
        agent.PlanOverride = _ => LongIdle();
        agent.SetMovementMode(MovementMode.FreeRoam);
        sim.Place(cx, feet);
        agent.Reset();
        return (agent, sim);
    }

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
    private static BehaviorPlan Walk(int dir = 1) => new(Behavior.Walk, dir, 200, TimeSpan.FromSeconds(5));

    private static readonly IconRestSpot[] Spots =
    {
        new("a", 700, 400), new("b", 1200, 300), new("c", 900, 800),
    };

    [Fact]
    public void Spots_sit_on_the_icon_picture_and_skip_hidden_or_ambiguous_icons()
    {
        var snap = DesktopSnapshot.Create(new[]
        {
            new IconSnapshot("h1", 100, 200, true),
            new IconSnapshot("dup", 300, 200, true),
            new IconSnapshot("dup", 400, 200, true),
            new IconSnapshot("bin", 100, 300, false),
        }, spacingX: 76, spacingY: 90, iconSizePx: 48);
        var spots = IconRest.FromSnapshot(snap, 1.0);
        spots.Select(s => s.Key).ShouldBe(new[] { "h1", "bin" });
        spots[0].Cx.ShouldBe(100 + 38);
        spots[0].FeetY.ShouldBe(200 + IconTargetPlanner.IconTopInsetPx + 24);

        IconRest.FromSnapshot(DesktopSnapshot.Create(snap.Icons, iconsHidden: true), 1.0).ShouldBeEmpty();
        IconRest.FromSnapshot(null, 1.0).ShouldBeEmpty();
    }

    [Fact]
    public void Pick_never_chooses_an_icon_off_the_monitor_outside_the_work_area_too_near_or_too_far()
    {
        var left = new PxRect(0, 0, 1920, 1032);
        var right = new PxRect(1920, 0, 3840, 1032);
        var w = TestLayouts.Wg(left, right);
        var spots = new IconRestSpot[]
        {
            new("ok", 700, 500),
            new("otherMonitor", 2200, 500),
            new("overTaskbar", 800, 1060),   // the sprite would reach over the taskbar
            new("offTop", 600, 30),          // the sprite would stick out above the screen
            new("offSide", 10, 500),         // the sprite would stick out at the side
            new("underPet", 965, 600),       // already there
            new("farAway", 1900, 60),        // beyond the visit distance
        };
        var rng = new Random(1);
        for (var i = 0; i < 300; i++)
            IconRest.Pick(spots, w, 960, 600, Size, 1.0, rng)!.Value.Key.ShouldBe("ok");
        IconRest.Pick(Array.Empty<IconRestSpot>(), w, 960, 600, Size, 1.0, rng).ShouldBeNull();
        IconRest.Pick(new[] { new IconRestSpot("x", double.NaN, 500) }, w, 960, 600, Size, 1.0, rng).ShouldBeNull();
    }

    [Fact]
    public void About_the_set_share_of_walks_head_for_an_icon()
    {
        var (agent, _) = Free();
        var asked = 0;
        agent.IconRestSpots = () => { asked++; return Spots; };
        agent.PlanOverride = _ => Walk();
        var icon = 0;
        const int trials = 2000;
        for (var i = 0; i < trials; i++)
        {
            agent.Reset();
            agent.Phase.ShouldBe(AgentPhase.Walking);
            if (agent.IconRestKey is not null) icon++;
        }
        ((double)icon / trials).ShouldBeInRange(IconRest.DefaultChance - 0.04, IconRest.DefaultChance + 0.04);
        asked.ShouldBe(icon); // the layout is only asked for when the roll says "icon"

        agent.IconRestChance = 0;
        for (var i = 0; i < 200; i++) { agent.Reset(); agent.IconRestKey.ShouldBeNull(); }
    }

    [Fact]
    public void Walks_to_the_icon_and_rests_on_it_with_an_ordinary_rest_then_wanders_on()
    {
        var (agent, sim) = Free();
        agent.IconRestSpots = () => new[] { Spots[0] };
        agent.IconRestChance = 1;
        var plans = new Queue<BehaviorPlan>(new[] { Walk(-1), new BehaviorPlan(Behavior.Sit, 0, 0, TimeSpan.FromSeconds(5)) });
        agent.PlanOverride = _ => plans.Count > 0 ? plans.Dequeue() : LongIdle();
        agent.Reset();
        agent.IconRestKey.ShouldBe("a");
        agent.RestingOnIcon.ShouldBeFalse();
        for (var i = 0; i < (int)(20 / Dt) && !agent.RestingOnIcon; i++) agent.Tick(Dt);
        agent.RestingOnIcon.ShouldBeTrue();
        agent.IconRestCount.ShouldBe(1);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("sit");
        sim.Cx.ShouldBe(700, 1e-9);
        sim.FeetY.ShouldBe(400, 1e-9);

        // After the usual rest it chooses again and the claim is gone.
        agent.IconRestChance = 0;
        for (var i = 0; i < (int)(6 / Dt); i++) agent.Tick(Dt);
        agent.RestingOnIcon.ShouldBeFalse();
        agent.IconRestKey.ShouldBeNull();
    }

    [Fact]
    public void Without_icons_in_reach_the_walk_goes_to_a_random_spot()
    {
        var (agent, sim) = Free();
        agent.IconRestSpots = () => Array.Empty<IconRestSpot>();
        agent.IconRestChance = 1;
        agent.PlanOverride = _ => Walk();
        agent.Reset();
        agent.Phase.ShouldBe(AgentPhase.Walking);
        sim.HasFreeGoal.ShouldBeTrue();
        agent.IconRestKey.ShouldBeNull();
    }

    [Fact]
    public void A_run_never_heads_for_an_icon()
    {
        var (agent, _) = Free();
        agent.IconRestSpots = () => Spots;
        agent.IconRestChance = 1;
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Run, 1, 300, TimeSpan.FromSeconds(3));
        for (var i = 0; i < 50; i++) { agent.Reset(); agent.IconRestKey.ShouldBeNull(); }
    }

    [Fact]
    public void Two_pets_never_pick_the_same_icon()
    {
        var all = new[] { Spots[0] };
        var (a1, _) = Free(cx: 900, seed: 1);
        var (a2, s2) = Free(cx: 1000, seed: 2);
        a1.IconRestSpots = () => IconRest.Unclaimed(all, new[] { a2.IconRestKey });
        a2.IconRestSpots = () => IconRest.Unclaimed(all, new[] { a1.IconRestKey });
        a1.IconRestChance = a2.IconRestChance = 1;
        a1.PlanOverride = a2.PlanOverride = _ => Walk(-1);
        a1.Reset();
        a2.Reset();
        a1.IconRestKey.ShouldBe("a");
        a2.IconRestKey.ShouldBeNull();
        s2.HasFreeGoal.ShouldBeTrue(); // the second pet wanders to a random spot instead

        // Once the first pet has rested there and moved on, the icon is free again.
        a1.IconRestChance = 0;
        a1.PlanOverride = _ => LongIdle();
        a1.Reset();
        a1.IconRestKey.ShouldBeNull();
        a2.Reset();
        a2.IconRestKey.ShouldBe("a");
    }

    [Fact]
    public void Taskbar_mode_never_asks_for_icons()
    {
        var (agent, _) = PetAgentTests.Make(TestLayouts.Wg(Area), 5, 960, 1032);
        var asked = 0;
        agent.IconRestSpots = () => { asked++; return Spots; };
        agent.IconRestChance = 1;
        agent.PlanOverride = _ => Walk();
        for (var i = 0; i < 50; i++)
        {
            agent.Reset();
            agent.IconRestKey.ShouldBeNull();
            for (var k = 0; k < 30; k++) agent.Tick(Dt);
        }
        asked.ShouldBe(0);
    }
}
