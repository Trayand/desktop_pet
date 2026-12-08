using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class HeldSwingTests
{
    [Fact]
    public void Fresh_instance_is_settled_at_zero()
    {
        var s = new HeldSwing();
        s.OffsetPx.ShouldBe(0);
        s.IsSettled.ShouldBeTrue();
    }

    [Fact]
    public void Rightward_cursor_swings_negative_within_clamp()
    {
        var s = new HeldSwing();
        double min = 0;
        for (int i = 0; i < 19; i++) { s.Step(0.016, 1000, 64); min = Math.Min(min, s.OffsetPx); }
        s.OffsetPx.ShouldBeLessThan(0);
        min.ShouldBeGreaterThanOrEqualTo(-16.0 - 1e-9);
    }

    [Fact]
    public void Leftward_cursor_swings_positive_within_clamp()
    {
        var s = new HeldSwing();
        double max = 0;
        for (int i = 0; i < 19; i++) { s.Step(0.016, -1000, 64); max = Math.Max(max, s.OffsetPx); }
        s.OffsetPx.ShouldBeGreaterThan(0);
        max.ShouldBeLessThanOrEqualTo(16.0 + 1e-9);
    }

    [Fact]
    public void Returns_to_centre_with_underdamped_sway()
    {
        var s = new HeldSwing();
        for (int i = 0; i < 40; i++) s.Step(0.016, 1000, 64);
        s.OffsetPx.ShouldBeLessThan(-10);
        bool crossed = false;
        for (int i = 0; i < 188; i++)
        {
            s.Step(0.016, 0, 64);
            if (s.OffsetPx > 0) crossed = true;
        }
        crossed.ShouldBeTrue();
        Math.Abs(s.OffsetPx).ShouldBeLessThan(0.5);
        s.IsSettled.ShouldBeTrue();
    }

    [Fact]
    public void Large_dt_is_stable()
    {
        var s = new HeldSwing();
        for (int i = 0; i < 200; i++)
        {
            s.Step(0.05, i % 2 == 0 ? 1500 : -1500, 64);
            double.IsFinite(s.OffsetPx).ShouldBeTrue();
            Math.Abs(s.OffsetPx).ShouldBeLessThanOrEqualTo(16.0 + 1e-9);
        }
        for (int i = 0; i < 100; i++) s.Step(0.05, 0, 64);
        Math.Abs(s.OffsetPx).ShouldBeLessThan(0.5);
    }

    [Fact]
    public void FacingLeft_hysteresis_and_reset()
    {
        var s = new HeldSwing();
        for (int i = 0; i < 20; i++) s.Step(0.016, 1000, 64);
        s.FacingLeft.ShouldBeTrue();
        // decay through the dead band: stays true until offset > 2
        s.Reset();
        s.OffsetPx.ShouldBe(0);
        s.IsSettled.ShouldBeTrue();
        s.FacingLeft.ShouldBeTrue(); // unchanged in the dead band
        for (int i = 0; i < 20; i++) s.Step(0.016, -1000, 64);
        s.FacingLeft.ShouldBeFalse();
    }
}
