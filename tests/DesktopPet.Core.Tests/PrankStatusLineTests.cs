using DesktopPet.Core;
using DesktopPet.Core.Prank;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PrankStatusLineTests
{
    private static PrankContext Clear(PrankKind k) => new(HideReason.None, false, false, false, true,
        new PrankEnvironment(true, true, true, TimeSpan.FromSeconds(30), true, IconShellState.Ready));

    private static string D(PrankKind k, PrankContext c, bool verified = true) => PrankStatusLine.Describe(k, c, verified);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unverified_always_shows_sentence(bool toggle)
    {
        var ctx = Clear(PrankKind.Icons) with { ToggleOn = toggle, Paused = true };
        Assert.Equal("Off: not verified on this PC yet", D(PrankKind.Icons, ctx, verified: false));
    }

    [Fact]
    public void Public_describe_follows_the_live_gate_with_repo_constants()
    {
        // Owner decision 2026-12-11: verified constants are true, so the status reflects the live gate reason.
        foreach (var k in Enum.GetValues<PrankKind>())
        {
            Assert.Equal(PrankStatusLine.On, PrankStatusLine.Describe(k, Clear(k)));
            Assert.Equal(PrankStatusLine.Hidden, PrankStatusLine.Describe(k, Clear(k) with { Hidden = HideReason.Panic }));
            Assert.Equal(PrankStatusLine.NotAcknowledged,
                PrankStatusLine.Describe(k, Clear(k) with { Env = Clear(k).Env with { Acknowledged = false } }));
        }
    }

    [Fact] public void Toggle_off() => Assert.Equal("Off", D(PrankKind.Icons, Clear(PrankKind.Icons) with { ToggleOn = false }));
    [Fact] public void Allowed_is_on() => Assert.Equal("On", D(PrankKind.Icons, Clear(PrankKind.Icons)));
    [Fact] public void Fullscreen() => Assert.Equal("Off: a fullscreen app is in front", D(PrankKind.Icons, Clear(PrankKind.Icons) with { AnyMonitorFullscreen = true }));
    [Fact] public void Paused() => Assert.Equal("Off: the pet is paused", D(PrankKind.Icons, Clear(PrankKind.Icons) with { Paused = true }));
    [Fact] public void Locked() => Assert.Equal("Off: the session is locked", D(PrankKind.Icons, Clear(PrankKind.Icons) with { SessionLocked = true }));
    [Fact] public void Panic() => Assert.Equal("Off: the pet is hidden", D(PrankKind.Icons, Clear(PrankKind.Icons) with { Hidden = HideReason.Panic }));
    [Fact] public void Hidden() => Assert.Equal("Off: the pet is hidden", D(PrankKind.Icons, Clear(PrankKind.Icons) with { Hidden = HideReason.UserHide }));
    [Fact] public void Busy() => Assert.Equal("Off: Windows is busy", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { ShellQuiet = false })));
    [Fact] public void Remote() => Assert.Equal("Off: remote session", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { LocalSession = false })));
    [Fact] public void Active() => Assert.Equal("Off: waiting for you to be idle", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { UserIdle = default })));
    [Fact] public void Arrange() => Assert.Equal("Off: Auto-arrange is on", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.AutoArrangeOn })));
    [Fact] public void Grid() => Assert.Equal("Off: Align to grid is on", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.AlignToGridOn })));
    [Fact] public void IconsHid() => Assert.Equal("Off: desktop icons are hidden", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.IconsHidden })));
    [Fact] public void Elevated() => Assert.Equal("Off: an administrator window is in front", D(PrankKind.Cursor, Env(PrankKind.Cursor, e => e with { ForegroundSafe = false })));
    [Fact] public void ShellNotReady() => Assert.Equal("Off: the desktop is not ready", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.NotReady })));
    [Fact] public void Unack() => Assert.Equal("Off: waiting for your confirmation", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { Acknowledged = false })));

    private static PrankContext Env(PrankKind k, Func<PrankEnvironment, PrankEnvironment> m)
    {
        var c = Clear(k);
        return c with { Env = m(c.Env) };
    }

    [Fact]
    public void Every_reason_maps_to_non_empty_text()
    {
        foreach (var r in Enum.GetValues<PrankBlockReason>())
            Assert.False(string.IsNullOrWhiteSpace(PrankStatusLine.For(r)), r.ToString());
    }
}
