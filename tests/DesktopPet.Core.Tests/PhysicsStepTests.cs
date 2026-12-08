using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PhysicsStepTests
{
    private const int W = 48;
    private const int S = 64;
    private const double H = 1.0 / 120.0;

    internal static WorldGeometry Flat() => TestLayouts.Wg(new PxRect(0, 0, 1920, 1032));
    internal static WorldGeometry Tall() => TestLayouts.Wg(new PxRect(0, 0, 1920, 4000));

    internal static PetSimulation Sim(WorldGeometry w, double scale = 1, PhysicsTuning? t = null) =>
        new(t ?? PhysicsTuning.Default, w, scale, (int)(S * scale), (int)(W * scale));

    [Fact]
    public void Substep_accumulator_and_clamp()
    {
        var s = Sim(Flat());
        s.Place(960, 500);
        s.Step(0.016).Substeps.ShouldBe(1);
        s.Step(0).Substeps.ShouldBe(0);
        var s2 = Sim(Flat());
        s2.Place(960, 500);
        s2.Step(0.05).Substeps.ShouldBe(6);
        var s3 = Sim(Flat());
        s3.Place(960, 500);
        s3.Step(1.0).Substeps.ShouldBe(6);
        s3.Step(0.016).Substeps.ShouldBe(1);
    }

    [Fact]
    public void Drop_lands_exactly_on_floor_with_one_landed_event()
    {
        var s = Sim(Flat());
        s.Place(960, 500);
        s.State.ShouldBe(MotionState.Airborne);
        var landed = 0;
        for (var i = 0; i < 600 && s.State != MotionState.Grounded; i++)
        {
            var r = s.Step(H);
            if (r.Events.HasFlag(SimEvents.Landed)) landed++;
        }
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(1032);
        s.Vy.ShouldBe(0);
        landed.ShouldBe(1);
    }

    [Fact]
    public void Place_on_floor_is_grounded_with_no_events()
    {
        var s = Sim(Flat());
        s.Place(960, 1032);
        s.State.ShouldBe(MotionState.Grounded);
        s.Step(0.05).Events.ShouldBe(SimEvents.None);
        s.State.ShouldBe(MotionState.Grounded);
    }

    [Fact]
    public void Free_fall_reaches_terminal_and_never_exceeds_it()
    {
        var s = Sim(Tall());
        s.Place(960, 64);
        var max = 0.0;
        for (var i = 0; i < 400; i++)
        {
            s.Step(H);
            max = Math.Max(max, s.Vy);
        }
        max.ShouldBe(1500);
    }

    [Fact]
    public void Terminal_fall_bounces_three_times_then_lands()
    {
        var s = Sim(Tall());
        s.Place(960, 64);
        int bounced = 0, landed = 0;
        for (var i = 0; i < 6000 && landed == 0; i++)
        {
            var r = s.Step(H);
            if (r.Events.HasFlag(SimEvents.Bounced)) bounced++;
            if (r.Events.HasFlag(SimEvents.Landed)) landed++;
        }
        bounced.ShouldBe(3);
        landed.ShouldBe(1);
    }

    [Fact]
    public void High_restitution_is_capped_at_four_bounces()
    {
        var s = Sim(Tall(), 1, PhysicsTuning.Default with { FloorRestitution = 0.9 });
        s.Place(960, 64);
        int bounced = 0, landed = 0;
        for (var i = 0; i < 20000 && landed == 0; i++)
        {
            var r = s.Step(H);
            if (r.Events.HasFlag(SimEvents.Bounced)) bounced++;
            if (r.Events.HasFlag(SimEvents.Landed)) landed++;
        }
        bounced.ShouldBeLessThanOrEqualTo(4);
        landed.ShouldBe(1);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.0)]
    public void Jump_apex_and_air_time(double scale)
    {
        var s = Sim(Flat(), scale);
        s.Place(960, 1032);
        s.Jump(1).ShouldBeTrue();
        s.Vx.ShouldBe(150 * scale);
        var apex = 0.0;
        var steps = 0;
        var bounced = false;
        var landed = false;
        while (!landed && steps < 2000)
        {
            var r = s.Step(H);
            steps++;
            apex = Math.Max(apex, 1032 - s.FeetY);
            bounced |= r.Events.HasFlag(SimEvents.Bounced);
            landed |= r.Events.HasFlag(SimEvents.Landed);
        }
        landed.ShouldBeTrue();
        bounced.ShouldBeFalse();
        // Semi-implicit Euler with a 1/120 s step under-shoots the analytic 81 px apex by about 2.25 px.
        (apex / scale).ShouldBe(81, 2.5);
        (steps * H).ShouldBe(0.6, 0.02);
    }

    [Fact]
    public void Jump_while_airborne_is_rejected()
    {
        var s = Sim(Flat());
        s.Place(960, 500);
        s.Jump(1).ShouldBeFalse();
    }

    [Fact]
    public void Friction_decays_and_stops_below_threshold()
    {
        var s = Sim(Flat());
        s.Place(960, 1032 - 0.5);
        s.Release(100, 0, false);
        for (var i = 0; i < 20 && s.State != MotionState.Grounded; i++) s.Step(H);
        s.State.ShouldBe(MotionState.Grounded);
        var v0 = s.Vx;
        v0.ShouldBe(100, 0.001);
        for (var i = 0; i < 12; i++) s.Step(H);
        s.Vx.ShouldBe(v0 * Math.Exp(-6 * 12 * H), 0.001);
        for (var i = 0; i < 100; i++) s.Step(H);
        s.Vx.ShouldBe(0);
    }

    [Fact]
    public void Walk_intent_skips_friction()
    {
        var s = Sim(Flat(), 2);
        s.Place(960, 1032);
        s.SetWalkIntent(45);
        for (var i = 0; i < 30; i++) s.Step(H);
        s.Vx.ShouldBe(90);
    }

    [Fact]
    public void Hold_freezes_motion_and_release_throws()
    {
        var s = Sim(Flat(), 2);
        s.Place(960, 500);
        s.BeginHold();
        s.Vx.ShouldBe(0);
        s.Step(0.05).Substeps.ShouldBe(0);
        s.FeetY.ShouldBe(500);
        s.SetHeldFeet(100, 50);
        s.Cx.ShouldBe(100);
        s.FeetY.ShouldBe(50);
        s.Release(300, -200, true);
        s.State.ShouldBe(MotionState.Airborne);
        s.Thrown.ShouldBeTrue();
        s.Vx.ShouldBe(600);
        s.Vy.ShouldBe(-400);
    }

    [Fact]
    public void SetScale_keeps_position_and_rescales_velocity()
    {
        var s = Sim(Flat());
        s.Place(960, 500);
        s.Release(100, -50, false);
        s.SetScale(2, 128, 96);
        s.Cx.ShouldBe(960);
        s.FeetY.ShouldBe(500);
        s.Vx.ShouldBe(200);
        s.Vy.ShouldBe(-100);
        s.Scale.ShouldBe(2);
    }

    [Fact]
    public void Freeze_blocks_steps_and_unfreeze_restores_state()
    {
        var s = Sim(Flat());
        s.Place(960, 500);
        s.Freeze(true);
        s.State.ShouldBe(MotionState.Frozen);
        s.Step(0.05).Substeps.ShouldBe(0);
        s.FeetY.ShouldBe(500);
        s.Freeze(false);
        s.State.ShouldBe(MotionState.Airborne);

        var g = Sim(Flat());
        g.Place(960, 1032);
        g.Freeze(true);
        g.Freeze(false);
        g.State.ShouldBe(MotionState.Grounded);
        g.Step(0.016).Events.ShouldBe(SimEvents.None);
    }

    [Fact]
    public void Support_loss_after_world_change_falls_and_lands()
    {
        var s = Sim(Flat());
        s.Place(960, 1032);
        s.SetWorld(TestLayouts.Wg(new PxRect(0, 0, 1920, 1132)));
        var r = s.Step(H);
        r.Events.HasFlag(SimEvents.FellOff).ShouldBeTrue();
        s.State.ShouldBe(MotionState.Airborne);
        for (var i = 0; i < 600 && s.State != MotionState.Grounded; i++) s.Step(H);
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(1132);
    }

    [Fact]
    public void Terminal_speed_cannot_tunnel_half_a_body()
    {
        var t = PhysicsTuning.Default;
        (t.TerminalVyArt * t.SubStepSeconds).ShouldBeLessThan(W / 2.0);
    }

    [Fact]
    public void Same_dt_sequence_is_deterministic()
    {
        var a = Sim(Flat());
        var b = Sim(Flat());
        a.Place(300, 100);
        b.Place(300, 100);
        a.Release(200, -300, true);
        b.Release(200, -300, true);
        double[] dts = [0.016, 0.017, 0.05, 0.003, 0.016, 0.1];
        for (var i = 0; i < 100; i++)
        {
            a.Step(dts[i % dts.Length]);
            b.Step(dts[i % dts.Length]);
        }
        a.Cx.ShouldBe(b.Cx);
        a.FeetY.ShouldBe(b.FeetY);
    }

    [Fact]
    public void Non_finite_inputs_are_ignored()
    {
        var s = Sim(Flat());
        s.Place(960, 1032);
        s.Place(double.NaN, 5);
        s.Cx.ShouldBe(960);
        s.Release(double.PositiveInfinity, double.NaN, false);
        double.IsFinite(s.Vx).ShouldBeTrue();
        double.IsFinite(s.Vy).ShouldBeTrue();
    }
}
