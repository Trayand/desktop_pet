using DesktopPet.Core.Expression;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class FidgetSchedulerTests
{
    private static TimeSpan S(double v) => TimeSpan.FromSeconds(v);
    private static readonly string[] All = { "fidget_look", "fidget_yawn", "fidget_stretch", "fidget_tail" };

    [Fact]
    public void Until_next_is_null_before_reset()
        => new FidgetScheduler(new Random(1)).UntilNext(S(5)).ShouldBeNull();

    [Fact]
    public void Reset_schedules_within_20_to_60_seconds()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var f = new FidgetScheduler(new Random(seed));
            f.Reset(S(100));
            var u = f.UntilNext(S(100))!.Value;
            u.ShouldBeGreaterThanOrEqualTo(S(FidgetScheduler.MinIntervalSeconds));
            u.ShouldBeLessThanOrEqualTo(S(FidgetScheduler.MaxIntervalSeconds));
        }
        FidgetScheduler.MinIntervalSeconds.ShouldBe(20);
        FidgetScheduler.MaxIntervalSeconds.ShouldBe(60);
    }

    [Fact]
    public void Until_next_never_negative()
    {
        var f = new FidgetScheduler(new Random(1));
        f.Reset(S(0));
        f.UntilNext(S(1000)).ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Try_start_before_due_returns_null_and_after_due_returns_a_name()
    {
        var f = new FidgetScheduler(new Random(3));
        f.Reset(S(0));
        f.TryStart(S(19), true, true, All).ShouldBeNull();
        var name = f.TryStart(S(60), true, true, All);
        name.ShouldNotBeNull();
        All.ShouldContain(name);
        f.UntilNext(S(60))!.Value.ShouldBeGreaterThanOrEqualTo(S(20));
    }

    [Fact]
    public void Ineligible_state_returns_null_and_keeps_due_time()
    {
        var f = new FidgetScheduler(new Random(3));
        f.Reset(S(0));
        f.TryStart(S(100), false, true, All).ShouldBeNull();
        f.TryStart(S(100), true, false, All).ShouldBeNull();
        f.UntilNext(S(100)).ShouldBe(TimeSpan.Zero);
        f.TryStart(S(100), true, true, All).ShouldNotBeNull();
    }

    [Fact]
    public void Never_the_same_fidget_twice_in_a_row()
    {
        var f = new FidgetScheduler(new Random(7));
        f.Reset(S(0));
        string? prev = null;
        double t = 0;
        for (int i = 0; i < 200; i++)
        {
            t += 61;
            var n = f.TryStart(S(t), true, true, All);
            n.ShouldNotBeNull();
            n.ShouldNotBe(prev);
            prev = n;
        }
    }

    [Fact]
    public void Single_available_fidget_may_repeat()
    {
        var f = new FidgetScheduler(new Random(7));
        f.Reset(S(0));
        f.TryStart(S(61), true, true, new[] { "fidget_look" }).ShouldBe("fidget_look");
        f.TryStart(S(130), true, true, new[] { "fidget_look" }).ShouldBe("fidget_look");
    }

    [Fact]
    public void Empty_list_returns_null_and_reschedules()
    {
        var f = new FidgetScheduler(new Random(2));
        f.Reset(S(0));
        f.TryStart(S(70), true, true, Array.Empty<string>()).ShouldBeNull();
        f.UntilNext(S(70))!.Value.ShouldBeGreaterThanOrEqualTo(S(20));
    }

    [Fact]
    public void Same_seed_repeats_sequence()
    {
        List<string?> Run()
        {
            var f = new FidgetScheduler(new Random(42));
            f.Reset(S(0));
            var r = new List<string?>();
            for (int t = 1; t <= 600; t++) r.Add(f.TryStart(S(t), true, true, All));
            return r;
        }
        Run().ShouldBe(Run());
    }

    [Fact]
    public void Ten_minutes_starts_between_10_and_30_fidgets()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var f = new FidgetScheduler(new Random(seed));
            f.Reset(S(0));
            int n = 0;
            for (int t = 1; t <= 600; t++)
                if (f.TryStart(S(t), true, true, All) is not null) n++;
            n.ShouldBeInRange(10, 30);
        }
    }
}
