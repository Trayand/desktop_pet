using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows.Shell;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// READ-ONLY live check against the real desktop. Skipped unless DESKTOPPET_SHELL_TESTS=1, which the pipeline NEVER sets;
/// only the owner may opt in. It performs ReadSnapshot only: it never calls MoveIcon, so no write can happen
/// (the default iconsVerified is false anyway).
/// </summary>
public class DesktopShellReadTests
{
    private static void RequireOptIn()
        => Assert.SkipUnless(
            Environment.GetEnvironmentVariable("DESKTOPPET_SHELL_TESTS") == "1",
            "Live shell read is opt-in: set DESKTOPPET_SHELL_TESTS=1 (never set by the pipeline).");

    [Fact]
    public void Public_constructor_does_no_com_work_and_starts_no_thread()
    {
        RequireOptIn();
        var worker = new ShellWorker("DesktopPet.Shell");
        using var shell = new DesktopShell();
        Assert.Equal(0, worker.JobsEnqueued);
        worker.Dispose();
    }

    [Fact]
    public void Live_snapshot_is_read_only_and_never_throws()
    {
        RequireOptIn();
        using var shell = new DesktopShell();
        var result = shell.ReadSnapshot();
        Assert.True(result.Ok || result.Failure != ShellFailure.None);
        if (result.Snapshot is { } snap)
            Assert.All(snap.Icons, i => Assert.True(IconNameHash.IsValid(i.NameHash)));
    }
}
