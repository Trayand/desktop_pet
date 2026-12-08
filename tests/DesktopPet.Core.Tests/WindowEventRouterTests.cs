using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class WindowEventRouterTests
{
    private const WindowSignal D = WindowSignal.Dirty;

    [Theory]
    [InlineData(0x0003u, WindowSignal.Foreground | D)]
    [InlineData(0x000Bu, D)]
    [InlineData(0x000Au, WindowSignal.None)]
    [InlineData(0x0016u, WindowSignal.MinimizeStart | D)]
    [InlineData(0x0017u, WindowSignal.WindowsReturned | D)]
    [InlineData(0x8001u, D | WindowSignal.Destroyed)] // 10-14: destroy now also carries Destroyed (was Dirty)
    [InlineData(0x8003u, D)]
    [InlineData(0x8002u, WindowSignal.WindowsReturned | D)]
    [InlineData(0x8017u, D)]
    [InlineData(0x8018u, D)]
    [InlineData(0x0020u, WindowSignal.DesktopSwitch | WindowSignal.Foreground | D)]
    [InlineData(0x1234u, WindowSignal.None)]
    public void Route_maps_event(uint id, WindowSignal expected) =>
        WindowEventRouter.Route(id, 5, null).ShouldBe(expected);

    [Fact]
    public void LocationChange_ridden_is_RiddenMoved() =>
        WindowEventRouter.Route(WinEventIds.ObjectLocationChange, 7, 7).ShouldBe(WindowSignal.RiddenMoved);

    [Fact]
    public void LocationChange_other_or_no_ride_is_OtherMoved()
    {
        WindowEventRouter.Route(WinEventIds.ObjectLocationChange, 7, 8).ShouldBe(WindowSignal.OtherMoved);
        WindowEventRouter.Route(WinEventIds.ObjectLocationChange, 7, null).ShouldBe(WindowSignal.OtherMoved);
        WindowEventRouter.Route(WinEventIds.ObjectLocationChange, 7, 8).HasFlag(D).ShouldBeFalse();
    }
}
