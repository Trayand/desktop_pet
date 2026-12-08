using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class TrayFreezeGateTests
{
    private static TimeSpan S(double v) => TimeSpan.FromSeconds(v);

    [Fact]
    public void Present_and_not_frozen_is_none()
    {
        var g = new TrayFreezeGate();
        g.Update(S(1), true).ShouldBe(FreezeAction.None);
        g.IsFrozen.ShouldBeFalse();
        g.RecheckAt.ShouldBeNull();
    }

    [Fact]
    public void Absent_freezes_and_schedules_recheck()
    {
        var g = new TrayFreezeGate();
        g.Update(S(1), false).ShouldBe(FreezeAction.Freeze);
        g.IsFrozen.ShouldBeTrue();
        g.RecheckAt.ShouldBe(S(1.5));
    }

    [Fact]
    public void Still_absent_moves_recheck()
    {
        var g = new TrayFreezeGate();
        g.Update(S(1), false);
        g.Update(S(1.5), false).ShouldBe(FreezeAction.None);
        g.RecheckAt.ShouldBe(S(2.0));
    }

    [Fact]
    public void Tray_return_unfreezes_and_clears_recheck()
    {
        var g = new TrayFreezeGate();
        g.Update(S(1), false);
        g.Update(S(2), true).ShouldBe(FreezeAction.Unfreeze);
        g.IsFrozen.ShouldBeFalse();
        g.RecheckAt.ShouldBeNull();
    }

    [Fact]
    public void Ten_second_cap_unfreezes_and_does_not_refreeze_until_tray_seen()
    {
        var g = new TrayFreezeGate();
        g.Update(S(0), false);
        g.Update(S(9.5), false).ShouldBe(FreezeAction.None);
        g.Update(S(10), false).ShouldBe(FreezeAction.Unfreeze);
        g.Update(S(10.5), false).ShouldBe(FreezeAction.None);
        g.IsFrozen.ShouldBeFalse();
        g.Update(S(11), true).ShouldBe(FreezeAction.None);
        g.Update(S(12), false).ShouldBe(FreezeAction.Freeze);
    }

    [Fact]
    public void Repeated_absent_while_frozen_never_freezes_twice()
    {
        var g = new TrayFreezeGate();
        g.Update(S(0), false).ShouldBe(FreezeAction.Freeze);
        for (var t = 0.5; t < 9.9; t += 0.5)
            g.Update(S(t), false).ShouldBe(FreezeAction.None);
    }
}
