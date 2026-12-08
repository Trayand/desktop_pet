using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Pins which prank kinds are implemented (W-7: flipped per kind by the plan that delivers it) and that the
/// public Evaluate never allows any kind while the verified constants are false (D-14/D-16).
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
    public void Windows_evaluate_is_KindNotVerified() =>
        Assert.Equal(PrankBlockReason.KindNotVerified, PrankGate.Evaluate(PrankKind.Windows, AllClear()).Reason);

    [Fact]
    public void Cursor_is_implemented_after_07_14() => Assert.True(PrankGate.IsImplemented(PrankKind.Cursor));

    [Fact]
    public void Cursor_evaluate_is_KindNotVerified() =>
        Assert.Equal(PrankBlockReason.KindNotVerified, PrankGate.Evaluate(PrankKind.Cursor, AllClear()).Reason);

    [Theory]
    [InlineData(PrankKind.Icons)]
    [InlineData(PrankKind.Windows)]
    [InlineData(PrankKind.Cursor)]
    public void All_kinds_are_implemented_and_the_public_evaluate_never_allows(PrankKind kind)
    {
        Assert.True(PrankGate.IsImplemented(kind));
        var d = PrankGate.Evaluate(kind, AllClear());
        Assert.False(d.Allowed);
        Assert.Equal(PrankBlockReason.KindNotVerified, d.Reason);
    }

    [Theory]
    [InlineData(PrankKind.Icons)]
    [InlineData(PrankKind.Windows)]
    [InlineData(PrankKind.Cursor)]
    public void Public_evaluate_never_allows_and_implemented_kinds_stop_at_KindNotVerified(PrankKind kind)
    {
        var d = PrankGate.Evaluate(kind, AllClear());
        Assert.False(d.Allowed);
        Assert.NotEqual(PrankBlockReason.Allowed, d.Reason);
        if (PrankGate.IsImplemented(kind))
            Assert.Equal(PrankBlockReason.KindNotVerified, d.Reason);
        else
            Assert.Equal(PrankBlockReason.NotImplemented, d.Reason);
    }

    [Fact]
    public void Icons_evaluate_is_KindNotVerified() =>
        Assert.Equal(PrankBlockReason.KindNotVerified, PrankGate.Evaluate(PrankKind.Icons, AllClear()).Reason);
}
