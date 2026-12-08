using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class FullscreenGateTests
{
    [Fact]
    public void New_IsVisibleAndNoTransition()
    {
        var g = new FullscreenGate();
        g.IsHidden.ShouldBeFalse();
        g.Update(false).ShouldBe(GateTransition.None);
    }

    [Fact]
    public void Hide_ReportedOnce()
    {
        var g = new FullscreenGate();
        g.Update(true).ShouldBe(GateTransition.Hide);
        g.Update(true).ShouldBe(GateTransition.None);
        g.IsHidden.ShouldBeTrue();
    }

    [Fact]
    public void Show_ReportedOnce()
    {
        var g = new FullscreenGate();
        g.Update(true);
        g.Update(false).ShouldBe(GateTransition.Show);
        g.IsHidden.ShouldBeFalse();
        g.Update(false).ShouldBe(GateTransition.None);
    }

    [Fact]
    public void Reset_ClearsWithoutTransition()
    {
        var g = new FullscreenGate();
        g.Update(true);
        g.Reset();
        g.IsHidden.ShouldBeFalse();
        g.Update(false).ShouldBe(GateTransition.None);
    }

    [Fact]
    public void HiddenController_FeedsNoDeadlines_ZeroWakeups()
    {
        var planned = LoopPlanner.Decide(new LoopInputs(false, null, null, null, null, false, false));
        planned.ShouldBe(LoopScheduler.NextWait(LoopMode.Paused, TimeSpan.Zero, false));
    }
}
