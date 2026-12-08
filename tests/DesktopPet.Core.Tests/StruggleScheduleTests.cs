using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class StruggleScheduleTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    private static (StruggleSchedule sch, double onset) Started(int seed)
    {
        var sch = new StruggleSchedule(new Random(seed));
        sch.Begin();
        sch.Update(S(0));
        return (sch, sch.UntilNextChange(S(0))!.Value.TotalSeconds);
    }

    [Fact]
    public void No_burst_before_1_5s_and_onset_in_range_for_many_seeds()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var (sch, onset) = Started(seed);
            onset.ShouldBeInRange(StruggleSchedule.OnsetMinS, StruggleSchedule.OnsetMaxS);
            sch.Update(S(1.4));
            sch.BurstActive.ShouldBeFalse();
            sch.Update(S(onset + 0.001));
            sch.BurstActive.ShouldBeTrue();
        }
    }

    [Fact]
    public void Burst_lasts_0_6s_then_pause_1_to_3s()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var (sch, onset) = Started(seed);
            sch.Update(S(onset + 0.59));
            sch.BurstActive.ShouldBeTrue();
            sch.Update(S(onset + 0.61));
            sch.BurstActive.ShouldBeFalse();
            var toNext = sch.UntilNextChange(S(onset + 0.61))!.Value.TotalSeconds;
            // pause measured from burst end (onset + 0.6)
            double pause = toNext + 0.01;
            pause.ShouldBeInRange(StruggleSchedule.PauseMinS - 1e-9, StruggleSchedule.PauseMaxS + 1e-9);
            sch.Update(S(onset + 0.6 + pause + 0.01));
            sch.BurstActive.ShouldBeTrue();
        }
    }

    [Fact]
    public void Intensity_ramps_to_one_over_six_seconds()
    {
        var sch = new StruggleSchedule(new Random(42));
        sch.Intensity(S(0)).ShouldBe(0);
        sch.Intensity(S(3)).ShouldBe(0.5, 1e-9);
        sch.Intensity(S(6)).ShouldBe(1, 1e-9);
        sch.Intensity(S(20)).ShouldBe(1, 1e-9);
    }

    [Fact]
    public void Jitter_is_zero_outside_burst_bounded_and_opposes_sign()
    {
        var (sch, onset) = Started(42);
        sch.Update(S(onset - 0.1));
        sch.JitterOffsetArt(S(onset - 0.1), 1).ShouldBe(0);

        double maxAbs = 0;
        double firstNonZeroPlus = 0, firstNonZeroMinus = 0;
        for (double dt = 0.001; dt < 0.59; dt += 0.001)
        {
            var held = S(onset + dt);
            sch.Update(held);
            double jp = sch.JitterOffsetArt(held, 1);
            double jm = sch.JitterOffsetArt(held, -1);
            Math.Abs(jp).ShouldBeLessThanOrEqualTo(StruggleSchedule.JitterAmpArt * sch.Intensity(held) + 1e-9);
            jm.ShouldBe(-jp, 1e-9);
            maxAbs = Math.Max(maxAbs, Math.Abs(jp));
            if (firstNonZeroPlus == 0 && Math.Abs(jp) > 1e-6) { firstNonZeroPlus = jp; firstNonZeroMinus = jm; }
        }
        maxAbs.ShouldBeGreaterThan(0);
        firstNonZeroPlus.ShouldBeLessThan(0); // opposeSign +1 gives the negative lobe first
        firstNonZeroMinus.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Jitter_zero_crossings_every_about_41_7_ms()
    {
        var (sch, onset) = Started(7);
        int crossings = 0;
        double prev = 0;
        for (double dt = 0.0005; dt < 0.595; dt += 0.0005)
        {
            var held = S(onset + dt);
            sch.Update(held);
            double j = sch.JitterOffsetArt(held, 1);
            if (prev != 0 && Math.Sign(j) != 0 && Math.Sign(j) != Math.Sign(prev)) crossings++;
            if (j != 0) prev = j;
        }
        // 0.6 s at 12 Hz = 7.2 cycles -> about 14 half-cycle crossings
        crossings.ShouldBeInRange(13, 14);
    }

    [Fact]
    public void Mirror_alternates_every_80ms_during_burst_only()
    {
        var (sch, onset) = Started(42);
        sch.Update(S(onset - 0.05));
        sch.MirrorFlipped(S(onset - 0.05)).ShouldBeFalse();

        bool[] expected = { false, true, false, true };
        for (int slot = 0; slot < 4; slot++)
        {
            var held = S(onset + slot * 0.08 + 0.04);
            sch.Update(held);
            sch.MirrorFlipped(held).ShouldBe(expected[slot]);
        }
        var after = S(onset + 0.7);
        sch.Update(after);
        sch.MirrorFlipped(after).ShouldBeFalse();
    }

    [Fact]
    public void UntilNextChange_tracks_start_end_and_next_start()
    {
        var (sch, onset) = Started(3);
        sch.UntilNextChange(S(0))!.Value.TotalSeconds.ShouldBe(onset, 1e-9);

        var inBurst = S(onset + 0.2);
        sch.Update(inBurst);
        sch.UntilNextChange(inBurst)!.Value.TotalSeconds.ShouldBe(0.4, 1e-9);

        var pause = S(onset + 0.7);
        sch.Update(pause);
        var d = sch.UntilNextChange(pause)!.Value.TotalSeconds;
        d.ShouldBeInRange(0.9 - 1e-9, 2.9 + 1e-9);
    }

    [Fact]
    public void Begin_resamples_and_clears()
    {
        var sch = new StruggleSchedule(new Random(1));
        sch.Begin();
        sch.Update(S(10));
        sch.Begin();
        sch.Update(S(0));
        sch.BurstActive.ShouldBeFalse();
        sch.UntilNextChange(S(0))!.Value.TotalSeconds.ShouldBeInRange(1.5, 3.0);
    }
}
