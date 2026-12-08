using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

[Collection("IdleProbe")]
public class IdleProbeTests
{
    [Fact]
    public void TryGetIdleMs_succeeds_with_sane_value()
    {
        IdleProbe.ReaderOverride = null;
        IdleProbe.TryGetIdleMs(out var ms).ShouldBeTrue();
        ms.ShouldBeLessThan(24u * 3600 * 1000);
    }

    [Fact]
    public void IdleFrom_matches_InputIdle()
    {
        IdleProbe.IdleFrom(10_000, 4_000).ShouldBe(InputIdle.IdleMs(10_000, 4_000));
        IdleProbe.IdleFrom(5, uint.MaxValue - 5).ShouldBe(InputIdle.IdleMs(5, uint.MaxValue - 5));
    }

    [Fact]
    public void CursorPos_does_not_throw() => Should.NotThrow(() => IdleProbe.CursorPos());

    [Fact]
    public void Reader_failure_reports_false()
    {
        try
        {
            IdleProbe.ReaderOverride = () => (false, 0);
            IdleProbe.TryGetIdleMs(out _).ShouldBeFalse();
        }
        finally { IdleProbe.ReaderOverride = null; }
    }
}
