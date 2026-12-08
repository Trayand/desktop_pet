using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class BehaviorSelectorTests
{
    private static SelectionContext Ctx(double l = 1000, double r = 1000, int wallDir = 1, double wallDist = 100, bool sleep = true, Behavior? prev = null)
        => new(l, r, wallDir, wallDist, sleep, prev);

    [Fact]
    public void Candidate_buffer_is_sized_from_enum()
        => BehaviorSelector.CandidateCapacity.ShouldBe(Enum.GetValues<Behavior>().Length);

    [Fact]
    public void Weights_match_proportions()
    {
        var s = new BehaviorSelector(new Random(1234));
        var counts = new Dictionary<Behavior, int>();
        const int n = 20000;
        for (var i = 0; i < n; i++)
        {
            var k = s.Next(Ctx()).Kind;
            counts[k] = counts.GetValueOrDefault(k) + 1;
        }
        void Check(Behavior b, double w) => (counts.GetValueOrDefault(b) / (double)n).ShouldBe(w / 106.0, 0.02);
        Check(Behavior.Idle, 30); Check(Behavior.Walk, 30); Check(Behavior.Run, 10); Check(Behavior.Sit, 12);
        Check(Behavior.Sleep, 8); Check(Behavior.Jump, 10); Check(Behavior.Climb, 6);
    }

    [Fact]
    public void Climb_and_sleep_gating()
    {
        var s = new BehaviorSelector(new Random(7));
        for (var i = 0; i < 3000; i++)
        {
            s.Next(Ctx(wallDir: 0)).Kind.ShouldNotBe(Behavior.Climb);
            s.Next(Ctx(wallDist: 400.5)).Kind.ShouldNotBe(Behavior.Climb);
            s.Next(Ctx(sleep: false)).Kind.ShouldNotBe(Behavior.Sleep);
        }
        var sawClimb = false;
        for (var i = 0; i < 3000; i++) sawClimb |= s.Next(Ctx(wallDist: 400)).Kind == Behavior.Climb;
        sawClimb.ShouldBeTrue();
    }

    [Fact]
    public void Only_walk_repeats()
    {
        var s = new BehaviorSelector(new Random(99));
        Behavior? prev = null;
        for (var i = 0; i < 2000; i++)
        {
            var k = s.Next(Ctx(prev: prev)).Kind;
            if (prev is { } p && k == p) p.ShouldBe(Behavior.Walk);
            prev = k;
        }
    }

    [Fact]
    public void Forced_idle_may_follow_idle()
    {
        var s = new BehaviorSelector(new Random(5));
        var sawIdleAfterIdle = false;
        for (var i = 0; i < 500; i++)
        {
            var plan = s.Next(Ctx(20, 30, wallDir: 0, prev: Behavior.Idle));
            if (plan.Kind == Behavior.Idle) sawIdleAfterIdle = true;
        }
        sawIdleAfterIdle.ShouldBeTrue();
    }

    private static double LeftFraction(double l, double r, int seed)
    {
        var s = new BehaviorSelector(new Random(seed));
        int left = 0, walks = 0;
        while (walks < 10000)
        {
            var p = s.Next(Ctx(l, r));
            if (p.Kind != Behavior.Walk) continue;
            walks++;
            if (p.Direction < 0) left++;
        }
        return left / (double)walks;
    }

    [Fact]
    public void Edge_bias()
    {
        LeftFraction(1500, 500, 1).ShouldBe(0.667, 0.03);
        LeftFraction(1000, 1000, 2).ShouldBe(0.5, 0.03);
    }

    [Fact]
    public void Short_room_flips_or_idles()
    {
        var s = new BehaviorSelector(new Random(3));
        for (var i = 0; i < 3000; i++)
        {
            var p = s.Next(Ctx(20, 1000));
            if (p.Kind is Behavior.Walk or Behavior.Run) p.Direction.ShouldBe(1);
        }
        var s2 = new BehaviorSelector(new Random(4));
        for (var i = 0; i < 3000; i++)
        {
            var p = s2.Next(Ctx(20, 30, wallDir: 0));
            p.Kind.ShouldNotBe(Behavior.Walk);
            p.Kind.ShouldNotBe(Behavior.Run);
        }
    }

    [Fact]
    public void Distances_and_durations()
    {
        var s = new BehaviorSelector(new Random(11));
        for (var i = 0; i < 5000; i++)
        {
            var c = Ctx(300, 250);
            var p = s.Next(c);
            var room = p.Direction < 0 ? c.RoomLeftArt : c.RoomRightArt;
            switch (p.Kind)
            {
                case Behavior.Walk:
                    p.DistanceArt.ShouldBeInRange(40, Math.Min(400, room));
                    p.Duration.TotalSeconds.ShouldBe(p.DistanceArt / 45, 1e-6);
                    break;
                case Behavior.Run:
                    p.DistanceArt.ShouldBeInRange(100, Math.Min(600, room));
                    p.Duration.TotalSeconds.ShouldBe(p.DistanceArt / 130, 1e-6);
                    break;
                case Behavior.Idle: p.Duration.TotalSeconds.ShouldBeInRange(2, 6); break;
                case Behavior.Sit: p.Duration.TotalSeconds.ShouldBeInRange(4, 10); break;
                case Behavior.Sleep: p.Duration.TotalSeconds.ShouldBeInRange(15, 40); break;
                case Behavior.Climb: p.Duration.TotalSeconds.ShouldBeInRange(2, 6); break;
                case Behavior.Jump:
                    p.Duration.ShouldBe(TimeSpan.Zero);
                    p.DistanceArt.ShouldBe(0);
                    Math.Abs(p.Direction).ShouldBe(1);
                    break;
            }
        }
    }

    [Fact]
    public void Walk_may_follow_walk_but_idle_may_not_follow_idle()
    {
        var s = new BehaviorSelector(new Random(21));
        var walkAfterWalk = false;
        for (var i = 0; i < 2000; i++)
        {
            walkAfterWalk |= s.Next(Ctx(prev: Behavior.Walk)).Kind == Behavior.Walk;
            s.Next(Ctx(prev: Behavior.Idle)).Kind.ShouldNotBe(Behavior.Idle);
        }
        walkAfterWalk.ShouldBeTrue();
    }

    [Fact]
    public void Same_seed_same_sequence()
    {
        var a = new BehaviorSelector(new Random(42));
        var b = new BehaviorSelector(new Random(42));
        for (var i = 0; i < 200; i++) a.Next(Ctx()).ShouldBe(b.Next(Ctx()));
    }
}
