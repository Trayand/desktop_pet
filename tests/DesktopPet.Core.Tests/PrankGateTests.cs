using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PrankGateTests
{
    private static PrankEnvironment Clear(PrankKind kind) => new(
        Acknowledged: true, ShellQuiet: true, LocalSession: true, UserIdle: TimeSpan.FromSeconds(30),
        ForegroundSafe: true,
        IconShell: IconShellState.Ready);

    private static PrankContext AllClear(PrankKind kind) =>
        new(HideReason.None, false, false, false, true, Clear(kind));

    private static PrankDecision Eval(PrankKind kind, PrankContext ctx, bool verified = true) =>
        PrankGate.Evaluate(true, verified, kind, ctx);

    public static IEnumerable<object[]> Kinds() =>
        Enum.GetValues<PrankKind>().Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Public_evaluate_with_repo_constants_allows_only_when_all_clear(PrankKind kind)
    {
        // Owner decision 2026-12-11: the verified constants are true; acknowledgement and the other rules still gate.
        var d = PrankGate.Evaluate(kind, AllClear(kind));
        Assert.True(d.Allowed);
        Assert.Equal(PrankBlockReason.Allowed, d.Reason);
        var noAck = AllClear(kind) with { Env = Clear(kind) with { Acknowledged = false } };
        Assert.Equal(PrankBlockReason.NotAcknowledged, PrankGate.Evaluate(kind, noAck).Reason);
    }

    [Fact]
    public void Public_evaluate_allows_only_the_single_all_clear_combination()
    {
        // Every hide reason, pause, lock, fullscreen or toggle-off combination still denies; only the
        // not-hidden, not-paused, unlocked, no-fullscreen, toggle-on case with a clear environment is allowed.
        foreach (PrankKind kind in Enum.GetValues<PrankKind>())
            for (int h = 0; h < 8; h++)
                for (int b = 0; b < 16; b++)
                {
                    var ctx = new PrankContext((HideReason)h, (b & 1) != 0, (b & 2) != 0, (b & 4) != 0, (b & 8) != 0, Clear(kind));
                    Assert.Equal(h == 0 && b == 8, PrankGate.Evaluate(kind, ctx).Allowed);
                }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Unverified_is_KindNotVerified_when_everything_before_passes(PrankKind kind)
    {
        var d = Eval(kind, AllClear(kind), verified: false);
        Assert.False(d.Allowed);
        Assert.Equal(PrankBlockReason.KindNotVerified, d.Reason);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void NotImplemented_is_first(PrankKind kind)
    {
        var d = PrankGate.Evaluate(false, true, kind, AllClear(kind));
        Assert.Equal(PrankBlockReason.NotImplemented, d.Reason);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void All_clear_verified_is_Allowed(PrankKind kind)
    {
        var d = Eval(kind, AllClear(kind));
        Assert.True(d.Allowed);
        Assert.Equal(PrankBlockReason.Allowed, d.Reason);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Default_environment_never_allows(PrankKind kind)
    {
        var ctx = new PrankContext(HideReason.None, false, false, false, true);
        var d = Eval(kind, ctx);
        Assert.False(d.Allowed);
        Assert.Equal(PrankBlockReason.NotAcknowledged, d.Reason);
    }

    [Fact]
    public void Panic_wins_over_hidden()
    {
        var ctx = AllClear(PrankKind.Icons) with { Hidden = HideReason.Panic | HideReason.Fullscreen };
        Assert.Equal(PrankBlockReason.PanicLatched, Eval(PrankKind.Icons, ctx).Reason);
    }

    // One row per reason, for every kind (Icons-only / Cursor+Windows-only rows are filtered below).
    [Theory]
    [MemberData(nameof(ReasonRows))]
    public void Each_reason_fires(PrankKind kind, PrankBlockReason expected, Func<PrankContext, PrankContext> mutate)
    {
        var d = Eval(kind, mutate(AllClear(kind)));
        Assert.False(d.Allowed);
        Assert.Equal(expected, d.Reason);
    }

    public static IEnumerable<object[]> ReasonRows()
    {
        foreach (PrankKind k in Enum.GetValues<PrankKind>())
        {
            yield return Row(k, PrankBlockReason.PanicLatched, c => c with { Hidden = HideReason.Panic });
            yield return Row(k, PrankBlockReason.PetHidden, c => c with { Hidden = HideReason.UserHide });
            yield return Row(k, PrankBlockReason.PetHidden, c => c with { Hidden = HideReason.Fullscreen });
            yield return Row(k, PrankBlockReason.Paused, c => c with { Paused = true });
            yield return Row(k, PrankBlockReason.SessionLocked, c => c with { SessionLocked = true });
            yield return Row(k, PrankBlockReason.FullscreenAnyMonitor, c => c with { AnyMonitorFullscreen = true });
            yield return Row(k, PrankBlockReason.ToggleOff, c => c with { ToggleOn = false });
            yield return Row(k, PrankBlockReason.NotAcknowledged, c => c with { Env = c.Env with { Acknowledged = false } });
            yield return Row(k, PrankBlockReason.ShellBusy, c => c with { Env = c.Env with { ShellQuiet = false } });
            yield return Row(k, PrankBlockReason.RemoteSession, c => c with { Env = c.Env with { LocalSession = false } });
            yield return Row(k, PrankBlockReason.UserActive, c => c with { Env = c.Env with { UserIdle = TimeSpan.FromSeconds(9) } });
            yield return Row(k, PrankBlockReason.UserActive, c => c with { Env = c.Env with { UserIdle = default } });
            if (k == PrankKind.Icons)
            {
                yield return Row(k, PrankBlockReason.AutoArrangeOn, c => c with { Env = c.Env with { IconShell = IconShellState.AutoArrangeOn } });
                yield return Row(k, PrankBlockReason.AlignToGridOn, c => c with { Env = c.Env with { IconShell = IconShellState.AlignToGridOn } });
                yield return Row(k, PrankBlockReason.IconsHidden, c => c with { Env = c.Env with { IconShell = IconShellState.IconsHidden } });
                yield return Row(k, PrankBlockReason.ShellNotReady, c => c with { Env = c.Env with { IconShell = IconShellState.NotReady } });
            }
            else
            {
                yield return Row(k, PrankBlockReason.ForegroundElevated, c => c with { Env = c.Env with { ForegroundSafe = false } });
            }
        }
    }

    private static object[] Row(PrankKind k, PrankBlockReason r, Func<PrankContext, PrankContext> m) => new object[] { k, r, m };

    [Fact]
    public void Every_non_allowed_reason_except_NotImplemented_is_covered_by_a_row()
    {
        var covered = ReasonRows().Select(r => (PrankBlockReason)r[1]).ToHashSet();
        foreach (var r in Enum.GetValues<PrankBlockReason>())
            if (r != PrankBlockReason.Allowed && r != PrankBlockReason.NotImplemented && r != PrankBlockReason.KindNotVerified)
                Assert.Contains(r, covered);
    }

    [Fact]
    public void Ordering_earlier_reason_wins()
    {
        var k = PrankKind.Icons;
        var ctx = new PrankContext(HideReason.None, true, true, true, false); // default env
        Assert.Equal(PrankBlockReason.Paused, Eval(k, ctx).Reason);
        ctx = ctx with { Paused = false };
        Assert.Equal(PrankBlockReason.SessionLocked, Eval(k, ctx).Reason);
        ctx = ctx with { SessionLocked = false };
        Assert.Equal(PrankBlockReason.FullscreenAnyMonitor, Eval(k, ctx).Reason);
        ctx = ctx with { AnyMonitorFullscreen = false };
        Assert.Equal(PrankBlockReason.ToggleOff, Eval(k, ctx).Reason);
        ctx = ctx with { ToggleOn = true };
        Assert.Equal(PrankBlockReason.NotAcknowledged, Eval(k, ctx).Reason);
        ctx = ctx with { Env = ctx.Env with { Acknowledged = true } };
        Assert.Equal(PrankBlockReason.KindNotVerified, Eval(k, ctx, verified: false).Reason);
        Assert.Equal(PrankBlockReason.ShellBusy, Eval(k, ctx).Reason);
        ctx = ctx with { Env = ctx.Env with { ShellQuiet = true } };
        Assert.Equal(PrankBlockReason.RemoteSession, Eval(k, ctx).Reason);
        ctx = ctx with { Env = ctx.Env with { LocalSession = true } };
        Assert.Equal(PrankBlockReason.UserActive, Eval(k, ctx).Reason);
        ctx = ctx with { Env = ctx.Env with { UserIdle = PrankGate.MinIdle } };
        Assert.Equal(PrankBlockReason.ShellNotReady, Eval(k, ctx).Reason);
    }

    [Fact]
    public void ForegroundSafe_ignored_for_icons_and_IconShell_ignored_for_cursor_windows()
    {
        var icons = AllClear(PrankKind.Icons) with { Env = Clear(PrankKind.Icons) with { ForegroundSafe = false } };
        Assert.True(Eval(PrankKind.Icons, icons).Allowed);
        foreach (var k in new[] { PrankKind.Cursor, PrankKind.Windows })
        {
            var ctx = AllClear(k) with { Env = Clear(k) with { IconShell = IconShellState.NotReady } };
            Assert.True(Eval(k, ctx).Allowed);
        }
    }

    [Fact]
    public void MinIdle_is_ten_seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), PrankGate.MinIdle);
    }
}
