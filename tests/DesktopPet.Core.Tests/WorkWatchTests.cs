using DesktopPet.Core.Work;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>"React to how you work": activity rate, busy burst, reading mode, break nudge and the facade's gating.</summary>
public class WorkWatchTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);
    private static TimeSpan M(double minutes) => TimeSpan.FromMinutes(minutes);

    private static readonly WorkGates Normal = new(true, ActivityLevel.Normal);

    /// <summary>
    /// Drives a watch like the app does: a sample every <paramref name="step"/> seconds (200 ms while input is recent, as the
    /// input poll does, unless a fixed step is given), with input whenever <paramref name="input"/> says so.
    /// Returns every cue with the time it fired.
    /// </summary>
    private sealed class Driver
    {
        public readonly WorkWatch Watch = new();
        public WorkGates Gates = Normal;
        public double Now;
        public double LastInput = double.NegativeInfinity;
        public readonly List<(double At, WorkCue Cue)> Cues = new();

        public Driver(long window = 7)
        {
            Watch.NoteForeground(S(0), window);
        }

        public void Run(double seconds, Func<double, bool> input, double? step = null)
        {
            var end = Now + seconds;
            while (Now < end - 1e-9)
            {
                if (input(Now)) LastInput = Now;
                var idleS = double.IsNegativeInfinity(LastInput) ? 3600 : Now - LastInput;
                var cue = Watch.Sample(S(Now), (uint)Math.Round(idleS * 1000), Gates);
                if (cue != WorkCue.None) Cues.Add((Now, cue));
                Now += step ?? (idleS < 5 ? 0.2 : 15);
            }
        }

        public IEnumerable<double> When(WorkCue c) => Cues.Where(x => (x.Cue & c) != 0).Select(x => x.At);
    }

    private static bool Always(double _) => true;
    private static bool Never(double _) => false;

    /// <summary>Input in the first <paramref name="activeOf10"/> seconds of every 10.</summary>
    private static Func<double, bool> Duty(int activeOf10) => t => (t % 10) < activeOf10;

    // ------------------------------------------------------------------ activity rate

    [Fact]
    public void Rate_marks_the_second_of_the_last_input_and_counts_a_window()
    {
        var r = new ActivityRate();
        r.Observe(S(10.5), 0);
        r.Observe(S(12.2), 200);   // input at 12.0
        r.Observe(S(20), 3000);    // input at 17.0
        r.ActiveSeconds(S(20), S(15)).ShouldBe(3);
        r.ActiveSeconds(S(20), S(5)).ShouldBe(1);
        r.Fraction(S(20), S(10)).ShouldBe(0.2, 1e-9);
    }

    [Fact]
    public void Rate_forgets_seconds_older_than_its_capacity_and_ignores_far_past_input()
    {
        var r = new ActivityRate();
        r.Observe(S(5), 0);
        r.ActiveSeconds(S(5 + ActivityRate.Capacity + 1), S(ActivityRate.Capacity)).ShouldBe(0);
        r.Observe(S(1000), (uint)((ActivityRate.Capacity + 5) * 1000));
        r.ActiveSeconds(S(1000), S(ActivityRate.Capacity)).ShouldBe(0);
    }

    [Fact]
    public void Repeated_samples_in_one_second_count_once()
    {
        var r = new ActivityRate();
        for (var i = 0; i < 5; i++) r.Observe(S(30 + i * 0.2), 0);
        r.ActiveSeconds(S(31), S(10)).ShouldBe(1);
    }

    // ------------------------------------------------------------------ busy burst

    private static ActivityRate RateWithActiveSeconds(int count, int windowEnd)
    {
        var r = new ActivityRate();
        for (var i = 0; i < count; i++) r.Observe(S(windowEnd - i + 0.5), 0);
        return r;
    }

    [Theory]
    [InlineData(32, true)]   // 71 %
    [InlineData(31, false)]  // 68.9 %
    [InlineData(45, true)]
    [InlineData(10, false)]
    public void A_burst_starts_at_seventy_percent_of_the_last_45_seconds(int activeSeconds, bool starts)
    {
        var b = new BusyBurst();
        var u = b.Update(S(100.5), 0, RateWithActiveSeconds(activeSeconds, 100));
        u.Started.ShouldBe(starts);
        b.InBurst.ShouldBe(starts);
    }

    [Fact]
    public void A_burst_needs_recent_input_to_start()
    {
        var b = new BusyBurst();
        b.Update(S(100.5), 10_000, RateWithActiveSeconds(45, 100)).Started.ShouldBeFalse();
    }

    [Fact]
    public void Sustained_typing_excites_once_and_a_long_burst_ends_with_a_cheer_after_ten_quiet_seconds()
    {
        var d = new Driver();
        d.Run(180, Duty(9));
        d.When(WorkCue.Excited).Count().ShouldBe(1);
        var excitedAt = d.When(WorkCue.Excited).Single();
        excitedAt.ShouldBeGreaterThan(30);
        excitedAt.ShouldBeLessThan(46);
        d.Watch.InBurst.ShouldBeTrue();
        var stop = d.Now;
        d.Run(40, Never);
        var cheer = d.When(WorkCue.Cheer).ShouldHaveSingleItem();
        (cheer - stop).ShouldBeGreaterThanOrEqualTo(9.8);
        (cheer - stop).ShouldBeLessThan(26); // ~10 s, noticed at the next 15 s poll at worst
        d.Watch.InBurst.ShouldBeFalse();
    }

    [Fact]
    public void A_short_burst_ends_without_a_cheer()
    {
        var d = new Driver();
        d.Run(60, Always);
        d.When(WorkCue.Excited).ShouldHaveSingleItem();
        d.Run(60, Never);
        d.When(WorkCue.Cheer).ShouldBeEmpty();
        d.Watch.InBurst.ShouldBeFalse();
    }

    [Fact]
    public void Light_input_never_starts_a_burst()
    {
        var d = new Driver();
        d.Run(600, Duty(5));
        d.When(WorkCue.BusyStarted).ShouldBeEmpty();
    }

    [Fact]
    public void Excitement_and_cheer_have_cooldowns()
    {
        var d = new Driver();
        for (var i = 0; i < 5; i++)
        {
            d.Run(150, Always); // long burst
            d.Run(30, Never);   // ends: cheer candidate
        }
        // 5 bursts in about 15 minutes: excited twice (10 min apart), cheer once (15 min).
        d.When(WorkCue.BusyStarted).Count().ShouldBe(5);
        d.When(WorkCue.Excited).Count().ShouldBe(2);
        d.When(WorkCue.Cheer).Count().ShouldBe(1);
        var ex = d.When(WorkCue.Excited).ToList();
        (ex[1] - ex[0]).ShouldBeGreaterThanOrEqualTo(BusyBurst.ExcitedCooldown.TotalSeconds);
    }

    // ------------------------------------------------------------------ reading mode

    private static Func<double, bool> Every(double seconds) => t => t % seconds < 0.01 || (t % seconds) > seconds - 0.01;

    [Fact]
    public void Same_window_eight_minutes_with_sparse_input_gives_one_reading_nap()
    {
        var d = new Driver();
        d.Run(20 * 60, Every(30), step: 1);
        var nap = d.When(WorkCue.ReadingNap).ShouldHaveSingleItem();
        nap.ShouldBeGreaterThanOrEqualTo(ReadingDetector.Dwell.TotalSeconds);
        nap.ShouldBeLessThan(ReadingDetector.Dwell.TotalSeconds + 2);
    }

    [Fact]
    public void A_window_change_restarts_the_reading_timer()
    {
        var d = new Driver();
        d.Run(7 * 60, Every(30), step: 1);
        d.Watch.NoteForeground(S(d.Now), 99);
        var changed = d.Now;
        d.Run(7 * 60, Every(30), step: 1);
        d.When(WorkCue.ReadingNap).ShouldBeEmpty();
        d.Run(90, Every(30), step: 1);
        var nap = d.When(WorkCue.ReadingNap).ShouldHaveSingleItem();
        (nap - changed).ShouldBeGreaterThanOrEqualTo(ReadingDetector.Dwell.TotalSeconds);
    }

    [Fact]
    public void Dense_input_is_not_reading()
    {
        var d = new Driver();
        d.Run(10 * 60, Duty(3), step: 1); // 30 % of seconds
        d.When(WorkCue.ReadingNap).ShouldBeEmpty();
    }

    [Fact]
    public void No_input_at_all_is_away_not_reading()
    {
        var d = new Driver();
        d.Run(10 * 60, Never, step: 1);
        d.When(WorkCue.ReadingNap).ShouldBeEmpty();
    }

    [Fact]
    public void No_window_in_front_is_never_reading()
    {
        var d = new Driver(window: 0);
        d.Run(10 * 60, Every(30), step: 1);
        d.When(WorkCue.ReadingNap).ShouldBeEmpty();
    }

    [Fact]
    public void A_busy_burst_restarts_the_reading_stretch()
    {
        var d = new Driver();
        d.Run(6 * 60, Every(30), step: 1);
        d.Run(50, Always, step: 0.2);
        d.When(WorkCue.BusyStarted).ShouldHaveSingleItem();
        d.Run(5 * 60, Every(30), step: 1);
        d.When(WorkCue.ReadingNap).ShouldBeEmpty();
    }

    // ------------------------------------------------------------------ break nudge

    [Fact]
    public void Sixty_minutes_of_near_continuous_activity_nudges_once_then_not_for_two_hours()
    {
        var d = new Driver();
        d.Gates = new WorkGates(true, ActivityLevel.Calm); // no burst noise; the nudge runs on Calm too
        d.Run(4 * 3600, Every(60), step: 5);
        var nudges = d.When(WorkCue.BreakNudge).ToList();
        nudges.Count.ShouldBe(2);
        nudges[0].ShouldBeGreaterThanOrEqualTo(BreakNudge.Stretch.TotalSeconds);
        nudges[0].ShouldBeLessThan(BreakNudge.Stretch.TotalSeconds + 10);
        (nudges[1] - nudges[0]).ShouldBeGreaterThanOrEqualTo(BreakNudge.Cooldown.TotalSeconds);
    }

    [Fact]
    public void A_five_minute_break_resets_the_hour()
    {
        var d = new Driver();
        d.Gates = new WorkGates(true, ActivityLevel.Calm);
        d.Run(50 * 60, Every(60), step: 5);
        d.Run(5 * 60 + 10, Never, step: 5);
        var back = d.Now;
        d.Run(55 * 60, Every(60), step: 5);
        d.When(WorkCue.BreakNudge).ShouldBeEmpty();
        d.Run(10 * 60, Every(60), step: 5);
        (d.When(WorkCue.BreakNudge).ShouldHaveSingleItem() - back).ShouldBeGreaterThanOrEqualTo(BreakNudge.Stretch.TotalSeconds - 1);
    }

    [Fact]
    public void A_gap_in_samples_counts_as_a_break()
    {
        var b = new BreakNudge();
        for (var t = 0; t < 50 * 60; t += 10) b.Observe(S(t), 0).ShouldBeFalse();
        // hidden or locked for 6 minutes: no samples
        for (var t = 56 * 60; t < 100 * 60; t += 10) b.Observe(S(t), 0).ShouldBeFalse();
    }

    // ------------------------------------------------------------------ gating

    [Fact]
    public void Calm_skips_the_busy_burst_and_the_reading_nap()
    {
        var d = new Driver();
        d.Gates = new WorkGates(true, ActivityLevel.Calm);
        d.Run(180, Always);
        d.Run(30, Never);
        d.Run(10 * 60, Every(30), step: 1);
        d.When(WorkCue.BusyStarted | WorkCue.Excited | WorkCue.Cheer | WorkCue.ReadingNap).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ActivityLevel.Normal)]
    [InlineData(ActivityLevel.Chaotic)]
    public void Normal_and_chaotic_run_the_burst_and_the_reading_nap(ActivityLevel level)
    {
        var d = new Driver();
        d.Gates = new WorkGates(true, level);
        d.Run(180, Always);
        d.Run(30, Never);
        d.Run(10 * 60, Every(30), step: 1);
        d.When(WorkCue.Excited).ShouldNotBeEmpty();
        d.When(WorkCue.Cheer).ShouldNotBeEmpty();
        d.When(WorkCue.ReadingNap).ShouldNotBeEmpty();
    }

    [Fact]
    public void Off_gives_no_cue_at_all()
    {
        var d = new Driver();
        d.Gates = new WorkGates(false, ActivityLevel.Normal);
        d.Run(180, Always);
        d.Run(30, Never);
        d.Run(70 * 60, Every(30), step: 1);
        d.Cues.ShouldBeEmpty();
        d.Watch.Peek.Due(S(d.Now)).ShouldNotBeNull(); // the scheduler itself is pure; the app never asks it while off
    }

    [Fact]
    public void Turning_off_forgets_everything_so_nothing_fires_right_after_turning_on_again()
    {
        var d = new Driver();
        d.Gates = new WorkGates(true, ActivityLevel.Calm);
        d.Run(59 * 60, Every(60), step: 5);
        d.Gates = new WorkGates(false, ActivityLevel.Calm);
        d.Run(10, Every(60), step: 5);
        d.Gates = new WorkGates(true, ActivityLevel.Calm);
        d.Run(30 * 60, Every(60), step: 5);
        d.When(WorkCue.BreakNudge).ShouldBeEmpty();
    }

    [Fact]
    public void Evaluation_runs_at_most_once_a_second()
    {
        var w = new WorkWatch();
        w.NoteForeground(S(0), 7);
        var cues = 0;
        // 45 s of input at 50 ms samples: the burst fires once, on an evaluation tick.
        for (var t = 0.0; t < 60; t += 0.05) if (w.Sample(S(t), 0, Normal) != WorkCue.None) cues++;
        cues.ShouldBe(1);
    }

    [Fact]
    public void A_long_sampling_gap_drops_a_running_burst_without_a_cheer()
    {
        var d = new Driver();
        d.Run(150, Always);
        d.Watch.InBurst.ShouldBeTrue();
        d.Now += 120; // hidden: no samples
        d.Run(30, Never);
        d.When(WorkCue.Cheer).ShouldBeEmpty();
    }
}

