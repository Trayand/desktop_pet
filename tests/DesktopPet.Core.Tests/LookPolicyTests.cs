using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class LookPolicyTests
{
    private static TimeSpan T(double s) => TimeSpan.FromSeconds(s);

    private static LookInputs In(double dx, int facing, bool look = true, bool expr = true, bool awake = true, bool calm = false)
        => new(dx, look, expr, awake, calm, facing);

    [Fact]
    public void Gates_closed_return_nothing_and_do_not_consume_allowances()
    {
        var p = new LookPolicy();
        p.Evaluate(In(400, -1, look: false), T(0)).ShouldBe(default);
        p.Evaluate(In(400, -1, expr: false), T(0)).ShouldBe(default);
        p.Evaluate(In(400, -1, awake: false), T(0)).ShouldBe(default);
        p.Evaluate(In(400, -1, calm: true), T(0)).ShouldBe(default);
        // Same instant, gates open: allowances are untouched.
        p.Evaluate(In(400, -1), T(0)).ShouldBe(new LookDecision(1, true));
    }

    [Fact]
    public void Cadence_is_five_hundred_ms()
    {
        var p = new LookPolicy();
        p.Evaluate(In(400, -1), T(0)).Face.ShouldBe(1);
        p.Evaluate(In(400, -1), T(0.1)).ShouldBe(default);
        p.Evaluate(In(400, -1), T(0.5)).Face.ShouldBe(1);
    }

    [Fact]
    public void Dead_zone_and_same_side_do_nothing()
    {
        var p = new LookPolicy();
        p.Evaluate(In(150, -1), T(0)).Face.ShouldBe(0);
        p.Evaluate(In(-150, 1), T(1)).Face.ShouldBe(0);
        p.Evaluate(In(0, -1), T(2)).Face.ShouldBe(0);
        p.Evaluate(In(-151, -1), T(3)).Face.ShouldBe(0);
        p.Evaluate(In(151, -1), T(4)).Face.ShouldBe(1);
    }

    [Fact]
    public void Oscillation_inside_the_dead_zone_never_flips()
    {
        var p = new LookPolicy();
        var facing = -1;
        for (var i = 0; i < 40; i++)
        {
            var d = p.Evaluate(In(i % 2 == 0 ? 140 : -140, facing), T(i));
            d.Face.ShouldBe(0);
        }
    }

    [Fact]
    public void Wide_oscillation_flips_on_each_crossing_never_faster_than_cadence()
    {
        var p = new LookPolicy();
        var facing = -1;
        var flips = 0;
        TimeSpan? last = null;
        for (var i = 0; i < 40; i++)
        {
            var now = T(i * 0.1);
            var d = p.Evaluate(In(i % 10 < 5 ? 200 : -200, facing), now);
            if (d.Face != 0)
            {
                flips++;
                facing = d.Face;
                if (last is { } l) (now - l).TotalMilliseconds.ShouldBeGreaterThanOrEqualTo(LookPolicy.EvaluateEveryMs);
                last = now;
            }
        }
        flips.ShouldBeGreaterThan(1);
    }

    [Fact]
    public void Glance_only_on_flip_and_once_per_eight_seconds()
    {
        var p = new LookPolicy();
        p.Evaluate(In(400, 0), T(0)).ShouldBe(new LookDecision(1, true));
        p.Evaluate(In(-400, 1), T(1)).ShouldBe(new LookDecision(-1, false));
        p.Evaluate(In(400, -1), T(7.9)).ShouldBe(new LookDecision(1, false));
        p.Evaluate(In(-400, 1), T(8.4)).ShouldBe(new LookDecision(-1, true));
    }

    [Fact]
    public void Reset_clears_clocks()
    {
        var p = new LookPolicy();
        p.Evaluate(In(400, -1), T(0)).Glance.ShouldBeTrue();
        p.Evaluate(In(400, -1), T(0.1)).ShouldBe(default);
        p.Reset();
        p.Evaluate(In(400, -1), T(0.2)).ShouldBe(new LookDecision(1, true));
    }
}
