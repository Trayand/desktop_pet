using DesktopPet.Core.Expression;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class ClipSequencerTests
{
    private static TimeSpan S(double v) => TimeSpan.FromSeconds(v);

    private static (int FrameCount, double Fps) Info(string name) => name switch
    {
        "jump_ant" => (2, 12),
        "jump" => (4, 8),
        "land" => (3, 10),
        "idle" => (3, 6),
        "zero" => (0, 0),
        "badfps" => (4, double.NaN),
        _ => (0, 0),
    };

    private static IReadOnlyList<ClipStep> JumpPlan() => new[]
    {
        new ClipStep("jump_ant", 0.12, FitToDuration: true),
        new ClipStep("jump", 0.4),
    };

    [Fact]
    public void Start_is_first_frame_of_first_step()
    {
        var p = ClipSequencer.At(JumpPlan(), S(0), Info);
        p.Animation.ShouldBe("jump_ant");
        p.Index.ShouldBe(0);
        p.Finished.ShouldBeFalse();
    }

    [Fact]
    public void Fit_to_duration_shows_second_frame_at_0_07()
    {
        var p = ClipSequencer.At(JumpPlan(), S(0.07), Info);
        p.Animation.ShouldBe("jump_ant");
        p.Index.ShouldBe(1);
    }

    [Fact]
    public void Second_step_starts_at_0_12()
    {
        var p = ClipSequencer.At(JumpPlan(), S(0.12), Info);
        p.Animation.ShouldBe("jump");
        p.Index.ShouldBe(0);
    }

    [Fact]
    public void Sixty_hz_sweep_is_monotonic_and_skips_nothing()
    {
        var steps = JumpPlan();
        var end = ClipSequencer.TotalDuration(steps) + S(1);
        var seen = new HashSet<(int, int)>();
        (int step, int frame) prev = (0, 0);
        for (long k = 0; k * (double)TimeSpan.TicksPerSecond / 60 <= end.Ticks; k++)
        {
            var p = ClipSequencer.At(steps, TimeSpan.FromTicks((long)(k * (double)TimeSpan.TicksPerSecond / 60)), Info);
            int step = p.Animation == "jump_ant" ? 0 : 1;
            (step, p.Index).ShouldBeGreaterThanOrEqualTo(prev);
            prev = (step, p.Index);
            seen.Add(prev);
        }
        seen.ShouldContain((0, 0));
        seen.ShouldContain((0, 1));
        for (int f = 0; f < 4; f++) seen.ShouldContain((1, f));
    }

    [Fact]
    public void Past_total_holds_last_frame_finished()
    {
        var steps = JumpPlan();
        var p = ClipSequencer.At(steps, ClipSequencer.TotalDuration(steps) + S(5), Info);
        p.Animation.ShouldBe("jump");
        p.Index.ShouldBe(3);
        p.Finished.ShouldBeTrue();
        p.UntilNext.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Loop_step_repeats_frames_until_seconds_elapse()
    {
        var steps = new[] { new ClipStep("idle", 1.0, Loop: true), new ClipStep("land", 0.3, FitToDuration: true) };
        ClipSequencer.At(steps, S(0.0), Info).Index.ShouldBe(0);
        ClipSequencer.At(steps, S(0.6), Info).Index.ShouldBe(0);   // 3 frames done, wrapped
        ClipSequencer.At(steps, S(0.7), Info).Index.ShouldBe(1);
        ClipSequencer.At(steps, S(0.7), Info).Animation.ShouldBe("idle");
        ClipSequencer.At(steps, S(1.05), Info).Animation.ShouldBe("land");
    }

    [Fact]
    public void Unknown_or_zero_frame_info_gives_one_frame_pose_without_throwing()
    {
        var steps = new[] { new ClipStep("nope", 0.3), new ClipStep("zero", 0.3), new ClipStep("badfps", 0.3) };
        foreach (var t in new[] { 0.0, 0.1, 0.4, 0.7, 5.0 })
        {
            var p = ClipSequencer.At(steps, S(t), Info);
            p.Index.ShouldBe(0);
        }
    }

    [Fact]
    public void Negative_elapsed_behaves_as_zero()
    {
        ClipSequencer.At(JumpPlan(), S(-3), Info).ShouldBe(ClipSequencer.At(JumpPlan(), S(0), Info));
    }

    [Fact]
    public void Until_next_never_exceeds_time_left_in_step()
    {
        var steps = new[] { new ClipStep("land", 0.5, FitToDuration: true) };
        var p = ClipSequencer.At(steps, S(0.49), Info);
        p.UntilNext.ShouldBeLessThanOrEqualTo(S(0.01) + TimeSpan.FromTicks(1));
        p.UntilNext.ShouldBeGreaterThan(TimeSpan.Zero);
    }

    [Fact]
    public void Empty_plan_is_finished_and_does_not_throw()
    {
        var p = ClipSequencer.At(Array.Empty<ClipStep>(), S(1), Info);
        p.Finished.ShouldBeTrue();
        ClipSequencer.TotalDuration(Array.Empty<ClipStep>()).ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Plans_have_literal_durations()
    {
        var land = ClipPlans.Landing("land", 0.5);
        land.Count.ShouldBe(1);
        land[0].Seconds.ShouldBe(0.5);
        land[0].FitToDuration.ShouldBeTrue();

        var ant = ClipPlans.Anticipation("jump_ant", 0.12);
        ant.Count.ShouldBe(1);
        ant[0].Seconds.ShouldBe(0.12);

        ClipPlans.Turn("turn")[0].Seconds.ShouldBe(0.15);
        ClipPlans.Fidget("fidget_yawn", 3.0)[0].Seconds.ShouldBe(1.0);
        ClipPlans.Fidget("fidget_yawn", 0.6)[0].Seconds.ShouldBe(0.6);
    }
}