/// <summary>Peek scheduling, peek spots and the one-pet choice.</summary>
public class PeekTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void A_window_must_stay_in_front_for_the_dwell()
    {
        var p = new PeekScheduler();
        p.NoteForeground(S(0), 5);
        p.Due(S(19)).ShouldBeNull();
        p.Due(S(20)).ShouldBe(5L);
    }

    [Fact]
    public void Rapid_switching_never_makes_a_peek_due()
    {
        var p = new PeekScheduler();
        for (var t = 0; t < 600; t += 3)
        {
            p.NoteForeground(S(t), 1 + (t / 3) % 4); // Alt-Tab through four windows every 3 s
            p.Due(S(t + 2)).ShouldBeNull();
        }
    }

    [Fact]
    public void The_same_window_is_peeked_at_most_once_per_five_minutes_even_after_switching_back()
    {
        var p = new PeekScheduler();
        p.NoteForeground(S(0), 5);
        p.Due(S(30)).ShouldBe(5L);
        p.MarkDone(S(30), 5);
        p.NoteForeground(S(40), 6);
        p.NoteForeground(S(41), 5);  // back again
        p.Due(S(200)).ShouldBeNull(); // 170 s after the peek
        p.Due(S(329)).ShouldBeNull();
        p.Due(S(330)).ShouldBe(5L);
    }

    [Fact]
    public void Two_peeks_are_at_least_the_global_gap_apart()
    {
        var p = new PeekScheduler();
        p.NoteForeground(S(0), 5);
        p.MarkDone(S(30), 5);
        p.NoteForeground(S(31), 6);
        p.Due(S(60)).ShouldBeNull();
        p.Due(S(30 + PeekScheduler.GlobalGap.TotalSeconds)).ShouldBe(6L);
    }

    [Fact]
    public void No_ordinary_window_in_front_means_no_peek()
    {
        var p = new PeekScheduler();
        p.NoteForeground(S(0), 0);
        p.Due(S(100)).ShouldBeNull();
    }

    private static readonly PxRect Area = new(0, 0, 1920, 1032);

    [Fact]
    public void Top_edge_comes_first_at_the_window_centre()
    {
        var win = new PxRect(400, 300, 1200, 900);
        var segs = new[] { new SurfaceSegment(9, 400, 1200, 300) };
        var c = PeekPlanner.Candidates(win, 9, MovementMode.Platform, segs, new[] { Area }, 64, 48);
        c[0].Kind.ShouldBe(PeekKind.TopEdge);
        c[0].Cx.ShouldBe(800);
        c[0].FeetY.ShouldBe(300);
        c[0].SurfaceId.ShouldBe(9L);
        c.Last().Kind.ShouldBe(PeekKind.Below);
        c.Last().SurfaceId.ShouldBeNull();
        c.Last().FeetY.ShouldBe(1032);
    }

    [Fact]
    public void A_partly_covered_top_edge_uses_the_visible_piece_nearest_the_centre()
    {
        var win = new PxRect(400, 300, 1200, 900);
        var segs = new[] { new SurfaceSegment(9, 400, 600, 300), new SurfaceSegment(9, 1000, 1200, 300) };
        var c = PeekPlanner.Candidates(win, 9, MovementMode.Platform, segs, new[] { Area }, 64, 48);
        c[0].Kind.ShouldBe(PeekKind.TopEdge);
        c[0].Cx.ShouldBe(576); // inside 400..600, the body (48) fully on it, nearest to 800
        c[0].Face.ShouldBe(1);
    }

    [Fact]
    public void A_maximized_window_has_no_top_edge_so_the_pet_sits_below_it_on_the_taskbar_and_looks_up()
    {
        var win = new PxRect(0, 0, 1920, 1032);
        var c = PeekPlanner.Candidates(win, 9, MovementMode.Platform, Array.Empty<SurfaceSegment>(), new[] { Area }, 64, 48);
        var only = c.ShouldHaveSingleItem();
        only.Kind.ShouldBe(PeekKind.Below);
        only.FeetY.ShouldBe(1032);
        only.Cx.ShouldBe(960);
        only.Face.ShouldBe(0);
    }

    [Fact]
    public void Surfaces_under_the_centre_are_offered_nearest_first_then_the_floor()
    {
        var win = new PxRect(600, 100, 1000, 400);
        var segs = new[]
        {
            new SurfaceSegment(2, 500, 1500, 800),
            new SurfaceSegment(3, 700, 900, 500),
            new SurfaceSegment(4, 0, 300, 450),   // not under the centre
            new SurfaceSegment(5, 600, 1000, 50), // above the window
        };
        var c = PeekPlanner.Candidates(win, 9, MovementMode.Platform, segs, new[] { Area }, 64, 48);
        c.Select(s => s.SurfaceId).ShouldBe(new long?[] { 3, 2, null });
        c.ShouldAllBe(s => s.Kind == PeekKind.Below);
    }

    [Fact]
    public void Whole_desktop_settles_just_outside_the_top_left_corner()
    {
        var win = new PxRect(400, 300, 1200, 900);
        var c = PeekPlanner.Candidates(win, 9, MovementMode.FreeRoam, new[] { new SurfaceSegment(9, 400, 1200, 300) }, new[] { Area }, 64, 48);
        var s = c.ShouldHaveSingleItem();
        s.Kind.ShouldBe(PeekKind.Corner);
        s.Cx.ShouldBe(368);
        s.FeetY.ShouldBe(300);
        s.SurfaceId.ShouldBeNull();
        s.Face.ShouldBe(1);
    }

    [Fact]
    public void Whole_desktop_corner_is_clamped_into_the_work_area()
    {
        var c = PeekPlanner.Candidates(new PxRect(-5, 10, 900, 700), 9, MovementMode.FreeRoam, Array.Empty<SurfaceSegment>(), new[] { Area }, 64, 48);
        var s = c.ShouldHaveSingleItem();
        s.Cx.ShouldBe(32);
        s.FeetY.ShouldBe(64);
    }

    [Fact]
    public void A_window_off_every_work_area_gives_no_spot()
    {
        PeekPlanner.Candidates(new PxRect(5000, 0, 5500, 300), 9, MovementMode.FreeRoam, Array.Empty<SurfaceSegment>(), new[] { Area }, 64, 48)
            .ShouldBeEmpty();
        PeekPlanner.Candidates(new PxRect(0, 0, 0, 0), 9, MovementMode.Platform, Array.Empty<SurfaceSegment>(), new[] { Area }, 64, 48)
            .ShouldBeEmpty();
    }

    [Fact]
    public void The_pet_resting_longest_is_chosen_and_none_when_nobody_rests()
    {
        WorkPetPicker.LongestResting(new (int, TimeSpan?)[] { (0, S(50)), (1, S(10)), (2, S(30)) }).ShouldBe(1);
        WorkPetPicker.LongestResting(new (int, TimeSpan?)[] { (0, null), (1, null) }).ShouldBeNull();
        WorkPetPicker.LongestResting(new (int, TimeSpan?)[] { (0, null), (2, S(99)) }).ShouldBe(2);
        WorkPetPicker.LongestResting(new (int, TimeSpan?)[] { (3, S(5)), (4, S(5)) }).ShouldBe(3);
        WorkPetPicker.LongestResting(Array.Empty<(int, TimeSpan?)>()).ShouldBeNull();
    }
}
