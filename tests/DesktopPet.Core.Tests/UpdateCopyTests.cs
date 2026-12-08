using DesktopPet.Core.Update;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class UpdateCopyTests
{
    [Theory]
    [InlineData(UpdateStatus.NotConfigured, "Updates are not configured in this build")]
    [InlineData(UpdateStatus.Off, "Automatic updates are off")]
    [InlineData(UpdateStatus.Checking, "Checking for updates...")]
    [InlineData(UpdateStatus.UpToDate, "You are up to date")]
    [InlineData(UpdateStatus.Downloading, "Downloading an update...")]
    [InlineData(UpdateStatus.Staged, "Version 0.2.0 is ready and installs when you quit")]
    [InlineData(UpdateStatus.CheckFailedOffline, "Last check failed (offline)")]
    [InlineData(UpdateStatus.VerificationFailed, "Update failed verification; still on v0.1.0")]
    [InlineData(UpdateStatus.Disabled, "Updates work in the installed version")]
    [InlineData(UpdateStatus.Idle, "Waiting to check for updates")]
    public void Status_line_is_exact(UpdateStatus status, string expected) =>
        UpdateCopy.StatusLine(status, "0.2.0", "0.1.0").ShouldBe(expected);

    [Fact]
    public void No_string_has_url_path_or_user()
    {
        foreach (var s in Enum.GetValues<UpdateStatus>())
        {
            var t = UpdateCopy.StatusLine(s, "0.2.0", "0.1.0");
            t.ShouldNotContain("http");
            t.ShouldNotContain("\\");
            t.ShouldNotContain("/");
            t.ShouldNotContain(Environment.UserName);
        }
    }

    [Fact]
    public void Labels_are_locked()
    {
        UpdateCopy.AutoCheckLabel.ShouldBe("Check for updates automatically");
        UpdateCopy.CheckNowLabel.ShouldBe("Check now");
        UpdateCopy.OpenLogsLabel.ShouldBe("Open logs folder");
    }
}
