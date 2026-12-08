using DesktopPet.Platform.Windows.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// Read-only facts that touch the real desktop. Skipped unless DESKTOPPET_DESKTOP_READ_TESTS=1, which the
/// pipeline never sets.
/// </summary>
public class PrankAdapterLiveReadTests
{
    public static bool Enabled => Environment.GetEnvironmentVariable("DESKTOPPET_DESKTOP_READ_TESTS") == "1";

    [Fact(SkipUnless = nameof(Enabled), Skip = "DESKTOPPET_DESKTOP_READ_TESTS is not 1")]
    public void Live_enumeration_excludes_own_pid_and_is_capped()
    {
        var list = new WindowMover(Environment.ProcessId).EnumerateCandidates();
        list.Count.ShouldBeLessThanOrEqualTo(256);
        list.ShouldAllBe(c => c.Pid != Environment.ProcessId);
    }

    [Fact(SkipUnless = nameof(Enabled), Skip = "DESKTOPPET_DESKTOP_READ_TESTS is not 1")]
    public void Live_token_read_of_own_process_is_known()
        => ElevationProbe.IsElevated(Environment.ProcessId).ShouldNotBeNull();
}
