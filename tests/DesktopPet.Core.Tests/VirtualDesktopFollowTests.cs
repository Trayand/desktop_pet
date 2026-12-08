using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class VirtualDesktopFollowTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnCurrent_Stays(bool hasForeground) =>
        VirtualDesktopFollow.Decide(true, hasForeground).ShouldBe(DesktopFollowAction.Stay);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComUnavailable_Skips(bool hasForeground) =>
        VirtualDesktopFollow.Decide(null, hasForeground).ShouldBe(DesktopFollowAction.Skip);

    [Fact]
    public void OffCurrent_WithForeground_Moves() =>
        VirtualDesktopFollow.Decide(false, true).ShouldBe(DesktopFollowAction.Move);

    [Fact]
    public void OffCurrent_NoForeground_Skips() =>
        VirtualDesktopFollow.Decide(false, false).ShouldBe(DesktopFollowAction.Skip);
}
