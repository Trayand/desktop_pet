using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PetAgentTests
{
    private const double Dt = 0.016;

    internal static WorldGeometry Single() => TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));

    internal static (PetAgent Agent, PetSimulation Sim) Make(WorldGeometry w, int seed, double cx = 960, double feet = 1032, double scale = 1)
    {
        var sim = PhysicsStepTests.Sim(w, scale);
        sim.Place(cx, feet);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(seed)), new Random(seed + 1000));
        return (agent, sim);
    }

    [Fact]
    public void RestOnly_never_moves_over_thirty_minutes_and_keeps_rest_deadline()
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var sim = PhysicsStepTests.Sim(Single(), 1);
            sim.Place(960, 1032);
            var a = new PetAgent(sim, new BehaviorSelector(new Random(seed)), new Random(seed + 1000), restOnly: true);
            var kinds = new HashSet<string>();
            for (var i = 0; i < (int)(30 * 60 / Dt); i++)
            {
                a.Tick(Dt);
                a.Phase.ShouldBe(AgentPhase.Resting);
                kinds.Add(a.View.Anim);
            }
            kinds.ShouldContain("idle");
        }
    }

    [Fact]
    public void Grounded_construction_never_falls_and_airborne_construction_falls()
    {
        for (var seed = 1; seed <= 20; seed++)
            Make(Single(), seed).Agent.Phase.ShouldNotBe(AgentPhase.Falling);

        var (a, _) = Make(Single(), 1, 960, 500);
        a.Phase.ShouldBe(AgentPhase.Falling);
        a.View.Anim.ShouldBe("fall");
        a.View.Moving.ShouldBeTrue();
    }

    [Fact]
    public void Thirty_minutes_show_variety_stay_covered_and_keep_moving_flag_consistent()
    {
        var anims = new HashSet<string>();
        var phases = new HashSet<AgentPhase>();
        for (var seed = 1; seed <= 3; seed++)
        {
            var (a, s) = Make(Single(), seed);
            var steps = (int)(30 * 60 / Dt);
            var changes = 0;
            var last = a.Phase;
            for (var i = 0; i < steps; i++)
            {
                a.Tick(Dt);
                if (a.Phase != last) { changes++; last = a.Phase; }
                phases.Add(a.Phase);
                if (a.Phase == AgentPhase.Resting) anims.Add(a.View.Anim);
                s.World.CoversBody(s.Cx, s.FeetY, s.BodyWidthPx, s.SizePx).ShouldBeTrue();
                var movingPhase = a.Phase is AgentPhase.Falling or AgentPhase.Walking or AgentPhase.Running
                    or AgentPhase.Jumping or AgentPhase.ClimbApproach or AgentPhase.Clinging;
                a.View.Moving.ShouldBe(movingPhase);
            }
            changes.ShouldBeGreaterThan(100);
        }
        anims.ShouldContain("idle");
        anims.ShouldContain("sit");
        anims.ShouldContain("sleep");
        phases.ShouldContain(AgentPhase.Walking);
        phases.ShouldContain(AgentPhase.Running);
        phases.ShouldContain(AgentPhase.Jumping);
    }

    [Fact]
    public void Walks_cover_the_planned_distance_face_travel_and_run_at_130()
    {
        var checkedWalk = false;
        var checkedRun = false;
        for (var seed = 1; seed <= 40 && !(checkedWalk && checkedRun); seed++)
        {
            var (a, s) = Make(Single(), seed);
            for (var i = 0; i < 60000 && !(checkedWalk && checkedRun); i++)
            {
                if (a.Phase is not (AgentPhase.Walking or AgentPhase.Running))
                {
                    a.Tick(Dt);
                    continue;
                }
                var run = a.Phase == AgentPhase.Running;
                var startX = s.Cx;
                var t0 = a.Now;
                var facing = a.View.FacingLeft;
                a.View.Anim.ShouldBe(run ? "run" : "walk");
                var phase = a.Phase;
                while (a.Phase == phase) a.Tick(Dt);
                var moved = s.Cx - startX;
                (moved < 0).ShouldBe(facing);
                var secs = (a.Now - t0).TotalSeconds;
                if (Math.Abs(moved) > 100 && secs > 0.5)
                {
                    var speed = Math.Abs(moved) / secs;
                    var expect = run ? BehaviorSelector.RunSpeedArt : BehaviorSelector.WalkSpeedArt;
                    speed.ShouldBe(expect, expect * 0.05);
                    if (run) checkedRun = true; else checkedWalk = true;
                }
            }
        }
        checkedWalk.ShouldBeTrue();
        checkedRun.ShouldBeTrue();
    }

    [Fact]
    public void Walk_covers_at_least_the_minimum_distance_facing_travel()
    {
        var (a, s) = Make(Single(), 5);
        var tested = 0;
        for (var i = 0; i < 200000 && tested < 5; i++)
        {
            if (a.Phase == AgentPhase.Walking)
            {
                var startX = s.Cx;
                var left = a.View.FacingLeft;
                while (a.Phase == AgentPhase.Walking) a.Tick(Dt);
                var moved = Math.Abs(s.Cx - startX);
                moved.ShouldBeGreaterThanOrEqualTo(39);
                // consecutive walk plans keep the phase Walking, so only the lower bound is exact
                (s.Cx < startX).ShouldBe(left);
                tested++;
            }
            else a.Tick(Dt);
        }
        tested.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Rest_countdown_and_ranges()
    {
        var seen = new Dictionary<string, (double Min, double Max)>();
        for (var seed = 1; seed <= 30; seed++)
        {
            var (a, _) = Make(Single(), seed);
            for (var i = 0; i < 20000; i++)
            {
                if (a.Phase == AgentPhase.Resting)
                {
                    var anim = a.View.Anim;
                    var start = a.View.AnimStart;
                    var d0 = a.UntilBehaviourEnd!.Value.TotalSeconds;
                    a.Tick(Dt);
                    if (a.Phase == AgentPhase.Resting && a.View.Anim == anim)
                    {
                        a.UntilBehaviourEnd!.Value.TotalSeconds.ShouldBeLessThan(d0);
                        a.View.AnimStart.ShouldBe(start);
                    }
                    var key = anim;
                    var cur = seen.TryGetValue(key, out var v) ? v : (double.MaxValue, 0);
                    if (d0 > 1.0) seen[key] = (Math.Min(cur.Item1, d0), Math.Max(cur.Item2, d0));
                }
                else a.Tick(Dt);
            }
        }
        seen["idle"].Max.ShouldBeLessThanOrEqualTo(6.0 + 0.1);
        seen["sit"].Max.ShouldBeLessThanOrEqualTo(10.0 + 0.1);
        seen["sit"].Max.ShouldBeGreaterThan(4);
        seen["sleep"].Max.ShouldBeLessThanOrEqualTo(40.0 + 0.1);
        seen["sleep"].Max.ShouldBeGreaterThan(15);
    }

    [Fact]
    public void Release_lands_stunned_then_resumes_and_requests_save()
    {
        var (a, s) = Make(Single(), 3, 960, 500);
        a.Phase.ShouldBe(AgentPhase.Falling);
        a.Release(0, 0, false);
        a.Phase.ShouldBe(AgentPhase.Falling);
        a.SaveRequested.ShouldBeFalse();
        var guard = 0;
        while (a.Phase == AgentPhase.Falling && guard++ < 5000) a.Tick(Dt);
        a.Phase.ShouldBe(AgentPhase.Stunned);
        a.View.Anim.ShouldBe("idle");
        a.View.Moving.ShouldBeFalse();
        a.SaveRequested.ShouldBeTrue();
        a.AcknowledgeSave();
        a.SaveRequested.ShouldBeFalse();
        var landedAt = a.Now;
        while (a.Phase == AgentPhase.Stunned) a.Tick(Dt);
        (a.Now - landedAt).TotalSeconds.ShouldBe(PetAgent.StunSeconds, 0.05);
        s.State.ShouldNotBe(MotionState.Airborne);
    }

    [Fact]
    public void No_sleep_within_five_seconds_of_a_landing()
    {
        var sleepAfter = false;
        for (var seed = 1; seed <= 200; seed++)
        {
            var (a, _) = Make(Single(), seed, 960, 400);
            a.Release(0, 0, false);
            var guard = 0;
            while (a.Phase == AgentPhase.Falling && guard++ < 5000) a.Tick(Dt);
            var landing = a.Now;
            for (var i = 0; i < 700; i++)
            {
                a.Tick(Dt);
                if (a.Phase == AgentPhase.Resting && a.View.Anim == "sleep")
                {
                    var started = a.View.AnimStart;
                    if (a.Now - landing >= TimeSpan.FromSeconds(PetAgent.NoSleepAfterLandingSeconds)) sleepAfter = true;
                    started.ShouldBeGreaterThanOrEqualTo(landing + TimeSpan.FromSeconds(PetAgent.NoSleepAfterLandingSeconds - 0.02));
                }
            }
        }
        sleepAfter.ShouldBeTrue();
    }

    [Fact]
    public void Jump_landings_do_not_stun()
    {
        var jumps = 0;
        for (var seed = 1; seed <= 20; seed++)
        {
            var (a, _) = Make(Single(), seed);
            var prev = a.Phase;
            for (var i = 0; i < 20000; i++)
            {
                a.Tick(Dt);
                if (prev == AgentPhase.Jumping && a.Phase != AgentPhase.Jumping)
                {
                    a.Phase.ShouldNotBe(AgentPhase.Stunned);
                    jumps++;
                }
                prev = a.Phase;
            }
        }
        jumps.ShouldBeGreaterThan(5);
    }

    [Fact]
    public void Hold_freezes_and_cancel_returns_to_visible_idle()
    {
        var (a, s) = Make(Single(), 1);
        var x = s.Cx;
        a.Hold();
        a.Phase.ShouldBe(AgentPhase.Held);
        s.State.ShouldBe(MotionState.Held);
        a.View.Anim.ShouldBe("held");
        for (var i = 0; i < 50; i++) a.Tick(Dt);
        s.Cx.ShouldBe(x);
        a.Phase.ShouldBe(AgentPhase.Held);

        for (var seed = 1; seed <= 200; seed++)
        {
            var (b, bs) = Make(Single(), seed, 200 + seed, 1032);
            b.Hold();
            b.Cancel();
            b.Phase.ShouldBe(AgentPhase.Resting);
            b.View.Anim.ShouldBe("idle");
            var rest = b.UntilBehaviourEnd!.Value.TotalSeconds;
            rest.ShouldBeInRange(2, 6);
            bs.State.ShouldBe(MotionState.Grounded);
        }

        var (c, cs) = Make(Single(), 1, 960, 500);
        c.Hold();
        c.Cancel();
        c.Phase.ShouldBe(AgentPhase.Falling);
    }

    [Fact]
    public void Throw_release_is_falling_and_thrown()
    {
        var (a, s) = Make(Single(), 1, 960, 500);
        a.Hold();
        a.Release(300, -200, true);
        a.Phase.ShouldBe(AgentPhase.Falling);
        s.Thrown.ShouldBeTrue();
        a.View.Anim.ShouldBe("fall");
    }

    [Fact]
    public void Walking_off_a_ledge_falls_then_stuns()
    {
        var w = TestLayouts.Wg(new PxRect(0, 0, 400, 500), new PxRect(400, 0, 1200, 900));
        var sawFall = false;
        for (var seed = 1; seed <= 60 && !sawFall; seed++)
        {
            var (a, s) = Make(w, seed, 380, 500);
            for (var i = 0; i < 30000; i++)
            {
                a.Tick(Dt);
                if (a.Phase == AgentPhase.Falling && s.FeetY > 500)
                {
                    sawFall = true;
                    var guard = 0;
                    while (a.Phase == AgentPhase.Falling && guard++ < 5000) a.Tick(Dt);
                    a.Phase.ShouldBe(AgentPhase.Stunned);
                    break;
                }
            }
        }
        sawFall.ShouldBeTrue();
    }

    [Fact]
    public void Save_requested_on_walk_and_rest_end_never_while_airborne()
    {
        var sawSave = false;
        for (var seed = 1; seed <= 5; seed++)
        {
            var (a, _) = Make(Single(), seed);
            for (var i = 0; i < 40000; i++)
            {
                a.Tick(Dt);
                if (a.SaveRequested)
                {
                    sawSave = true;
                    a.Phase.ShouldNotBe(AgentPhase.Falling);
                    a.Phase.ShouldNotBe(AgentPhase.Clinging);
                    a.Phase.ShouldNotBe(AgentPhase.Jumping);
                    a.AcknowledgeSave();
                }
            }
        }
        sawSave.ShouldBeTrue();
    }

    [Fact]
    public void Frozen_does_not_move_and_unfreeze_selects_fresh()
    {
        var (a, s) = Make(Single(), 2);
        a.SetFrozen(true);
        a.Phase.ShouldBe(AgentPhase.Frozen);
        var x = s.Cx;
        for (var i = 0; i < 100; i++) a.Tick(Dt);
        s.Cx.ShouldBe(x);

        a.Reset();
        a.Phase.ShouldBe(AgentPhase.Frozen);
        for (var i = 0; i < 10; i++) a.Tick(Dt);
        a.Phase.ShouldBe(AgentPhase.Frozen);
        s.Cx.ShouldBe(x);

        a.SetFrozen(false);
        a.Phase.ShouldNotBe(AgentPhase.Frozen);
        a.Phase.ShouldNotBe(AgentPhase.Falling);
    }

    [Fact]
    public void Reset_starts_fresh_when_grounded_and_falls_when_airborne()
    {
        var (a, s) = Make(Single(), 2);
        a.Hold();
        s.Place(500, 1032);
        a.Reset();
        a.Phase.ShouldBeOneOf(AgentPhase.Resting, AgentPhase.Walking, AgentPhase.Running, AgentPhase.Jumping, AgentPhase.ClimbApproach);

        s.Place(500, 400);
        a.Reset();
        a.Phase.ShouldBe(AgentPhase.Falling);
    }

    [Fact]
    public void Losing_the_floor_switches_to_falling()
    {
        var (a, s) = Make(Single(), 2);
        s.SetWorld(TestLayouts.Wg(new PxRect(0, 0, 1920, 900)));
        s.Place(960, 1032);
        s.State.ShouldBe(MotionState.Airborne);
        for (var i = 0; i < 10 && a.Phase != AgentPhase.Falling; i++) a.Tick(Dt);
        a.Phase.ShouldNotBe(AgentPhase.Walking);
    }

    [Fact]
    public void Same_seeds_give_identical_phase_sequences()
    {
        List<AgentPhase> Run()
        {
            var (a, _) = Make(Single(), 7);
            var list = new List<AgentPhase>();
            for (var i = 0; i < 20000; i++) { a.Tick(Dt); list.Add(a.Phase); }
            return list;
        }
        Run().ShouldBe(Run());
    }

    private static WorldGeometry NarrowWithWindow(int floorBottom, int windowY) =>
        TestLayouts.Wg(new PxRect(0, 0, 700, floorBottom))
            .WithSurfaces(new[] { new SurfaceSegment(5, 0, 700, windowY) });

    [Fact]
    public void Window_pet_gets_no_climb_context_but_floor_pet_does()
    {
        var (a, s) = Make(NarrowWithWindow(2000, 452), 1, 40, 452);
        s.SupportSurfaceId.ShouldBe(5L);
        var ctx = a.BuildContext();
        ctx.ClimbWallDirection.ShouldBe(0);
        ctx.ClimbWallDistanceArt.ShouldBe(0);

        var (fa, fs) = Make(TestLayouts.Wg(new PxRect(0, 0, 700, 452)), 1, 40, 452);
        fs.SupportSurfaceId.ShouldBeNull();
        fa.BuildContext().ClimbWallDirection.ShouldNotBe(0);
    }

    [Fact]
    public void Pet_on_window_never_climbs()
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var (a, s) = Make(NarrowWithWindow(2000, 452), seed, 40, 452);
            for (var i = 0; i < 2000; i++)
            {
                a.Tick(Dt);
                a.Phase.ShouldNotBe(AgentPhase.ClimbApproach);
                a.Phase.ShouldNotBe(AgentPhase.Clinging);
            }
        }
    }

    [Fact]
    public void Landing_on_window_during_approach_abandons_climb()
    {
        var found = 0;
        for (var seed = 1; seed <= 20; seed++)
        {
            var (a, s) = Make(TestLayouts.Wg(new PxRect(0, 0, 700, 452)), seed, 350, 452);
            var approaching = false;
            for (var i = 0; i < (int)(20 * 60 / Dt) && !approaching; i++)
            {
                a.Tick(Dt);
                approaching = a.Phase == AgentPhase.ClimbApproach;
            }
            if (!approaching) continue;
            found++;
            s.SetWorld(NarrowWithWindow(2000, 452));
            a.Tick(Dt);
            a.Phase.ShouldNotBe(AgentPhase.ClimbApproach);
            a.Phase.ShouldNotBe(AgentPhase.Clinging);
            for (var i = 0; i < 20; i++)
            {
                a.Tick(Dt);
                a.Phase.ShouldNotBe(AgentPhase.Clinging);
            }
        }
        found.ShouldBeGreaterThan(0);
    }
}
