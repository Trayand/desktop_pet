using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class LoopSchedulerTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

    [Fact]
    public void Active_is_16ms() => LoopScheduler.NextWait(LoopMode.Active, Ms(500), false).ShouldBe(Ms(16));

    [Fact]
    public void Idle_waits_until_next_frame() => LoopScheduler.NextWait(LoopMode.Idle, Ms(900), false).ShouldBe(Ms(900));

    [Fact]
    public void Paused_waits_forever() => LoopScheduler.NextWait(LoopMode.Paused, Ms(900), false).ShouldBeNull();

    [Fact]
    public void Diagnostics_caps_idle_at_250ms() => LoopScheduler.NextWait(LoopMode.Idle, Ms(900), true).ShouldBe(Ms(250));

    [Fact]
    public void Diagnostics_wakes_paused_at_250ms() => LoopScheduler.NextWait(LoopMode.Paused, Ms(900), true).ShouldBe(Ms(250));

    [Fact]
    public void Diagnostics_does_not_lengthen_a_short_wait() => LoopScheduler.NextWait(LoopMode.Idle, Ms(100), true).ShouldBe(Ms(100));

    [Fact]
    public void Diagnostics_does_not_slow_active() => LoopScheduler.NextWait(LoopMode.Active, Ms(0), true).ShouldBe(Ms(16));
}
