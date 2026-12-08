using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class ShellWorkerTests
{
    private static ShellWorker Make(int cap = 2, int timeoutMs = 60, int hungMs = 400)
        => new("DesktopPet.Shell", cap, TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(hungMs), false);

    [Fact]
    public void Job_runs_on_a_named_background_STA_thread_that_is_not_the_caller()
    {
        using var w = Make();
        var r = w.Run(() => (
            Environment.CurrentManagedThreadId,
            Thread.CurrentThread.GetApartmentState(),
            Thread.CurrentThread.IsBackground,
            Thread.CurrentThread.Name));
        r.Failure.ShouldBe(ShellFailure.None);
        r.Value.CurrentManagedThreadId.ShouldNotBe(Environment.CurrentManagedThreadId);
        r.Value.Item2.ShouldBe(ApartmentState.STA);
        r.Value.Item3.ShouldBeTrue();
        r.Value.Item4.ShouldBe("DesktopPet.Shell");
    }

    [Fact]
    public void Thread_is_created_lazily()
    {
        using var w = Make();
        w.JobsEnqueued.ShouldBe(0);
        w.AbandonedCount.ShouldBe(0);
    }

    [Fact]
    public void Fast_job_returns_value()
    {
        using var w = Make();
        var r = w.Run(() => 42);
        r.Failure.ShouldBe(ShellFailure.None);
        r.Value.ShouldBe(42);
        w.JobsEnqueued.ShouldBe(1);
    }

    [Fact]
    public void Slow_job_times_out_and_following_call_times_out_without_a_new_job()
    {
        using var w = Make(timeoutMs: 50, hungMs: 5000);
        using var release = new ManualResetEventSlim(false);
        w.Run(() => { release.Wait(4000); return 1; }).Failure.ShouldBe(ShellFailure.Timeout);
        w.Run(() => 2).Failure.ShouldBe(ShellFailure.Timeout);
        w.JobsEnqueued.ShouldBe(1);
        w.AbandonedCount.ShouldBe(0);
        release.Set();
    }

    [Fact]
    public void Worker_recovers_when_the_slow_job_finishes()
    {
        using var w = Make(timeoutMs: 50, hungMs: 5000);
        using var release = new ManualResetEventSlim(false);
        w.Run(() => { release.Wait(4000); return 1; }).Failure.ShouldBe(ShellFailure.Timeout);
        release.Set();
        Thread.Sleep(150);
        var r = w.Run(() => 7);
        r.Failure.ShouldBe(ShellFailure.None);
        r.Value.ShouldBe(7);
    }

    [Fact]
    public void Hung_job_is_abandoned_and_a_new_thread_serves_the_next_run()
    {
        using var w = Make(timeoutMs: 30, hungMs: 120);
        using var release = new ManualResetEventSlim(false);
        w.Run(() => { release.Wait(4000); return 1; }).Failure.ShouldBe(ShellFailure.Timeout);
        Thread.Sleep(200);
        var r = w.Run(() => 9);
        w.AbandonedCount.ShouldBe(1);
        r.Failure.ShouldBe(ShellFailure.None);
        r.Value.ShouldBe(9);
        release.Set();
    }

    [Fact]
    public void After_the_cap_every_run_is_Abandoned_and_no_job_is_enqueued()
    {
        using var w = Make(cap: 2, timeoutMs: 30, hungMs: 100);
        using var release = new ManualResetEventSlim(false);
        w.Run(() => { release.Wait(4000); return 1; }).Failure.ShouldBe(ShellFailure.Timeout);
        Thread.Sleep(160);
        w.Run(() => { release.Wait(4000); return 2; }).Failure.ShouldBe(ShellFailure.Timeout);
        w.AbandonedCount.ShouldBe(1);
        Thread.Sleep(160);
        w.Run(() => 3).Failure.ShouldBe(ShellFailure.Abandoned);
        w.AbandonedCount.ShouldBe(2);
        var enq = w.JobsEnqueued;
        w.Run(() => 4).Failure.ShouldBe(ShellFailure.Abandoned);
        w.Run(() => 5).Failure.ShouldBe(ShellFailure.Abandoned);
        w.JobsEnqueued.ShouldBe(enq);
        release.Set();
    }

    [Fact]
    public void Throwing_job_returns_a_failure_and_the_worker_survives()
    {
        using var w = Make();
        var r = w.Run<int>(() => throw new InvalidOperationException("secret detail"));
        r.Failure.ShouldBe(ShellFailure.NotReady);
        w.Run(() => 5).Value.ShouldBe(5);
    }

    [Fact]
    public void Dispose_is_idempotent_and_later_runs_are_Abandoned()
    {
        var w = Make();
        w.Run(() => 1);
        w.Dispose();
        Should.NotThrow(() => w.Dispose());
        w.Run(() => 2).Failure.ShouldBe(ShellFailure.Abandoned);
    }

    [Fact]
    public void Dispose_does_not_block_on_a_hung_job()
    {
        var w = Make(timeoutMs: 30, hungMs: 5000);
        using var release = new ManualResetEventSlim(false);
        w.Run(() => { release.Wait(3000); return 1; }).Failure.ShouldBe(ShellFailure.Timeout);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        w.Dispose();
        sw.ElapsedMilliseconds.ShouldBeLessThan(1000);
        release.Set();
    }
}
