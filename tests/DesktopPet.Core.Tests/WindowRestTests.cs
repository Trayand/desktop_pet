using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0011: whole desktop, now and then a wander ends on the top edge of an open window and the pet rests standing there.</summary>
public class WindowRestTests
{
    private const double Dt = 0.016;
    private const int Size = 64;
    private const int Body = 48;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);

    // A normal window whose visible top runs from x 500 to 1100 at y 400.
    private static readonly SurfaceSegment Top = new(11, 500, 1100, 400);

    private static WorldGeometry World(params SurfaceSegment[] tops) => TestLayouts.Wg(Area).WithSurfaces(tops);

    private static (PetAgent Agent, PetSimulation Sim) Free(WorldGeometry world, double cx = 960, double feet = 800, int seed = 7)
    {
        var sim = PhysicsStepTests.Sim(world);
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
    private static BehaviorPlan Sit(double s = 5) => new(Behavior.Sit, 0, 0, TimeSpan.FromSeconds(s));

    private static WindowRestSpot? Pick(IReadOnlyList<SurfaceSegment> tops, double cx = 960, double feet = 800,
        IEnumerable<WindowRestSpot>? claims = null, Random? rng = null, WorldGeometry? world = null) =>
        WindowRest.Pick(tops, world ?? TestLayouts.Wg(Area), cx, feet, Size, Body, 1.0, claims, rng ?? new Random(1));

    [Fact]
    public void Pick_puts_the_feet_on_the_top_edge_with_the_whole_body_on_the_window()
    {
        var rng = new Random(3);
        for (var i = 0; i < 300; i++)
        {
            var s = Pick(new[] { Top }, rng: rng)!.Value;
            s.WindowId.ShouldBe(11);
            s.FeetY.ShouldBe(400);
            s.Cx.ShouldBeGreaterThanOrEqualTo(500 + Body / 2.0 + WindowRest.EdgeMarginArt);
            s.Cx.ShouldBeLessThanOrEqualTo(1100 - Body / 2.0 - WindowRest.EdgeMarginArt);
        }
    }

    [Fact]
    public void Pick_skips_small_maximized_off_monitor_far_and_poking_out_tops()
    {
        var left = new PxRect(0, 0, 1920, 1032);
        var right = new PxRect(1920, 0, 3840, 1032);
        var world = TestLayouts.Wg(left, right);
        var tops = new[]
        {
            new SurfaceSegment(1, 800, 860, 500),      // too small (60 px)
            new SurfaceSegment(2, 0, 1920, 0),         // maximized: top at the screen edge
            new SurfaceSegment(3, 300, 700, 30),       // the pet would stick out above the monitor
            new SurfaceSegment(4, 2100, 2700, 500),    // on the other monitor
            new SurfaceSegment(5, 1300, 1700, 500),    // a normal window top in reach
        };
        var rng = new Random(2);
        for (var i = 0; i < 300; i++)
        {
            var s = Pick(tops, 960, 600, rng: rng, world: world);
            if (s is { } v) v.WindowId.ShouldBe(5); // only the normal top in reach qualifies
        }
        Pick(tops.Take(4).ToArray(), 960, 600, rng: rng, world: world).ShouldBeNull();
        Pick(Array.Empty<SurfaceSegment>()).ShouldBeNull();
        Pick(new[] { Top }, double.NaN).ShouldBeNull();
    }

    [Fact]
    public void Pick_never_chooses_a_spot_too_near_or_too_far()
    {
        // The pet stands right on the narrow top: no spot is far enough away to be a walk.
        var near = new SurfaceSegment(1, 900, 1030, 400);
        Pick(new[] { near }, 965, 400).ShouldBeNull();
        // A top more than the visit distance away is not picked.
        var area = new PxRect(0, 0, 3000, 2000);
        Pick(new[] { new SurfaceSegment(2, 2400, 2900, 1900) }, 100, 200, world: TestLayouts.Wg(area)).ShouldBeNull();
    }

    [Fact]
    public void A_minimum_rise_leaves_out_lower_tops_and_changes_nothing_by_default()
    {
        var low = new SurfaceSegment(1, 500, 1100, 780);
        WindowRestSpot? Rise(IReadOnlyList<SurfaceSegment> tops, double min, int seed) =>
            WindowRest.Pick(tops, TestLayouts.Wg(Area), 960, 800, Size, Body, 1.0, null, new Random(seed), min);

        Rise(new[] { low }, 48, 1).ShouldBeNull();
        Rise(new[] { low }, 20, 1).ShouldNotBeNull();
        for (var seed = 0; seed < 100; seed++)
        {
            if (Rise(new[] { low, Top }, 48, seed) is { } high) high.WindowId.ShouldBe(11);
            Rise(new[] { low, Top }, double.NegativeInfinity, seed).ShouldBe(Pick(new[] { low, Top }, rng: new Random(seed)));
        }
        var golden = Pick(new[] { Top })!.Value; // the value from before the filter existed
        golden.Cx.ShouldBe(591.359, 0.001);
    }

    [Fact]
    public void A_flight_skips_covered_maximized_too_high_and_other_monitor_tops()
    {
        var world = TestLayouts.Wg(Area, new PxRect(1920, 0, 3840, 1032));
        var tops = new[]
        {
            new SurfaceSegment(1, 0, 1920, 0),        // maximized
            new SurfaceSegment(2, 600, 900, 40),      // too high
            new SurfaceSegment(3, 2100, 2700, 500),   // other monitor
            new SurfaceSegment(4, 600, 700, 500),     // what is left of a mostly covered window
        };
        var rng = new Random(4);
        for (var i = 0; i < 200; i++)
            WindowRest.Pick(tops, world, 960, 1032, Size, Body, 1.0, null, rng, PetAgent.MinFlyRiseArt).ShouldBeNull();
    }

    [Fact]
    public void Two_pets_never_rest_on_the_same_spot()
    {
        var narrow = new SurfaceSegment(11, 500, 620, 400); // room for one pet only
        var first = Pick(new[] { narrow })!.Value;
        var rng = new Random(9);
        for (var i = 0; i < 200; i++) Pick(new[] { narrow }, claims: new[] { first }, rng: rng).ShouldBeNull();

        // On a wide top a second pet finds its own place, never overlapping the first.
        var claim = new WindowRestSpot(11, 800, 400);
        for (var i = 0; i < 200; i++)
            if (Pick(new[] { Top }, claims: new[] { claim }, rng: rng) is { } s)
                WindowRest.Overlaps(s, claim, Size).ShouldBeFalse();
    }

    [Fact]
    public void StillHolds_only_while_the_same_window_top_carries_the_body()
    {
        var spot = new WindowRestSpot(11, 800, 400);
        WindowRest.StillHolds(new[] { Top }, spot, Body).ShouldBeTrue();
        WindowRest.StillHolds(Array.Empty<SurfaceSegment>(), spot, Body).ShouldBeFalse();               // closed / minimized / hidden
        WindowRest.StillHolds(new[] { Top with { Y = 450 } }, spot, Body).ShouldBeFalse();               // moved down
        WindowRest.StillHolds(new[] { Top with { X0 = 790 } }, spot, Body).ShouldBeFalse();              // covered there
        WindowRest.StillHolds(new[] { Top with { Id = 12 } }, spot, Body).ShouldBeFalse();               // another window
        WindowRest.StillHolds(new[] { new SurfaceSegment(11, 500, 700, 400), new SurfaceSegment(11, 760, 1100, 400) }, spot, Body)
            .ShouldBeTrue();                                                                            // covered elsewhere only
    }

    [Fact]
    public void Walks_to_the_window_top_and_rests_there_with_an_ordinary_rest_then_wanders_on()
    {
        var (agent, sim) = Free(World(Top));
        agent.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
        agent.WindowRestChance = 1;
        var plans = new Queue<BehaviorPlan>(new[] { Walk(-1), Sit() });
        agent.PlanOverride = _ => plans.Count > 0 ? plans.Dequeue() : LongIdle();
        agent.Reset();
        var claim = agent.WindowRestClaim!.Value;
        claim.WindowId.ShouldBe(11);
        agent.RestingOnWindow.ShouldBeFalse();
        for (var i = 0; i < (int)(30 / Dt) && !agent.RestingOnWindow; i++) agent.Tick(Dt);
        agent.RestingOnWindow.ShouldBeTrue();
        agent.WindowRestCount.ShouldBe(1);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        agent.View.Anim.ShouldBe("sit");
        sim.Cx.ShouldBe(claim.Cx, 1e-9);
        sim.FeetY.ShouldBe(400, 1e-9); // feet on the top edge
        sim.State.ShouldBe(MotionState.Grounded);

        agent.WindowRestChance = 0;
        for (var i = 0; i < (int)(6 / Dt); i++) agent.Tick(Dt);
        agent.RestingOnWindow.ShouldBeFalse();
        agent.WindowRestClaim.ShouldBeNull();
    }

    [Fact]
    public void A_window_that_goes_away_ends_the_rest_without_a_fall()
    {
        var (agent, sim) = Free(World(Top));
        agent.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
        agent.WindowRestChance = 1;
        var plans = new Queue<BehaviorPlan>(new[] { Walk(-1), Sit(200) });
        agent.PlanOverride = _ => plans.Count > 0 ? plans.Dequeue() : LongIdle();
        agent.Reset();
        for (var i = 0; i < (int)(30 / Dt) && !agent.RestingOnWindow; i++) agent.Tick(Dt);
        agent.RestingOnWindow.ShouldBeTrue();
        var (x, y) = (sim.Cx, sim.FeetY);

        // Still there after a refresh that changed nothing.
        agent.RevalidateWindowRest();
        agent.RestingOnWindow.ShouldBeTrue();
        agent.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBeGreaterThan(100);

        // The window closes: the refresh ends the rest now (no new timer), the pet stays put, grounded, and chooses again.
        sim.SetWorld(World());
        agent.RevalidateWindowRest();
        agent.RestingOnWindow.ShouldBeFalse();
        agent.UntilBehaviourEnd.ShouldBe(TimeSpan.Zero);
        agent.Tick(Dt);
        sim.State.ShouldBe(MotionState.Grounded);
        sim.Cx.ShouldBe(x, 1e-9);
        sim.FeetY.ShouldBe(y, 1e-9);
        agent.Phase.ShouldBe(AgentPhase.Resting); // the next plan (a long idle here) right where it stands
        agent.WindowRestClaim.ShouldBeNull();
    }

    [Fact]
    public void A_window_that_moves_while_the_pet_walks_there_turns_the_walk_into_a_plain_wander()
    {
        var (agent, sim) = Free(World(Top));
        agent.WindowRestTakenByOthers = () => Array.Empty<WindowRestSpot>();
        agent.WindowRestChance = 1;
        agent.PlanOverride = _ => Walk(-1);
        agent.Reset();
        agent.WindowRestClaim.ShouldNotBeNull();
        sim.SetWorld(World(Top with { Y = 300 }));
        agent.RevalidateWindowRest();
        agent.WindowRestClaim.ShouldBeNull();
        agent.PlanOverride = _ => LongIdle();
        for (var i = 0; i < (int)(30 / Dt); i++) agent.Tick(Dt);
        agent.WindowRestCount.ShouldBe(0);
        agent.RestingOnWindow.ShouldBeFalse();
    }

    [Fact]
    public void Two_agents_never_share_a_spot()
    {
        var narrow = new SurfaceSegment(11, 500, 620, 400);
        var (a1, _) = Free(World(narrow), cx: 900, seed: 1);
        var (a2, s2) = Free(World(narrow), cx: 1000, seed: 2);
        a1.WindowRestTakenByOthers = () => a2.WindowRestClaim is { } c ? new[] { c } : Array.Empty<WindowRestSpot>();
        a2.WindowRestTakenByOthers = () => a1.WindowRestClaim is { } c ? new[] { c } : Array.Empty<WindowRestSpot>();
        a1.WindowRestChance = a2.WindowRestChance = 1;
        a1.PlanOverride = a2.PlanOverride = _ => Walk(-1);
        a1.Reset();
        a2.Reset();
        a1.WindowRestClaim.ShouldNotBeNull();
        a2.WindowRestClaim.ShouldBeNull();
        s2.HasFreeGoal.ShouldBeTrue(); // the second pet wanders to a random spot instead
    }

    [Fact]
    public void About_the_set_share_of_walks_head_for_a_window_and_runs_never_do()
    {
        var (agent, _) = Free(World(Top));
        var asked = 0;
        agent.WindowRestTakenByOthers = () => { asked++; return Array.Empty<WindowRestSpot>(); };
        agent.PlanOverride = _ => Walk();
        var hits = 0;
        const int trials = 2000;
        for (var i = 0; i < trials; i++)
        {
            agent.Reset();
            if (agent.WindowRestClaim is not null) hits++;
        }
        ((double)hits / trials).ShouldBeInRange(WindowRest.DefaultChance - 0.04, WindowRest.DefaultChance + 0.04);
        asked.ShouldBeGreaterThanOrEqualTo(hits);

        agent.WindowRestChance = 1;
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Run, 1, 300, TimeSpan.FromSeconds(3));
        for (var i = 0; i < 50; i++) { agent.Reset(); agent.WindowRestClaim.ShouldBeNull(); }
    }

    [Fact]
    public void Off_by_default_and_never_in_taskbar_mode()
    {
        var (agent, _) = Free(World(Top));
        agent.PlanOverride = _ => Walk();
        for (var i = 0; i < 100; i++) { agent.Reset(); agent.WindowRestClaim.ShouldBeNull(); } // not wired: off

        var (platform, _) = PetAgentTests.Make(World(Top), 5, 960, 1032);
        var asked = 0;
        platform.WindowRestTakenByOthers = () => { asked++; return Array.Empty<WindowRestSpot>(); };
        platform.WindowRestChance = 1;
        platform.PlanOverride = _ => Walk();
        for (var i = 0; i < 50; i++)
        {
            platform.Reset();
            platform.WindowRestClaim.ShouldBeNull();
            for (var k = 0; k < 30; k++) platform.Tick(Dt);
        }
        asked.ShouldBe(0);
    }

    [Fact]
    public void App_wiring_reads_nothing_new_and_adds_no_timer()
    {
        var root = PetSources.FindRepoRoot();
        var wiring = File.ReadAllText(Path.Combine(root, "src", "DesktopPet.App", "PetController.WindowRest.cs"));
        foreach (var banned in new[] { "Enumerate", "Title", "GetWindowText", "Timer", "RequestAfter", "LocalLog", "ScheduleAll", "Win32" })
            wiring.ShouldNotContain(banned, Case.Sensitive);
        var agent = File.ReadAllText(Path.Combine(root, "src", "DesktopPet.Core", "PetAgent.WindowRest.cs"));
        agent.ShouldNotContain("Gravity", Case.Sensitive);
        agent.ShouldNotContain("EnterFalling", Case.Sensitive);

        var controller = PetSources.Controller();
        controller.ShouldContain("foreach (var p in _pets) WireWindowRest(p);");
        var refresh = controller.IndexOf("internal void RefreshPetSurfaces()", StringComparison.Ordinal);
        var setWorld = controller.IndexOf("_sim.SetWorld(_world);", refresh, StringComparison.Ordinal);
        var revalidate = controller.IndexOf("_agent.RevalidateWindowRest();", refresh, StringComparison.Ordinal);
        setWorld.ShouldBeGreaterThan(refresh);
        revalidate.ShouldBeGreaterThan(setWorld);
        controller.ShouldContain("Write(\"INFO\", \"window rest\")");
    }
}
