using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PropFullscreenTests
{
    private static readonly PxRect B0 = new(0, 0, 1920, 1080);
    private static readonly PxRect B1 = new(1920, 0, 3840, 1080);
    private static MonitorInfo Mon(int i, PxRect b) => new(i, b, b, 96, i == 0);
    private static readonly MonitorInfo[] Two = [Mon(0, B0), Mon(1, B1)];

    private static IReadOnlySet<int> Set(params int[] i) => new HashSet<int>(i);

    [Fact]
    public void Only_the_prop_on_the_fullscreen_monitor_hides()
    {
        PropFullscreen.ShouldHide(Set(1), Two, 500, 1000, 64).ShouldBeFalse();
        PropFullscreen.ShouldHide(Set(1), Two, 2500, 1000, 64).ShouldBeTrue();
    }

    [Fact]
    public void Empty_hides_nothing_and_both_hides_both()
    {
        PropFullscreen.ShouldHide(Set(), Two, 500, 1000, 64).ShouldBeFalse();
        PropFullscreen.ShouldHide(Set(), Two, 2500, 1000, 64).ShouldBeFalse();
        PropFullscreen.ShouldHide(Set(0, 1), Two, 500, 1000, 64).ShouldBeTrue();
        PropFullscreen.ShouldHide(Set(0, 1), Two, 2500, 1000, 64).ShouldBeTrue();
    }

    [Fact]
    public void Layout_change_is_re_resolved()
    {
        PropFullscreen.ShouldHide(Set(1), Two, 500, 1000, 64).ShouldBeFalse();
        MonitorInfo[] swapped = [Mon(1, B0), Mon(0, B1)];
        PropFullscreen.ShouldHide(Set(1), swapped, 500, 1000, 64).ShouldBeTrue();
    }

    [Fact]
    public void Outside_every_monitor_fails_open()
    {
        PropFullscreen.ShouldHide(Set(0, 1), Two, -5000, 1000, 64).ShouldBeFalse();
    }

    [Fact]
    public void Independent_gates_transition_independently()
    {
        var house = new FullscreenGate();
        var bowl = new FullscreenGate();
        var fs = Set(1);
        house.Update(PropFullscreen.ShouldHide(fs, Two, 500, 1000, 64)).ShouldBe(GateTransition.None);
        bowl.Update(PropFullscreen.ShouldHide(fs, Two, 2500, 1000, 64)).ShouldBe(GateTransition.Hide);
        house.IsHidden.ShouldBeFalse();
        bowl.IsHidden.ShouldBeTrue();
        bowl.Update(PropFullscreen.ShouldHide(Set(), Two, 2500, 1000, 64)).ShouldBe(GateTransition.Show);
        house.IsHidden.ShouldBeFalse();
    }
}
