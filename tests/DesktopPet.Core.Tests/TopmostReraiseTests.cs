using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class TopmostReraiseTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);
    private static readonly PxRect Pet = new(100, 100, 200, 200);

    private static WindowFacts Fg(PxRect frame, bool topmost = true) =>
        new(1, frame, frame, true, false, false, false, topmost, WindowShellKind.None);

    [Fact]
    public void TopmostOverlap_Schedules() =>
        TopmostReraise.ShouldSchedule(Fg(new PxRect(150, 150, 400, 400)), Pet, false, false).ShouldBeTrue();

    [Fact]
    public void NullForeground_NoSchedule() =>
        TopmostReraise.ShouldSchedule(null, Pet, false, false).ShouldBeFalse();

    [Fact]
    public void NotTopmost_NoSchedule() =>
        TopmostReraise.ShouldSchedule(Fg(new PxRect(150, 150, 400, 400), false), Pet, false, false).ShouldBeFalse();

    [Fact]
    public void NoOverlap_NoSchedule() =>
        TopmostReraise.ShouldSchedule(Fg(new PxRect(300, 300, 400, 400)), Pet, false, false).ShouldBeFalse();

    [Fact]
    public void TouchingEdge_NoSchedule() =>
        TopmostReraise.ShouldSchedule(Fg(new PxRect(200, 100, 400, 200)), Pet, false, false).ShouldBeFalse();

    [Fact]
    public void Hidden_NoSchedule() =>
        TopmostReraise.ShouldSchedule(Fg(new PxRect(150, 150, 400, 400)), Pet, true, false).ShouldBeFalse();

    [Fact]
    public void Pressed_NoSchedule() =>
        TopmostReraise.ShouldSchedule(Fg(new PxRect(150, 150, 400, 400)), Pet, false, true).ShouldBeFalse();

    [Fact]
    public void Debounce_Is250ms() => TopmostReraise.Debounce.ShouldBe(Ms(250));

    [Fact]
    public void Schedule_UntilDue250_TakeDueOnce()
    {
        var r = new TopmostReraise();
        r.UntilDue(Ms(0)).ShouldBeNull();
        r.Schedule(Ms(1000));
        r.UntilDue(Ms(1000)).ShouldBe(Ms(250));
        r.TakeDue(Ms(1249)).ShouldBeFalse();
        r.TakeDue(Ms(1250)).ShouldBeTrue();
        r.TakeDue(Ms(1300)).ShouldBeFalse();
        r.UntilDue(Ms(1300)).ShouldBeNull();
    }

    [Fact]
    public void RepeatedSchedule_DoesNotPushDue()
    {
        var r = new TopmostReraise();
        r.Schedule(Ms(0));
        r.Schedule(Ms(100));
        r.Schedule(Ms(200));
        r.UntilDue(Ms(200)).ShouldBe(Ms(50));
        r.TakeDue(Ms(250)).ShouldBeTrue();
    }

    [Fact]
    public void Clear_EmptiesSlot()
    {
        var r = new TopmostReraise();
        r.Schedule(Ms(0));
        r.Clear();
        r.UntilDue(Ms(10)).ShouldBeNull();
        r.TakeDue(Ms(500)).ShouldBeFalse();
    }
}
