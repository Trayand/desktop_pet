using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class InputIdleTests
{
    [Fact] public void Idle_is_difference() => InputIdle.IdleMs(1000, 400).ShouldBe(600u);
    [Fact] public void Future_tick_is_active() => InputIdle.IdleMs(400, 1000).ShouldBe(0u);
    [Fact] public void Wrap_is_safe() => InputIdle.IdleMs(5, uint.MaxValue - 4).ShouldBe(10u);
    [Fact] public void Active_polls_at_200() => InputIdle.NextCheck(4999).ShouldBe(TimeSpan.FromMilliseconds(200));
    [Fact] public void Idle_checks_at_15s() => InputIdle.NextCheck(5000).ShouldBe(TimeSpan.FromSeconds(15));
}
