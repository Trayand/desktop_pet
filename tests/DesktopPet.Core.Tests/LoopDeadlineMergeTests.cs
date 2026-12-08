using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class LoopDeadlineMergeTests
{
    private sealed class Rig
    {
        public TimeSpan Now = TimeSpan.FromSeconds(10);
        public readonly List<TimeSpan?> Sent = new();
        public readonly LoopDeadlineMerge Merge;
        public Rig() => Merge = new LoopDeadlineMerge(w => Sent.Add(w), () => Now);
    }

    private static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);

    [Fact]
    public void Single_slot_flushes_immediately_outside_a_batch()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        a.Schedule(Ms(500));
        a.Schedule(null);
        r.Sent.ShouldBe(new TimeSpan?[] { Ms(500), null });
    }

    [Fact]
    public void Batch_sends_one_flush_with_the_minimum_and_nests()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        var b = r.Merge.CreateSlot();
        r.Merge.BeginBatch();
        r.Merge.BeginBatch();
        a.Schedule(Ms(300));
        b.Schedule(Ms(200));
        r.Merge.EndBatch();
        r.Sent.ShouldBeEmpty();
        r.Merge.EndBatch();
        r.Sent.ShouldBe(new TimeSpan?[] { Ms(200) });
    }

    [Fact]
    public void Empty_batch_sends_nothing_and_a_repeated_value_still_flushes_once()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        r.Merge.BeginBatch();
        r.Merge.EndBatch();
        r.Sent.ShouldBeEmpty();
        a.Schedule(Ms(100));
        r.Sent.Clear();
        r.Merge.BeginBatch();
        a.Schedule(Ms(100));
        r.Merge.EndBatch();
        r.Sent.ShouldBe(new TimeSpan?[] { Ms(100) });
    }

    [Fact]
    public void Null_slots_are_ignored_and_all_null_sends_null()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        var b = r.Merge.CreateSlot();
        a.Schedule(null);
        b.Schedule(Ms(400));
        r.Sent.Last().ShouldBe(Ms(400));
        b.Schedule(null);
        r.Sent.Last().ShouldBeNull();
    }

    [Fact]
    public void Deadlines_are_absolute_and_expired_sends_zero()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        var b = r.Merge.CreateSlot();
        a.Schedule(Ms(500));
        r.Now += Ms(300);
        b.Schedule(Ms(1000));
        r.Sent.Last().ShouldBe(Ms(200));
        r.Now += Ms(400);
        b.Schedule(Ms(1000));
        r.Sent.Last().ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Release_drops_the_deadline_reflushes_and_ignores_later_schedules()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        var b = r.Merge.CreateSlot();
        a.Schedule(Ms(100));
        b.Schedule(Ms(900));
        a.Release();
        r.Sent.Last().ShouldBe(Ms(900));
        var n = r.Sent.Count;
        a.Schedule(Ms(1));
        r.Sent.Count.ShouldBe(n);
    }

    [Fact]
    public void LastRequested_equals_the_last_sink_argument()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        r.Merge.LastRequested.ShouldBeNull();
        a.Schedule(Ms(70));
        r.Merge.LastRequested.ShouldBe(r.Sent.Last());
        a.Schedule(null);
        r.Merge.LastRequested.ShouldBeNull();
    }

    [Fact]
    public void ScheduleBatch_single_failing_pet_requests_one_retry_and_ends_the_batch()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        var boom = new InvalidOperationException("x");
        var failures = new List<Exception>();
        r.Merge.ScheduleBatch(new[] { (a, (Action)(() => throw boom)) }, failures.Add, LoopDeadlineMerge.RetryWait);
        failures.ShouldBe(new[] { (Exception)boom });
        r.Sent.ShouldBe(new TimeSpan?[] { Ms(100) });
        a.Schedule(Ms(5)); // not in a batch any more: flushes immediately
        r.Sent.Count.ShouldBe(2);
    }

    [Fact]
    public void ScheduleBatch_two_pets_isolates_the_failure_and_retry_still_runs_when_onFailure_throws()
    {
        var r = new Rig();
        var a = r.Merge.CreateSlot();
        var b = r.Merge.CreateSlot();
        var failures = new List<Exception>();
        r.Merge.ScheduleBatch(new[]
        {
            (a, (Action)(() => a.Schedule(Ms(40)))),
            (b, (Action)(() => throw new InvalidOperationException("b"))),
        }, failures.Add, LoopDeadlineMerge.RetryWait);
        failures.Count.ShouldBe(1);
        r.Sent.ShouldBe(new TimeSpan?[] { Ms(40) });
        b.Deadline.ShouldBe(r.Now + Ms(100));

        var r2 = new Rig();
        var c = r2.Merge.CreateSlot();
        Should.Throw<ApplicationException>(() => r2.Merge.ScheduleBatch(
            new[] { (c, (Action)(() => throw new InvalidOperationException("c"))) },
            _ => throw new ApplicationException("sink"), LoopDeadlineMerge.RetryWait));
        r2.Sent.ShouldBe(new TimeSpan?[] { Ms(100) });
        c.Schedule(Ms(1));
        r2.Sent.Count.ShouldBe(2); // EndBatch ran
    }

    [Fact]
    public void RetryWait_is_100_ms() => LoopDeadlineMerge.RetryWait.ShouldBe(Ms(100));
}
