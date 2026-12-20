using System.Text.Json;
using DesktopPet.Core.Multi;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// "Where your pet walks: Whole desktop" (MovementMode.FreeRoam): settings, the free-roam motion model in PetSimulation and the
/// 2D behaviour in PetAgent. The platformer default is covered by every other test in this project, unchanged.
/// </summary>
public class FreeRoamTests
{
    private const double Dt = 0.016;
    private const int Size = 64;
    private static readonly PxRect Area = new(0, 0, 1920, 1032);

    private static WorldGeometry World() => TestLayouts.Wg(Area);

    [Theory]
    [InlineData(HouseGuest.Owl, true)]
    [InlineData(HouseGuest.Dog, false)]
    public void A_flyer_flies_up_and_glides_down_its_wanders(HouseGuest species, bool flies)
    {
        var sim = PhysicsStepTests.Sim(World());
        sim.Place(900, 500);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(1)), new Random(2));
        agent.SetSpecies(SpeciesTraits.For(species, 12));
        var dir = 1;
        agent.PlanOverride = _ =>
        {
            dir = -dir;
            return new BehaviorPlan(Behavior.Walk, dir, 400, TimeSpan.FromSeconds(5));
        };
        agent.SetMovementMode(MovementMode.FreeRoam);
        var seen = new HashSet<string>();
        (double, double)? last = null;
        for (var i = 0; i < 60000; i++)
        {
            agent.Tick(0.016);
            if (agent.Phase != AgentPhase.Walking || sim.FreeGoal is not { } g || (g.Cx, g.FeetY) == last) continue;
            last = (g.Cx, g.FeetY);
            // The goal was chosen from within a few px of here (one step of the walk).
            var rise = sim.FeetY - g.FeetY;
            var anim = agent.View.Anim;
            if (!flies || Math.Abs(rise) < 60) anim.ShouldBe("walk", $"rise {rise}");
            else if (rise > 68) anim.ShouldBe("fly", $"rise {rise}");
            else if (rise < -68) anim.ShouldBe("glide", $"rise {rise}");
            seen.Add(anim);
        }
        if (flies) seen.ShouldBe(["walk", "fly", "glide"], ignoreOrder: true);
        else seen.ShouldBe(["walk"]);
    }

    private static (PetAgent Agent, PetSimulation Sim) Free(double cx = 960, double feet = 600, int seed = 7,
        Func<SelectionContext, BehaviorPlan>? plan = null, WorldGeometry? world = null)
    {
        var sim = PhysicsStepTests.Sim(world ?? World());
        sim.Place(cx, feet);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(seed)), new Random(seed + 1000));
        agent.PlanOverride = plan ?? (_ => LongIdle());
        agent.SetMovementMode(MovementMode.FreeRoam);
        sim.Place(cx, feet);
        agent.Reset();
        return (agent, sim);
    }

    private static BehaviorPlan LongIdle() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));

    private static void Run(PetAgent agent, double seconds)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++) agent.Tick(Dt);
    }

    private static void ShouldBeInside(PetSimulation sim, PxRect area)
    {
        (sim.Cx - sim.SizePx / 2.0).ShouldBeGreaterThanOrEqualTo(area.Left - 1e-6);
        (sim.Cx + sim.SizePx / 2.0).ShouldBeLessThanOrEqualTo(area.Right + 1e-6);
        (sim.FeetY - sim.SizePx).ShouldBeGreaterThanOrEqualTo(area.Top - 1e-6);
        sim.FeetY.ShouldBeLessThanOrEqualTo(area.Bottom + 1e-6);
    }

    // ------------------------------------------------------------------ settings

    [Fact]
    public void Movement_defaults_to_taskbar_and_parses_with_a_safe_fallback()
    {
        AppSettingsFile.Defaults.Movement.ShouldBe("taskbar");
        MovementModes.Parse(AppSettingsFile.Defaults.Movement).ShouldBe(MovementMode.Platform);
        MovementModes.Parse("desktop").ShouldBe(MovementMode.FreeRoam);
        MovementModes.Parse(" Desktop ").ShouldBe(MovementMode.FreeRoam);
        foreach (var junk in new[] { null, "", "fly", "platform", "123", "desktop!" })
            MovementModes.Parse(junk).ShouldBe(MovementMode.Platform);
    }

    [Fact]
    public void Movement_round_trips_and_unknown_or_missing_values_normalize_to_taskbar()
    {
        var bare = JsonSerializer.Deserialize("{\"schemaVersion\":2}", DesktopPetJsonContext.Default.AppSettingsFile)!;
        SettingsMigration.Normalize(bare).Movement.ShouldBe("taskbar");

        var desk = JsonSerializer.Deserialize("{\"schemaVersion\":2,\"movement\":\"desktop\"}", DesktopPetJsonContext.Default.AppSettingsFile)!;
        var n = SettingsMigration.Normalize(desk);
        n.Movement.ShouldBe("desktop");
        var json = JsonSerializer.Serialize(n, DesktopPetJsonContext.Default.AppSettingsFile);
        System.Text.RegularExpressions.Regex.IsMatch(json, "\"movement\":\\s*\"desktop\"").ShouldBeTrue();
        SettingsMigration.Normalize(JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!).Movement.ShouldBe("desktop");

        foreach (var junk in new[] { "\"sky\"", "null", "\"\"" })
        {
            var f = JsonSerializer.Deserialize("{\"schemaVersion\":2,\"movement\":" + junk + "}", DesktopPetJsonContext.Default.AppSettingsFile)!;
            SettingsMigration.Normalize(f).Movement.ShouldBe("taskbar", junk);
        }
    }

    // ------------------------------------------------------------------ geometry

    [Fact]
    public void Wander_destinations_always_keep_the_whole_sprite_inside_the_work_area()
    {
        var b = FreeRoam.BoundsIn(Area, Size);
        var rng = new Random(3);
        var points = new[] { (Size / 2.0, (double)Size), (1920 - Size / 2.0, 1032.0), (960.0, 500.0), (40.0, 1032.0), (1900.0, 70.0) };
        for (var i = 0; i < 2000; i++)
        {
            var (cx, feet) = points[i % points.Length];
            var d = FreeRoam.PickDestination(b, cx, feet, i % 2 == 0 ? -1 : 1, 40 + rng.NextDouble() * 600, 40, rng);
            if (d is not { } p) continue;
            p.Cx.ShouldBeInRange(Size / 2.0, 1920 - Size / 2.0);
            p.FeetY.ShouldBeInRange(Size, 1032);
            var dx = p.Cx - cx;
            var dy = p.FeetY - feet;
            Math.Sqrt(dx * dx + dy * dy).ShouldBeGreaterThanOrEqualTo(40 - 1e-9);
        }
    }

    [Fact]
    public void Wander_goes_vertically_too_over_many_picks()
    {
        var b = FreeRoam.BoundsIn(Area, Size);
        var rng = new Random(11);
        var ups = 0;
        var downs = 0;
        for (var i = 0; i < 400; i++)
        {
            var d = FreeRoam.PickDestination(b, 960, 600, 1, 300, 40, rng)!.Value;
            if (d.FeetY < 500) ups++;
            if (d.FeetY > 700) downs++;
        }
        ups.ShouldBeGreaterThan(40);
        downs.ShouldBeGreaterThan(40);
    }

    [Fact]
    public void Wander_is_never_steeper_than_about_70_degrees_in_open_space()
    {
        // The pet is drawn from the side: a walk needs a visible sideways part to look like walking.
        var b = FreeRoam.BoundsIn(Area, Size);
        var rng = new Random(21);
        for (var i = 0; i < 2000; i++)
        {
            var d = FreeRoam.PickDestination(b, 960, 520, i % 2 == 0 ? -1 : 1, 40 + rng.NextDouble() * 400, 40, rng)!.Value;
            var dx = Math.Abs(d.Cx - 960);
            var dy = Math.Abs(d.FeetY - 520);
            dy.ShouldBeLessThanOrEqualTo(dx * 2.75 + 1e-9, $"pick {i}: dx {dx:F1}, dy {dy:F1}");
        }
    }

    [Fact]
    public void Wander_from_a_side_edge_heads_back_into_the_room_instead_of_sliding_along_the_edge()
    {
        var b = FreeRoam.BoundsIn(Area, Size);
        for (var seed = 0; seed < 300; seed++)
        {
            var rng = new Random(seed);
            // Planned toward the edge it already touches (a jump choice can do that): the walk must not go straight up or down.
            var right = FreeRoam.PickDestination(b, b.MaxCx, 520, 1, 300, 40, rng)!.Value;
            (right.Cx - b.MaxCx).ShouldBeLessThan(0);
            Math.Abs(right.FeetY - 520).ShouldBeLessThanOrEqualTo((b.MaxCx - right.Cx) * 2.75 + 1e-9);
            var left = FreeRoam.PickDestination(b, b.MinCx, 520, -1, 300, 40, rng)!.Value;
            (left.Cx - b.MinCx).ShouldBeGreaterThan(0);
            Math.Abs(left.FeetY - 520).ShouldBeLessThanOrEqualTo((left.Cx - b.MinCx) * 2.75 + 1e-9);
        }
    }

    [Fact]
    public void Wander_in_an_area_barely_wider_than_the_pet_still_goes_up_and_down()
    {
        var narrow = new PxRect(0, 0, Size + 4, 1032);
        var b = FreeRoam.BoundsIn(narrow, Size);
        var d = FreeRoam.PickDestination(b, b.MinCx + 2, 520, 1, 300, 40, new Random(4));
        d.ShouldNotBeNull();
        Math.Abs(d.Value.FeetY - 520).ShouldBeGreaterThanOrEqualTo(40 - 1e-9);
        d.Value.Cx.ShouldBeInRange(b.MinCx, b.MaxCx);
    }

    [Fact]
    public void AreaFor_picks_the_monitor_under_the_sprite_and_the_nearest_one_off_screen()
    {
        var left = new PxRect(0, 0, 1920, 1032);
        var right = new PxRect(1920, 0, 3840, 1080);
        var w = TestLayouts.Wg(left, right);
        FreeRoam.AreaFor(w, 100, 500, Size).ShouldBe(left);
        FreeRoam.AreaFor(w, 2500, 500, Size).ShouldBe(right);
        FreeRoam.AreaFor(w, 5000, 500, Size).ShouldBe(right);
        FreeRoam.AreaFor(TestLayouts.Wg(), 100, 500, Size).ShouldBeNull();
    }

    // ------------------------------------------------------------------ motion model

    [Fact]
    public void Free_sim_has_no_gravity_no_window_tops_no_jump_and_no_ride()
    {
        var w = World().WithSurfaces(new[] { new SurfaceSegment(42, 800, 1200, 600) });
        var sim = PhysicsStepTests.Sim(w);
        sim.SetMode(MovementMode.FreeRoam);
        sim.Place(1000, 600);
        sim.State.ShouldBe(MotionState.Grounded);
        sim.SupportSurfaceId.ShouldBeNull();
        sim.Jump(1).ShouldBeFalse();
        sim.Translate(10, 0).ShouldBeFalse();
        for (var i = 0; i < 120; i++) sim.Step(Dt);
        sim.FeetY.ShouldBe(600);
        sim.Cx.ShouldBe(1000);
        sim.State.ShouldBe(MotionState.Grounded);
    }

    [Fact]
    public void Free_place_clamps_into_the_work_area()
    {
        var sim = PhysicsStepTests.Sim(World());
        sim.SetMode(MovementMode.FreeRoam);
        sim.Place(5, 5);
        ShouldBeInside(sim, Area);
        sim.Place(5000, 5000);
        ShouldBeInside(sim, Area);
    }

    [Fact]
    public void Free_goal_walk_is_a_straight_line_that_stops_exactly_at_the_goal()
    {
        var sim = PhysicsStepTests.Sim(World());
        sim.SetMode(MovementMode.FreeRoam);
        sim.Place(500, 900);
        sim.SetFreeGoal(800, 500, BehaviorSelector.WalkSpeedArt);
        var steps = 0;
        while (!sim.FreeGoalReached && steps++ < 2000)
        {
            sim.Step(Dt);
            // On the segment from (500, 900) to (800, 500): 4 * (x - 500) == 3 * (900 - y).
            (4 * (sim.Cx - 500) - 3 * (900 - sim.FeetY)).ShouldBe(0, 1e-6);
        }
        sim.FreeGoalReached.ShouldBeTrue();
        sim.Cx.ShouldBe(800, 1e-9);
        sim.FeetY.ShouldBe(500, 1e-9);
        // 500 px at 45 px/s is about 11 s.
        (steps * Dt).ShouldBeInRange(10.5, 11.8);
    }

    [Fact]
    public void Free_goal_outside_the_area_is_clamped()
    {
        var sim = PhysicsStepTests.Sim(World());
        sim.SetMode(MovementMode.FreeRoam);
        sim.Place(500, 900);
        sim.SetFreeGoal(-400, 5000, BehaviorSelector.RunSpeedArt);
        sim.FreeGoal!.Value.Cx.ShouldBe(Size / 2.0);
        sim.FreeGoal!.Value.FeetY.ShouldBe(1032);
    }

    [Fact]
    public void Throw_slides_with_friction_bounces_off_edges_stays_inside_and_stops()
    {
        foreach (var (vx, vy) in new[] { (3000.0, -2500.0), (-3500.0, 900.0), (0.0, 4000.0), (1500.0, 1500.0) })
        {
            var sim = PhysicsStepTests.Sim(World());
            sim.SetMode(MovementMode.FreeRoam);
            sim.Place(960, 600);
            sim.BeginHold();
            sim.Release(vx, vy, thrown: true);
            var events = SimEvents.None;
            var t = 0.0;
            while (sim.State != MotionState.Grounded && t < 20)
            {
                var r = sim.Step(Dt);
                events |= r.Events;
                r.ImpactSpeedArt.ShouldBe(0); // no landing impact on the whole desktop
                ShouldBeInside(sim, Area);
                t += Dt;
            }
            sim.State.ShouldBe(MotionState.Grounded);
            sim.Thrown.ShouldBeFalse();
            (events & SimEvents.Landed).ShouldNotBe(SimEvents.None);
            (events & SimEvents.Bounced).ShouldNotBe(SimEvents.None, $"{vx},{vy} should reach an edge");
            t.ShouldBeLessThan(4);
            sim.Vx.ShouldBe(0);
            sim.Vy.ShouldBe(0);
            // Resting afterwards: it stays put.
            var (x, y) = (sim.Cx, sim.FeetY);
            for (var i = 0; i < 60; i++) sim.Step(Dt);
            sim.Cx.ShouldBe(x);
            sim.FeetY.ShouldBe(y);
        }
    }

    [Fact]
    public void A_gentle_throw_slides_a_little_without_touching_an_edge()
    {
        var sim = PhysicsStepTests.Sim(World());
        sim.SetMode(MovementMode.FreeRoam);
        sim.Place(960, 600);
        sim.BeginHold();
        sim.Release(200, 0, thrown: true);
        var events = SimEvents.None;
        for (var i = 0; i < 300 && sim.State != MotionState.Grounded; i++) events |= sim.Step(Dt).Events;
        sim.State.ShouldBe(MotionState.Grounded);
        (events & SimEvents.Bounced).ShouldBe(SimEvents.None);
        sim.Cx.ShouldBeInRange(980, 1040); // about v/k = 200/3 px
        sim.FeetY.ShouldBe(600);
    }

    // ------------------------------------------------------------------ agent

    [Fact]
    public void Agent_wanders_in_2D_and_never_leaves_the_work_area()
    {
        var (agent, sim) = Free(plan: null);
        agent.PlanOverride = null;
        double minY = double.MaxValue, maxY = double.MinValue;
        var moved = false;
        for (var i = 0; i < (int)(600 / Dt); i++)
        {
            agent.Tick(Dt);
            ShouldBeInside(sim, Area);
            sim.State.ShouldBeOneOf(MotionState.Grounded);
            agent.Phase.ShouldNotBeOneOf(AgentPhase.Jumping, AgentPhase.Clinging, AgentPhase.ClimbApproach, AgentPhase.Crouching, AgentPhase.Falling);
            minY = Math.Min(minY, sim.FeetY);
            maxY = Math.Max(maxY, sim.FeetY);
            if (agent.Phase is AgentPhase.Walking or AgentPhase.Running) moved = true;
        }
        moved.ShouldBeTrue();
        (maxY - minY).ShouldBeGreaterThan(150); // it really moves up and down, not only along a floor
    }

    [Fact]
    public void Agent_jump_choice_becomes_a_walk_and_climb_or_reach_rests()
    {
        var plans = new Queue<BehaviorPlan>(new[]
        {
            new BehaviorPlan(Behavior.Jump, 1, 0, TimeSpan.Zero),
        });
        var (agent, sim) = Free();
        agent.PlanOverride = _ => plans.Count > 0 ? plans.Dequeue() : LongIdle();
        agent.Reset();
        agent.Phase.ShouldBe(AgentPhase.Walking);
        sim.HasFreeGoal.ShouldBeTrue();

        var (a2, _) = Free(plan: _ => new BehaviorPlan(Behavior.Climb, 1, 0, TimeSpan.FromSeconds(3)));
        a2.Phase.ShouldBe(AgentPhase.Resting);
        var (a3, _) = Free(plan: _ => new BehaviorPlan(Behavior.Reach, 1, 100, TimeSpan.Zero));
        a3.Phase.ShouldBe(AgentPhase.Resting);
    }

    [Fact]
    public void Agent_context_offers_no_wall_and_no_hop()
    {
        var w = World().WithSurfaces(new[] { new SurfaceSegment(42, 900, 1100, 560) });
        var (agent, _) = Free(cx: 1000, feet: 600, world: w);
        var ctx = agent.BuildContext();
        ctx.ClimbWallDirection.ShouldBe(0);
        ctx.ReachDirection.ShouldBe(0);
        ctx.RoomLeftArt.ShouldBeGreaterThan(0);
        ctx.RoomRightArt.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Cursor_chase_moves_in_2D_toward_the_cursor_and_arrives()
    {
        var (agent, sim) = Free(cx: 400, feet: 1000);
        var cursor = new CursorTarget(1200, true, 300);
        agent.SetCursor(1, cursor);
        var ctx = agent.BuildContext();
        ctx.Chase.Available.ShouldBeTrue();
        ctx.Chase.Direction.ShouldBe(1);
        agent.PlanOverride = c => c.Chase.Available ? new BehaviorPlan(Behavior.Chase, c.Chase.Direction, c.Chase.DistanceArt,
            TimeSpan.FromSeconds(CursorFollow.ChaseMaxSeconds)) : LongIdle();
        agent.Reset();
        agent.IsChasing.ShouldBeTrue();
        agent.View.FacingLeft.ShouldBeFalse();
        var startDist = Dist(sim, cursor);
        Run(agent, 3);
        var d1 = Dist(sim, cursor);
        d1.ShouldBeLessThan(startDist - 100);
        sim.FeetY.ShouldBeLessThan(1000 - 50); // it went up toward the cursor, not along a floor

        // Near cursor: the chase arrives with stop-short.
        var (agent2, sim2) = Free(cx: 900, feet: 700);
        var near = new CursorTarget(1000, true, 600);
        agent2.SetCursor(1, near);
        var once = false;
        agent2.PlanOverride = c => !once && (once = true) && c.Chase.Available ? new BehaviorPlan(Behavior.Chase, c.Chase.Direction, c.Chase.DistanceArt,
            TimeSpan.FromSeconds(CursorFollow.ChaseMaxSeconds)) : LongIdle();
        agent2.Reset();
        agent2.IsChasing.ShouldBeTrue();
        Run(agent2, 6);
        agent2.IsChasing.ShouldBeFalse();
        agent2.TakeChaseArrival().ShouldBeTrue();
        Dist(sim2, near).ShouldBeLessThanOrEqualTo(CursorFollow.StopShortArt + 2);
    }

    [Fact]
    public void A_mostly_vertical_chase_keeps_the_last_facing_and_a_clear_diagonal_turns()
    {
        foreach (var startLeft in new[] { false, true })
        {
            // Face a known way first (a look plan), then chase a cursor far above and a little to the other side.
            var (agent, sim) = Free(cx: 960, feet: 900);
            agent.PlanOverride = _ => new BehaviorPlan(Behavior.Look, startLeft ? -1 : 1, 0, TimeSpan.FromSeconds(1));
            agent.Reset();
            agent.View.FacingLeft.ShouldBe(startLeft);
            var side = startLeft ? 1 : -1;
            // 30 px sideways is well past the 8 px look dead zone, but the walk is about 84 degrees steep.
            var steep = new CursorTarget(960 + side * 30, true, 900 - Size / 2.0 - 300);
            agent.SetCursor(0, steep);
            agent.PlanOverride = c => c.Chase.Available ? new BehaviorPlan(Behavior.Chase, c.Chase.Direction, c.Chase.DistanceArt,
                TimeSpan.FromSeconds(CursorFollow.ChaseMaxSeconds)) : LongIdle();
            agent.Reset();
            agent.IsChasing.ShouldBeTrue();
            for (var i = 0; i < (int)(3 / Dt); i++)
            {
                agent.Tick(Dt);
                agent.View.FacingLeft.ShouldBe(startLeft, $"tick {i}");
            }
            sim.FeetY.ShouldBeLessThan(900 - 100);

            // A clear diagonal to the same side turns the pet.
            var (a2, _) = Free(cx: 960, feet: 900);
            a2.PlanOverride = _ => new BehaviorPlan(Behavior.Look, startLeft ? -1 : 1, 0, TimeSpan.FromSeconds(1));
            a2.Reset();
            a2.SetCursor(0, new CursorTarget(960 + side * 250, true, 900 - Size / 2.0 - 300));
            a2.PlanOverride = c => c.Chase.Available ? new BehaviorPlan(Behavior.Chase, c.Chase.Direction, c.Chase.DistanceArt,
                TimeSpan.FromSeconds(CursorFollow.ChaseMaxSeconds)) : LongIdle();
            a2.Reset();
            a2.View.FacingLeft.ShouldBe(!startLeft);
        }
    }

    [Fact]
    public void A_prop_straight_below_is_faced_on_the_way_down()
    {
        // The stand point is beside the prop on the pet's side; walking down to it the pet looks at the prop.
        var (agent, sim) = Free(cx: 1000 - PetAgent.EatStandOffArt, feet: 300);
        agent.PlanOverride = _ => new BehaviorPlan(Behavior.Look, -1, 0, TimeSpan.FromSeconds(1));
        agent.Reset();
        agent.View.FacingLeft.ShouldBeTrue();
        agent.SetFood(new PropTarget(1000, 1032, null));
        agent.AnswersFood = true;
        agent.PlanOverride = c => c.Food.Available ? new BehaviorPlan(Behavior.Eat, c.Food.Direction, c.Food.DistanceArt, TimeSpan.FromSeconds(6)) : LongIdle();
        agent.Reset();
        agent.View.FacingLeft.ShouldBeFalse();
        for (var i = 0; i < (int)(30 / Dt) && agent.Activity != PetActivity.Eating; i++)
        {
            agent.Tick(Dt);
            agent.View.FacingLeft.ShouldBeFalse();
        }
        agent.Activity.ShouldBe(PetActivity.Eating);
        sim.FeetY.ShouldBe(1032, 0.5);
    }

    private static double Dist(PetSimulation sim, CursorTarget c)
    {
        var dx = c.X - sim.Cx;
        var dy = c.Y!.Value - (sim.FeetY - sim.SizePx / 2.0);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    [Fact]
    public void CursorFollow_free_mode_chases_a_cursor_above_and_reports_its_Y_for_that_call_only()
    {
        var f = new CursorFollow();
        var inputs = new CursorInputs(new PxPoint(960, 200), 960, 1000, 0, 0, Size, 1, false, FreeRoam: true);
        var d = f.Evaluate(inputs, TimeSpan.Zero);
        d.ChaseAllowed.ShouldBeTrue();
        d.ChaseAbove.ShouldBeFalse();
        d.TargetY.ShouldBe(200);
        d.LookDirection.ShouldBe(0); // straight above: nothing to turn toward

        // The same cursor in the platformer is not a level chase.
        var p = new CursorFollow().Evaluate(inputs with { FreeRoam = false }, TimeSpan.Zero);
        p.ChaseAllowed.ShouldBeFalse();
        p.TargetY.ShouldBeNull();

        // Other monitor, or inside the dead zone: no chase.
        f.Evaluate(inputs with { CursorMonitor = 1 }, TimeSpan.Zero).ChaseAllowed.ShouldBeFalse();
        f.Evaluate(inputs with { Cursor = new PxPoint(962, 968) }, TimeSpan.Zero).ChaseAllowed.ShouldBeFalse();
        // Cooldown after a chase started.
        f.NoteChaseStarted(TimeSpan.Zero);
        f.Evaluate(inputs, TimeSpan.FromSeconds(10)).ChaseAllowed.ShouldBeFalse();
        f.Evaluate(inputs with { Chasing = true }, TimeSpan.FromSeconds(10)).ChaseAllowed.ShouldBeTrue();
    }

    [Fact]
    public void Walks_to_the_bowl_in_2D_and_eats()
    {
        var (agent, sim) = Free(cx: 400, feet: 500);
        var bowl = new PropTarget(1400, 1032, null);
        agent.SetFood(bowl);
        var food = agent.BuildContext().Food;
        food.Available.ShouldBeTrue();
        food.Direction.ShouldBe(1);
        food.ViaReach.ShouldBeFalse();
        agent.AnswersFood = true;
        Run(agent, 40);
        agent.Activity.ShouldBe(PetActivity.Eating);
        sim.FeetY.ShouldBe(1032, 0.5);
        Math.Abs(sim.Cx - (1400 - PetAgent.EatStandOffArt)).ShouldBeLessThan(0.5);
        agent.View.FacingLeft.ShouldBeFalse();
    }

    [Fact]
    public void Walks_to_the_house_in_2D_and_sleeps_inside()
    {
        var (agent, sim) = Free(cx: 1500, feet: 300);
        var house = new PropTarget(300, 1032, null);
        agent.SetHome(house);
        agent.CanReachProp(house).ShouldBeTrue();
        agent.RequestHome(TimeSpan.FromSeconds(60), run: false);
        AgentEvent ev = AgentEvent.None;
        for (var i = 0; i < (int)(60 / Dt) && ev != AgentEvent.SleepEntered; i++)
        {
            agent.Tick(Dt);
            ev = agent.TakeEvent();
        }
        ev.ShouldBe(AgentEvent.SleepEntered);
        agent.Activity.ShouldBe(PetActivity.SleepingInHouse);
        sim.FeetY.ShouldBe(1032, 0.5);
        Math.Abs(sim.Cx - (300 + PetAgent.HomeStandOffArt)).ShouldBeLessThan(0.5);
    }

    [Fact]
    public void A_prop_on_another_monitor_is_not_offered()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 1920, 1032), new PxRect(1920, 0, 3840, 1032));
        var (agent, _) = Free(cx: 500, feet: 600, world: w);
        agent.SetFood(new PropTarget(3000, 1032, null));
        agent.BuildContext().Food.Available.ShouldBeFalse();
        agent.SetFood(new PropTarget(1500, 1032, null));
        agent.BuildContext().Food.Available.ShouldBeTrue();
    }

    [Fact]
    public void Drop_stays_where_released_and_a_throw_slides_then_rests_without_a_landing_pose()
    {
        var (agent, sim) = Free(cx: 900, feet: 500);
        agent.Hold();
        sim.SetHeldFeet(1200, 400);
        agent.Release(0, 0, thrown: false);
        sim.Cx.ShouldBe(1200);
        sim.FeetY.ShouldBe(400);
        sim.State.ShouldBe(MotionState.Grounded);
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        Run(agent, 2);
        sim.FeetY.ShouldBe(400);

        agent.ExpressiveEnabled = true;
        agent.Hold();
        sim.SetHeldFeet(900, 500);
        agent.Release(1500, -800, thrown: true);
        agent.Phase.ShouldBe(AgentPhase.Falling);
        for (var i = 0; i < (int)(5 / Dt) && agent.Phase == AgentPhase.Falling; i++)
        {
            agent.Tick(Dt);
            agent.LastImpactSpeedArt.ShouldBe(0);
            ShouldBeInside(sim, Area);
        }
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        agent.View.Anim.ShouldBe("idle");
        sim.State.ShouldBe(MotionState.Grounded);
    }

    [Fact]
    public void Drop_outside_the_area_is_clamped_in()
    {
        var (agent, sim) = Free();
        agent.Hold();
        sim.SetHeldFeet(10, 2000);
        agent.Release(0, 0, thrown: false);
        ShouldBeInside(sim, Area);
    }

    [Fact]
    public void Switching_platform_to_free_keeps_a_climbing_or_falling_pet_where_it_is()
    {
        // Falling mid-air in the platformer.
        var (agent, sim) = PetAgentTests.Make(World(), 5, 960, 1032);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        agent.Hold();
        sim.SetHeldFeet(700, 300);
        agent.Release(0, 0, false);
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Falling);
        var y = sim.FeetY;
        agent.SetMovementMode(MovementMode.FreeRoam);
        agent.MovementMode.ShouldBe(MovementMode.FreeRoam);
        sim.State.ShouldBe(MotionState.Grounded);
        agent.Phase.ShouldBe(AgentPhase.Resting);
        sim.FeetY.ShouldBe(y);
        Run(agent, 3);
        sim.FeetY.ShouldBe(y);

        // Clinging to a wall.
        var (a2, s2) = PetAgentTests.Make(World(), 5, 100, 1032);
        a2.PlanOverride = c => c.ClimbWallDirection != 0
            ? new BehaviorPlan(Behavior.Climb, c.ClimbWallDirection, c.ClimbWallDistanceArt, TimeSpan.FromSeconds(30)) : LongIdle();
        a2.Reset();
        for (var i = 0; i < 2000 && a2.Phase != AgentPhase.Clinging; i++) a2.Tick(Dt);
        a2.Phase.ShouldBe(AgentPhase.Clinging);
        Run(a2, 1);
        var cy = s2.FeetY;
        cy.ShouldBeLessThan(1032);
        a2.PlanOverride = _ => LongIdle();
        a2.SetMovementMode(MovementMode.FreeRoam);
        s2.State.ShouldBe(MotionState.Grounded);
        s2.Wall.ShouldBeNull();
        a2.Phase.ShouldBe(AgentPhase.Resting);
        Run(a2, 2);
        s2.FeetY.ShouldBe(cy, 1.0);
    }

    [Fact]
    public void Switching_free_to_platform_makes_a_pet_off_the_floor_fall_to_the_floor()
    {
        var (agent, sim) = Free(cx: 960, feet: 400);
        agent.SetMovementMode(MovementMode.Platform);
        agent.MovementMode.ShouldBe(MovementMode.Platform);
        sim.State.ShouldBe(MotionState.Airborne);
        agent.Phase.ShouldBe(AgentPhase.Falling);
        for (var i = 0; i < (int)(5 / Dt) && agent.Phase == AgentPhase.Falling; i++) agent.Tick(Dt);
        sim.State.ShouldBe(MotionState.Grounded);
        sim.FeetY.ShouldBe(1032);

        // A pet already on the floor keeps resting.
        var (a2, s2) = Free(cx: 960, feet: 1032);
        a2.Phase.ShouldBe(AgentPhase.Resting);
        a2.SetMovementMode(MovementMode.Platform);
        a2.Phase.ShouldBe(AgentPhase.Resting);
        s2.State.ShouldBe(MotionState.Grounded);
    }

    [Fact]
    public void Switching_while_held_applies_on_release()
    {
        var (agent, sim) = PetAgentTests.Make(World(), 5, 960, 1032);
        agent.PlanOverride = _ => LongIdle();
        agent.Reset();
        agent.Hold();
        agent.SetMovementMode(MovementMode.FreeRoam);
        agent.Phase.ShouldBe(AgentPhase.Held);
        sim.SetHeldFeet(800, 300);
        agent.Release(0, 0, false);
        Run(agent, 2);
        sim.FeetY.ShouldBe(300);
    }

    [Fact]
    public void Pair_chase_helpers_are_2D_in_free_mode_only()
    {
        ChasePairPlanner.TargetFor(500).Y.ShouldBeNull();
        ChasePairPlanner.TargetFor(500, 300).Y.ShouldBe(300);
        ChasePairPlanner.ArrivedFree(100, 100, 120, 120, 1).ShouldBeTrue();
        ChasePairPlanner.ArrivedFree(100, 100, 100, 300, 1).ShouldBeFalse();
        ChasePairPlanner.Arrived(100, 100, 1).ShouldBeTrue(); // platformer stays x-only
    }

    [Fact]
    public void Run_away_after_an_annoyed_click_stays_inside_in_free_mode()
    {
        var (agent, sim) = Free(cx: 1800, feet: 500);
        agent.Annoy(TimeSpan.FromSeconds(0.5), 1, TimeSpan.FromSeconds(2)).ShouldBeTrue();
        Run(agent, 4);
        ShouldBeInside(sim, Area);
        sim.FeetY.ShouldBe(500);
    }
}
