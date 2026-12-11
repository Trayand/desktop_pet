using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Pins which prank kinds are implemented (W-7: flipped per kind by the plan that delivers it) and how the public
/// Evaluate behaves with the shipped verified constants. Owner decision 2026-12-11: the constants are true, so the
/// public Evaluate allows a kind only when it is acknowledged and every other safety rule is clear.
/// </summary>
public class PrankGateImplementationTests
{
    private static PrankContext AllClear() => new(
        HideReason.None, false, false, false, true,
        new PrankEnvironment(
            Acknowledged: true, ShellQuiet: true, LocalSession: true, UserIdle: TimeSpan.FromSeconds(30),
            ForegroundSafe: true, IconShell: IconShellState.Ready));

    [Fact]
    public void Icons_is_implemented() => Assert.True(PrankGate.IsImplemented(PrankKind.Icons));

    [Fact]
    public void Windows_is_implemented() => Assert.True(PrankGate.IsImplemented(PrankKind.Windows));

    [Fact]
    public void Cursor_is_implemented_after_07_14() => Assert.True(PrankGate.IsImplemented(PrankKind.Cursor));

    [Theory]
    [InlineData(PrankKind.Icons)]
    [InlineData(PrankKind.Windows)]
    [InlineData(PrankKind.Cursor)]
    public void All_kinds_are_implemented_and_the_public_evaluate_allows_only_when_all_clear(PrankKind kind)
    {
        Assert.True(PrankGate.IsImplemented(kind));
        var d = PrankGate.Evaluate(kind, AllClear());
        Assert.True(d.Allowed);
        Assert.Equal(PrankBlockReason.Allowed, d.Reason);
    }

    [Theory]
    [InlineData(PrankKind.Icons)]
    [InlineData(PrankKind.Windows)]
    [InlineData(PrankKind.Cursor)]
    public void Public_evaluate_still_requires_the_per_kind_acknowledgement(PrankKind kind)
    {
        var ctx = AllClear();
        var d = PrankGate.Evaluate(kind, ctx with { Env = ctx.Env with { Acknowledged = false } });
        Assert.False(d.Allowed);
        Assert.Equal(PrankBlockReason.NotAcknowledged, d.Reason);
    }

    [Theory]
    [InlineData(PrankKind.Icons)]
    [InlineData(PrankKind.Windows)]
    [InlineData(PrankKind.Cursor)]
    public void An_unverified_kind_still_stops_at_KindNotVerified(PrankKind kind)
    {
        var d = PrankGate.Evaluate(true, false, kind, AllClear());
        Assert.False(d.Allowed);
        Assert.Equal(PrankBlockReason.KindNotVerified, d.Reason);
    }
}
