using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class NotificationStateProbeTests
{
    [Theory]
    [InlineData(NotificationState.RunningD3dFullScreen, true)]
    [InlineData(NotificationState.Busy, true)]
    [InlineData(NotificationState.PresentationMode, true)]
    [InlineData(NotificationState.NotDisplayed, false)]
    [InlineData(NotificationState.AcceptsNotifications, false)]
    [InlineData(NotificationState.QuietTime, false)]
    [InlineData(NotificationState.App, false)]
    [InlineData(NotificationState.Unknown, false)]
    public void IsFullscreenLike_MapsStates(NotificationState s, bool expected)
        => NotificationStateProbe.IsFullscreenLike(s).ShouldBe(expected);

    [Fact]
    public void Format_IsShortLowercaseToken()
    {
        foreach (var s in Enum.GetValues<NotificationState>())
        {
            var t = NotificationStateProbe.Format(s);
            t.ShouldNotBeNullOrEmpty();
            t.ShouldBe(t.ToLowerInvariant());
        }
        NotificationStateProbe.Format(NotificationState.RunningD3dFullScreen).ShouldBe("d3d-fullscreen");
        NotificationStateProbe.Format(NotificationState.Unknown).ShouldBe("unknown");
    }

    [Fact]
    public void Read_DoesNotThrow()
        => Should.NotThrow(() => NotificationStateProbe.Read());
}
