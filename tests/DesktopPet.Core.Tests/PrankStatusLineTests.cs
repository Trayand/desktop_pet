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
    [Fact] public void Fullscreen() => Assert.Equal("Waiting: a fullscreen app is in front", D(PrankKind.Icons, Clear(PrankKind.Icons) with { AnyMonitorFullscreen = true }));
    [Fact] public void Paused() => Assert.Equal("Waiting: the pet is paused", D(PrankKind.Icons, Clear(PrankKind.Icons) with { Paused = true }));
    [Fact] public void Locked() => Assert.Equal("Waiting: the PC is locked", D(PrankKind.Icons, Clear(PrankKind.Icons) with { SessionLocked = true }));
    [Fact] public void Panic() => Assert.Equal("Waiting: the pet is hidden", D(PrankKind.Icons, Clear(PrankKind.Icons) with { Hidden = HideReason.Panic }));
    [Fact] public void Hidden() => Assert.Equal("Waiting: the pet is hidden", D(PrankKind.Icons, Clear(PrankKind.Icons) with { Hidden = HideReason.UserHide }));
    [Fact] public void Busy() => Assert.Equal("Waiting: Windows is busy (presentation or do-not-disturb mode)", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { ShellQuiet = false })));
    [Fact] public void Remote() => Assert.Equal("Off: this is a remote desktop session", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { LocalSession = false })));
    [Fact] public void Active() => Assert.Equal("Waiting: you're using the PC (a prank needs 10 s without mouse or keyboard)", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { UserIdle = default })));
    [Fact] public void Arrange() => Assert.Equal("Off: desktop icons are auto-arranged (right-click the desktop, View, turn off Auto arrange icons)", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.AutoArrangeOn })));
    [Fact] public void Grid() => Assert.Equal("Off: desktop icons snap to a grid (right-click the desktop, View, turn off Align icons to grid, then move one icon a little)", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.AlignToGridOn })));
    [Fact] public void IconsHid() => Assert.Equal("Off: desktop icons are hidden", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.IconsHidden })));
    [Fact] public void Elevated() => Assert.Equal("Waiting: an administrator window is in front", D(PrankKind.Cursor, Env(PrankKind.Cursor, e => e with { ForegroundSafe = false })));
    [Fact] public void ShellNotReady() => Assert.Equal("Waiting: the desktop is not ready yet", D(PrankKind.Icons, Env(PrankKind.Icons, e => e with { IconShell = IconShellState.NotReady })));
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

    // ---- 2026-12-11: the status says when the next prank may come ----

    [Fact]
    public void Running_wins_over_everything() =>
        Assert.Equal("On: playing a prank right now", PrankStatusLine.WithCadence(PrankStatusLine.UserActive, true, TimeSpan.Zero));

    [Fact]
    public void On_and_due_says_any_moment() =>
        Assert.Equal("On: the next prank can start any moment", PrankStatusLine.WithCadence(PrankStatusLine.On, false, TimeSpan.Zero));

    [Fact]
    public void On_and_not_due_says_how_long() =>
        Assert.Equal("On: next prank in about 3 min", PrankStatusLine.WithCadence(PrankStatusLine.On, false, TimeSpan.FromSeconds(150)));

    [Fact]
    public void Using_the_pc_and_not_due_says_how_long_and_what_to_do() =>
        Assert.Equal("On: next prank in about 1 min, once you leave the PC alone for 10 s",
            PrankStatusLine.WithCadence(PrankStatusLine.UserActive, false, TimeSpan.FromSeconds(20)));

    [Fact]
    public void Using_the_pc_and_due_says_waiting_for_you() =>
        Assert.Equal(PrankStatusLine.UserActive, PrankStatusLine.WithCadence(PrankStatusLine.UserActive, false, TimeSpan.Zero));

    [Fact]
    public void Other_reasons_are_kept_as_they_are()
    {
        foreach (var s in new[] { PrankStatusLine.AlignToGrid, PrankStatusLine.AutoArrange, PrankStatusLine.Fullscreen,
                     PrankStatusLine.Off, PrankStatusLine.NotAcknowledged, PrankStatusLine.Elevated })
            Assert.Equal(s, PrankStatusLine.WithCadence(s, false, TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Every_status_starts_with_on_off_or_waiting()
    {
        foreach (var r in Enum.GetValues<PrankBlockReason>())
        {
            var t = PrankStatusLine.For(r);
            Assert.True(t == "On" || t == "Off" || t.StartsWith("On: ", StringComparison.Ordinal)
                || t.StartsWith("Off: ", StringComparison.Ordinal) || t.StartsWith("Waiting: ", StringComparison.Ordinal), t);
        }
    }
}

public class PrankWhyLogTests
{
    [Fact]
    public void Logs_once_per_change_and_never_for_an_unchanged_or_empty_reason()
    {
        var log = new PrankWhyLog();
        Assert.Null(log.Next(PrankKind.Cursor, ""));
        Assert.Equal("Prank cursor: blocked: UserActive", log.Next(PrankKind.Cursor, "blocked: UserActive"));
        Assert.Null(log.Next(PrankKind.Cursor, "blocked: UserActive"));
        Assert.Equal("Prank windows: blocked: UserActive", log.Next(PrankKind.Windows, "blocked: UserActive")); // per kind
        Assert.Equal("Prank cursor: running", log.Next(PrankKind.Cursor, "running"));
        Assert.Equal("Prank cursor: blocked: UserActive", log.Next(PrankKind.Cursor, "blocked: UserActive"));
    }
}
